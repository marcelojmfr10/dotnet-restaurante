using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Application.Menu.Dtos;
using RestaurantPOS.Domain.Entities;
using RestaurantPOS.Infrastructure.Persistence;

namespace RestaurantPOS.Api.IntegrationTests;

[Collection(DatabaseTestGroup.Name)]
public sealed class MenuTests(DatabaseFixture database)
{
    private const string Password = "Passw0rdOk";

    private HttpClient Client(string? token = null, string language = "es")
    {
        var client = database.Factory.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var response = await Client().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LoginResponse>())!.Token;
    }

    private Task<string> AdminAsync() => LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

    private async Task<string> TokenForRoleAsync(string role)
    {
        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@test.local";
        var created = await Client(await AdminAsync()).PostAsJsonAsync(
            "/api/users", new CreateUserRequest(email, Password, "Staff", role));
        created.EnsureSuccessStatusCode();
        return await LoginAsync(email, Password);
    }

    private async Task<MenuCategoryDto> CreateCategoryAsync(string admin, string? name = null, int sort = 0, bool active = true)
    {
        var response = await Client(admin).PostAsJsonAsync(
            "/api/menu-categories", new MenuCategoryRequest(name ?? $"Cat-{Guid.NewGuid():N}", sort, active));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MenuCategoryDto>())!;
    }

    private async Task<MenuItemDto> CreateItemAsync(
        string admin, Guid categoryId, string? name = null, decimal price = 10m, bool available = true)
    {
        var response = await Client(admin).PostAsJsonAsync(
            "/api/menu-items", new MenuItemRequest(name ?? $"Item-{Guid.NewGuid():N}", "desc", price, categoryId, available));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MenuItemDto>())!;
    }

    private static async Task<string?> TitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString();

    // ---- Categorías ----

    [Fact]
    public async Task Category_Crud_HappyPath()
    {
        var admin = await AdminAsync();
        var category = await CreateCategoryAsync(admin, $"Entradas-{Guid.NewGuid():N}", sort: 3);

        var renamed = $"Postres-{Guid.NewGuid():N}";
        var update = await Client(admin).PutAsJsonAsync(
            $"/api/menu-categories/{category.Id}", new MenuCategoryRequest(renamed, 1, true));
        var get = await Client(admin).GetFromJsonAsync<MenuCategoryDto>($"/api/menu-categories/{category.Id}");
        var delete = await Client(admin).DeleteAsync($"/api/menu-categories/{category.Id}");
        var after = await Client(admin).GetAsync($"/api/menu-categories/{category.Id}");

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal((renamed, 1), (get!.Name, get.SortOrder));
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, after.StatusCode);
    }

    [Theory]
    [InlineData("es", "Ya existe una categoría con este nombre.")]
    [InlineData("en", "A menu category with this name already exists.")]
    public async Task Category_DuplicateName_Returns409(string language, string title)
    {
        var admin = await AdminAsync();
        var category = await CreateCategoryAsync(admin);

        var response = await Client(admin, language).PostAsJsonAsync(
            "/api/menu-categories", new MenuCategoryRequest(category.Name, 0, true));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(title, await TitleAsync(response));
    }

    [Fact]
    public async Task Category_List_HidesInactiveUnlessRequested()
    {
        var admin = await AdminAsync();
        var inactive = await CreateCategoryAsync(admin, active: false);

        var defaultList = await Client(admin).GetFromJsonAsync<List<MenuCategoryDto>>("/api/menu-categories");
        var fullList = await Client(admin).GetFromJsonAsync<List<MenuCategoryDto>>("/api/menu-categories?includeInactive=true");

        Assert.DoesNotContain(defaultList!, c => c.Id == inactive.Id);
        Assert.Contains(fullList!, c => c.Id == inactive.Id);
    }

    [Fact]
    public async Task Category_DeleteWithItems_Returns409_UntilItemsAreRemoved()
    {
        var admin = await AdminAsync();
        var category = await CreateCategoryAsync(admin);
        var item = await CreateItemAsync(admin, category.Id);

        var blocked = await Client(admin).DeleteAsync($"/api/menu-categories/{category.Id}");
        await Client(admin).DeleteAsync($"/api/menu-items/{item.Id}");
        var allowed = await Client(admin).DeleteAsync($"/api/menu-categories/{category.Id}");

        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
    }

    [Fact]
    public async Task Category_WaiterCanReadButNotWrite_AndAnonymousIsRejected()
    {
        var waiter = await TokenForRoleAsync("Waiter");

        var read = await Client(waiter).GetAsync("/api/menu-categories");
        var create = await Client(waiter).PostAsJsonAsync("/api/menu-categories", new MenuCategoryRequest("X", 0, true));
        var anonymous = await Client().GetAsync("/api/menu-categories");

        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    // ---- Platos ----

    [Fact]
    public async Task Item_Create_ReturnsPriceAndCategoryName()
    {
        var admin = await AdminAsync();
        var category = await CreateCategoryAsync(admin);

        var item = await CreateItemAsync(admin, category.Id, price: 12.5m);

        Assert.Equal(12.5m, item.Price);
        Assert.True(item.IsAvailable);
        Assert.Equal(category.Name, item.MenuCategoryName);
        var after = await Client(admin).GetFromJsonAsync<MenuCategoryDto>($"/api/menu-categories/{category.Id}");
        Assert.Equal(1, after!.ItemCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Item_InvalidPrice_Returns400(decimal price)
    {
        var admin = await AdminAsync();
        var category = await CreateCategoryAsync(admin);

        var response = await Client(admin).PostAsJsonAsync(
            "/api/menu-items", new MenuItemRequest("Bad", null, price, category.Id));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("Price", out _));
    }

    [Fact]
    public async Task Item_UnknownCategory_Returns404()
    {
        var response = await Client(await AdminAsync()).PostAsJsonAsync(
            "/api/menu-items", new MenuItemRequest("Orphan", null, 5m, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Categoría no encontrada.", await TitleAsync(response));
    }

    [Theory]
    [InlineData("es", "La categoría ya tiene un plato con ese nombre.")]
    [InlineData("en", "This category already has an item with that name.")]
    public async Task Item_DuplicateNameInSameCategory_Returns409_ButOtherCategoryIsFine(string language, string title)
    {
        var admin = await AdminAsync();
        var first = await CreateCategoryAsync(admin);
        var second = await CreateCategoryAsync(admin);
        var item = await CreateItemAsync(admin, first.Id);

        var duplicate = await Client(admin, language).PostAsJsonAsync(
            "/api/menu-items", new MenuItemRequest(item.Name, null, 5m, first.Id));
        var otherCategory = await Client(admin).PostAsJsonAsync(
            "/api/menu-items", new MenuItemRequest(item.Name, null, 5m, second.Id));

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(title, await TitleAsync(duplicate));
        Assert.Equal(HttpStatusCode.Created, otherCategory.StatusCode);
    }

    [Fact]
    public async Task Item_Update_ChangesFields_AndKeepsOwnName()
    {
        var admin = await AdminAsync();
        var from = await CreateCategoryAsync(admin);
        var to = await CreateCategoryAsync(admin);
        var item = await CreateItemAsync(admin, from.Id, price: 8m);

        var response = await Client(admin).PutAsJsonAsync(
            $"/api/menu-items/{item.Id}", new MenuItemRequest(item.Name, "  nueva  ", 9.99m, to.Id, false));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<MenuItemDto>())!;
        Assert.Equal((9.99m, "nueva", false, to.Id), (updated.Price, updated.Description, updated.IsAvailable, updated.MenuCategoryId));
    }

    [Fact]
    public async Task Item_List_FiltersByCategoryAvailabilityAndSearch()
    {
        var admin = await AdminAsync();
        var category = await CreateCategoryAsync(admin);
        var tag = Guid.NewGuid().ToString("N")[..8];
        var pizza = await CreateItemAsync(admin, category.Id, $"Pizza-{tag}");
        var soldOut = await CreateItemAsync(admin, category.Id, $"Pasta-{tag}", available: false);
        await CreateItemAsync(admin, category.Id, $"Sopa-{tag}");

        var byCategory = await Client(admin).GetFromJsonAsync<List<MenuItemDto>>($"/api/menu-items?categoryId={category.Id}");
        var onlyUnavailable = await Client(admin).GetFromJsonAsync<List<MenuItemDto>>(
            $"/api/menu-items?categoryId={category.Id}&available=false");
        var search = await Client(admin).GetFromJsonAsync<List<MenuItemDto>>(
            $"/api/menu-items?categoryId={category.Id}&search=PIZZA");
        var percent = await Client(admin).GetFromJsonAsync<List<MenuItemDto>>(
            $"/api/menu-items?categoryId={category.Id}&search=%25");

        Assert.Equal(3, byCategory!.Count);
        Assert.Equal([soldOut.Id], onlyUnavailable!.Select(i => i.Id));
        Assert.Equal([pizza.Id], search!.Select(i => i.Id));
        Assert.Empty(percent!);
    }

    [Fact]
    public async Task Item_Availability_KitchenAndAdminCanToggle_WaiterCannot()
    {
        var admin = await AdminAsync();
        var item = await CreateItemAsync(admin, (await CreateCategoryAsync(admin)).Id);
        var kitchen = Client(await TokenForRoleAsync("Kitchen"));
        var waiter = Client(await TokenForRoleAsync("Waiter"));

        var off = await kitchen.PatchAsJsonAsync($"/api/menu-items/{item.Id}/availability", new SetAvailabilityRequest(false));
        var denied = await waiter.PatchAsJsonAsync($"/api/menu-items/{item.Id}/availability", new SetAvailabilityRequest(true));
        var on = await Client(admin).PatchAsJsonAsync($"/api/menu-items/{item.Id}/availability", new SetAvailabilityRequest(true));

        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        Assert.False((await off.Content.ReadFromJsonAsync<MenuItemDto>())!.IsAvailable);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.True((await on.Content.ReadFromJsonAsync<MenuItemDto>())!.IsAvailable);
    }

    [Fact]
    public async Task Item_KitchenCannotCreateOrEdit()
    {
        var admin = await AdminAsync();
        var category = await CreateCategoryAsync(admin);
        var kitchen = Client(await TokenForRoleAsync("Kitchen"));

        var create = await kitchen.PostAsJsonAsync("/api/menu-items", new MenuItemRequest("X", null, 1m, category.Id));

        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task Item_UsedInAnOrder_CannotBeDeleted()
    {
        var admin = await AdminAsync();
        var category = await CreateCategoryAsync(admin);
        var item = await CreateItemAsync(admin, category.Id);
        await AddOrderLineAsync(item.Id);

        var response = await Client(admin, "en").DeleteAsync($"/api/menu-items/{item.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("The item appears in orders and cannot be deleted; mark it unavailable instead.", await TitleAsync(response));
    }

    [Fact]
    public async Task Item_Delete_RemovesIt()
    {
        var admin = await AdminAsync();
        var item = await CreateItemAsync(admin, (await CreateCategoryAsync(admin)).Id);

        var delete = await Client(admin).DeleteAsync($"/api/menu-items/{item.Id}");
        var get = await Client(admin).GetAsync($"/api/menu-items/{item.Id}");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    // ---- Carta ----

    [Fact]
    public async Task Menu_ReturnsActiveCategoriesOrderedWithTheirItems()
    {
        var admin = await AdminAsync();
        var late = await CreateCategoryAsync(admin, $"Bebidas-{Guid.NewGuid():N}", sort: 900_002);
        var early = await CreateCategoryAsync(admin, $"Entradas-{Guid.NewGuid():N}", sort: 900_001);
        var hidden = await CreateCategoryAsync(admin, $"Oculta-{Guid.NewGuid():N}", sort: 900_003, active: false);
        var soup = await CreateItemAsync(admin, early.Id, "Sopa", 5m);
        var soldOut = await CreateItemAsync(admin, early.Id, "Ceviche", 9m, available: false);
        await CreateItemAsync(admin, hidden.Id);
        var waiter = await TokenForRoleAsync("Waiter");

        var menu = await Client(waiter).GetFromJsonAsync<List<MenuCategoryWithItemsDto>>("/api/menu");

        var mine = menu!.Where(c => c.Id == early.Id || c.Id == late.Id || c.Id == hidden.Id).ToList();
        Assert.Equal([early.Id, late.Id], mine.Select(c => c.Id));
        Assert.Equal([soldOut.Id, soup.Id], mine[0].Items.Select(i => i.Id)); // por nombre: Ceviche, Sopa
        Assert.False(mine[0].Items[0].IsAvailable);
        Assert.Empty(mine[1].Items);
    }

    [Fact]
    public async Task Menu_WithoutToken_Returns401()
    {
        var response = await Client().GetAsync("/api/menu");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task AddOrderLineAsync(Guid menuItemId)
    {
        using var scope = database.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var area = new DiningArea { Name = $"A-{Guid.NewGuid():N}" };
        var table = new Table { Number = Random.Shared.Next(100_000, 900_000), Capacity = 2, DiningArea = area };
        var order = new Order { Table = table, WaiterId = Guid.NewGuid() };
        order.Items.Add(new OrderItem { MenuItemId = menuItemId, Quantity = 1, UnitPrice = 1m });
        db.Orders.Add(order);
        await db.SaveChangesAsync();
    }
}
