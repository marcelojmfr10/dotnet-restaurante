using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Application.Tables.Dtos;
using RestaurantPOS.Domain.Entities;
using RestaurantPOS.Domain.Enums;
using RestaurantPOS.Infrastructure.Persistence;

namespace RestaurantPOS.Api.IntegrationTests;

[Collection(DatabaseTestGroup.Name)]
public sealed class TablesTests(DatabaseFixture database)
{
    private const string Password = "Passw0rdOk";
    private static int _nextNumber = 1000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static int NextNumber() => Interlocked.Increment(ref _nextNumber);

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

    private async Task<DiningAreaDto> CreateAreaAsync(string admin, string? name = null)
    {
        var response = await Client(admin).PostAsJsonAsync(
            "/api/dining-areas", new DiningAreaRequest(name ?? $"Area-{Guid.NewGuid():N}"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DiningAreaDto>())!;
    }

    private async Task<TableDto> CreateTableAsync(string admin, Guid areaId, int? number = null, int capacity = 4)
    {
        var response = await Client(admin).PostAsJsonAsync(
            "/api/tables", new TableRequest(number ?? NextNumber(), capacity, areaId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TableDto>(Json))!;
    }

    private static async Task<string?> TitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString();

    private async Task OccupyWithOrderAsync(Guid tableId)
    {
        using var scope = database.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var table = await db.Tables.FindAsync(tableId);
        table!.Occupy();
        db.Orders.Add(new Order { TableId = tableId, WaiterId = Guid.NewGuid() });
        await db.SaveChangesAsync();
    }

    // ---- Áreas ----

    [Fact]
    public async Task Area_Crud_HappyPath()
    {
        var admin = await AdminAsync();
        var area = await CreateAreaAsync(admin, $"Salon-{Guid.NewGuid():N}");

        var renamed = $"Terraza-{Guid.NewGuid():N}";
        var update = await Client(admin).PutAsJsonAsync($"/api/dining-areas/{area.Id}", new DiningAreaRequest(renamed));
        var get = await Client(admin).GetFromJsonAsync<DiningAreaDto>($"/api/dining-areas/{area.Id}");
        var list = await Client(admin).GetFromJsonAsync<List<DiningAreaDto>>("/api/dining-areas");
        var delete = await Client(admin).DeleteAsync($"/api/dining-areas/{area.Id}");
        var afterDelete = await Client(admin).GetAsync($"/api/dining-areas/{area.Id}");

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(renamed, get!.Name);
        Assert.Contains(list!, a => a.Id == area.Id);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Theory]
    [InlineData("es", "Ya existe un área con este nombre.")]
    [InlineData("en", "A dining area with this name already exists.")]
    public async Task Area_DuplicateName_Returns409(string language, string title)
    {
        var admin = await AdminAsync();
        var area = await CreateAreaAsync(admin);

        var response = await Client(admin, language).PostAsJsonAsync(
            "/api/dining-areas", new DiningAreaRequest(area.Name));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(title, await TitleAsync(response));
    }

    [Fact]
    public async Task Area_BlankName_Returns400()
    {
        var response = await Client(await AdminAsync()).PostAsJsonAsync("/api/dining-areas", new DiningAreaRequest(" "));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Area_UnknownId_Returns404()
    {
        var response = await Client(await AdminAsync()).GetAsync($"/api/dining-areas/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Área no encontrada.", await TitleAsync(response));
    }

    [Fact]
    public async Task Area_WaiterCanReadButNotWrite()
    {
        var admin = await AdminAsync();
        var area = await CreateAreaAsync(admin);
        var waiter = await TokenForRoleAsync("Waiter");

        var read = await Client(waiter).GetAsync("/api/dining-areas");
        var create = await Client(waiter).PostAsJsonAsync("/api/dining-areas", new DiningAreaRequest("Nope"));
        var delete = await Client(waiter).DeleteAsync($"/api/dining-areas/{area.Id}");

        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }

    [Fact]
    public async Task Area_WithoutToken_Returns401()
    {
        var response = await Client().GetAsync("/api/dining-areas");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Area_DeleteWithTables_Returns409_UntilTablesAreRemoved()
    {
        var admin = await AdminAsync();
        var area = await CreateAreaAsync(admin);
        var table = await CreateTableAsync(admin, area.Id);

        var blocked = await Client(admin).DeleteAsync($"/api/dining-areas/{area.Id}");
        await Client(admin).DeleteAsync($"/api/tables/{table.Id}");
        var allowed = await Client(admin).DeleteAsync($"/api/dining-areas/{area.Id}");

        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
    }

    // ---- Mesas ----

    [Fact]
    public async Task Table_Create_StartsAvailable_WithAreaName()
    {
        var admin = await AdminAsync();
        var area = await CreateAreaAsync(admin);

        var table = await CreateTableAsync(admin, area.Id, capacity: 6);

        Assert.Equal(TableStatus.Available, table.Status);
        Assert.Equal(6, table.Capacity);
        Assert.Equal(area.Name, table.DiningAreaName);
        var areaAfter = await Client(admin).GetFromJsonAsync<DiningAreaDto>($"/api/dining-areas/{area.Id}");
        Assert.Equal(1, areaAfter!.TableCount);
    }

    [Theory]
    [InlineData("es", "Ya existe una mesa con este número.")]
    [InlineData("en", "A table with this number already exists.")]
    public async Task Table_DuplicateNumber_Returns409(string language, string title)
    {
        var admin = await AdminAsync();
        var area = await CreateAreaAsync(admin);
        var existing = await CreateTableAsync(admin, area.Id);

        var response = await Client(admin, language).PostAsJsonAsync(
            "/api/tables", new TableRequest(existing.Number, 2, area.Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(title, await TitleAsync(response));
    }

    [Fact]
    public async Task Table_UnknownArea_Returns404()
    {
        var response = await Client(await AdminAsync()).PostAsJsonAsync(
            "/api/tables", new TableRequest(NextNumber(), 4, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Table_InvalidValues_Returns400WithFieldErrors()
    {
        var response = await Client(await AdminAsync()).PostAsJsonAsync(
            "/api/tables", new TableRequest(0, 0, Guid.Empty));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("Number", out _));
        Assert.True(errors.TryGetProperty("Capacity", out _));
        Assert.True(errors.TryGetProperty("DiningAreaId", out _));
    }

    [Fact]
    public async Task Table_Update_ChangesFields_AndRejectsNumberOfAnotherTable()
    {
        var admin = await AdminAsync();
        var area = await CreateAreaAsync(admin);
        var other = await CreateAreaAsync(admin);
        var first = await CreateTableAsync(admin, area.Id);
        var second = await CreateTableAsync(admin, area.Id);

        var newNumber = NextNumber();
        var ok = await Client(admin).PutAsJsonAsync($"/api/tables/{first.Id}", new TableRequest(newNumber, 8, other.Id));
        var clash = await Client(admin).PutAsJsonAsync($"/api/tables/{first.Id}", new TableRequest(second.Number, 8, other.Id));
        var sameNumber = await Client(admin).PutAsJsonAsync($"/api/tables/{first.Id}", new TableRequest(newNumber, 2, other.Id));

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var updated = (await ok.Content.ReadFromJsonAsync<TableDto>(Json))!;
        Assert.Equal((newNumber, 8, other.Id), (updated.Number, updated.Capacity, updated.DiningAreaId));
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
        Assert.Equal(HttpStatusCode.OK, sameNumber.StatusCode);
    }

    [Fact]
    public async Task Table_List_FiltersByAreaAndStatus()
    {
        var admin = await AdminAsync();
        var area = await CreateAreaAsync(admin);
        var free = await CreateTableAsync(admin, area.Id);
        var reserved = await CreateTableAsync(admin, area.Id);
        await Client(admin).PatchAsJsonAsync($"/api/tables/{reserved.Id}/status", new SetTableStatusRequest(TableStatus.Reserved), Json);

        var inArea = await Client(admin).GetFromJsonAsync<List<TableDto>>($"/api/tables?areaId={area.Id}", Json);
        var onlyReserved = await Client(admin).GetFromJsonAsync<List<TableDto>>(
            $"/api/tables?areaId={area.Id}&status=Reserved", Json);
        var badStatus = await Client(admin).GetAsync("/api/tables?status=Nope");

        // Orden por número: free se creó antes (número menor) que reserved.
        Assert.Equal([free.Id, reserved.Id], inArea!.Select(t => t.Id));
        Assert.Equal([reserved.Id], onlyReserved!.Select(t => t.Id));
        Assert.Equal(HttpStatusCode.BadRequest, badStatus.StatusCode);
    }

    [Fact]
    public async Task Table_WaiterCanChangeStatus_Manually()
    {
        var admin = await AdminAsync();
        var table = await CreateTableAsync(admin, (await CreateAreaAsync(admin)).Id);
        var waiter = Client(await TokenForRoleAsync("Waiter"));

        var reserve = await waiter.PatchAsJsonAsync($"/api/tables/{table.Id}/status", new SetTableStatusRequest(TableStatus.Reserved), Json);
        var release = await waiter.PatchAsJsonAsync($"/api/tables/{table.Id}/status", new SetTableStatusRequest(TableStatus.Available), Json);
        var outOfService = await waiter.PatchAsJsonAsync($"/api/tables/{table.Id}/status", new SetTableStatusRequest(TableStatus.OutOfService), Json);

        Assert.Equal(HttpStatusCode.OK, reserve.StatusCode);
        Assert.Equal(TableStatus.Reserved, (await reserve.Content.ReadFromJsonAsync<TableDto>(Json))!.Status);
        Assert.Equal(HttpStatusCode.OK, release.StatusCode);
        Assert.Equal(TableStatus.OutOfService, (await outOfService.Content.ReadFromJsonAsync<TableDto>(Json))!.Status);
    }

    [Fact]
    public async Task Table_KitchenCannotChangeStatus_OrCreate()
    {
        var admin = await AdminAsync();
        var area = await CreateAreaAsync(admin);
        var table = await CreateTableAsync(admin, area.Id);
        var kitchen = Client(await TokenForRoleAsync("Kitchen"));

        var status = await kitchen.PatchAsJsonAsync($"/api/tables/{table.Id}/status", new SetTableStatusRequest(TableStatus.Reserved), Json);
        var create = await kitchen.PostAsJsonAsync("/api/tables", new TableRequest(NextNumber(), 4, area.Id));
        var read = await kitchen.GetAsync("/api/tables");

        Assert.Equal(HttpStatusCode.Forbidden, status.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
    }

    [Theory]
    [InlineData("es", "Una mesa pasa a ocupada solo al abrir un pedido.")]
    [InlineData("en", "A table becomes occupied only by opening an order.")]
    public async Task Table_SetOccupiedManually_Returns409(string language, string title)
    {
        var admin = await AdminAsync();
        var table = await CreateTableAsync(admin, (await CreateAreaAsync(admin)).Id);

        var response = await Client(admin, language).PatchAsJsonAsync(
            $"/api/tables/{table.Id}/status", new SetTableStatusRequest(TableStatus.Occupied), Json);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(title, await TitleAsync(response));
    }

    [Fact]
    public async Task Table_InvalidStatusName_Returns400()
    {
        var admin = await AdminAsync();
        var table = await CreateTableAsync(admin, (await CreateAreaAsync(admin)).Id);
        using var content = new StringContent("{\"status\":\"Broken\"}", System.Text.Encoding.UTF8, "application/json");

        var response = await Client(admin).PatchAsync($"/api/tables/{table.Id}/status", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Table_Occupied_CannotChangeStatusOrBeDeleted()
    {
        var admin = await AdminAsync();
        var table = await CreateTableAsync(admin, (await CreateAreaAsync(admin)).Id);
        await OccupyWithOrderAsync(table.Id);

        var status = await Client(admin).PatchAsJsonAsync(
            $"/api/tables/{table.Id}/status", new SetTableStatusRequest(TableStatus.Available), Json);
        var delete = await Client(admin).DeleteAsync($"/api/tables/{table.Id}");

        Assert.Equal(HttpStatusCode.Conflict, status.StatusCode);
        Assert.Contains(table.Number.ToString(System.Globalization.CultureInfo.InvariantCulture), await TitleAsync(status), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
    }

    [Fact]
    public async Task Table_Delete_RemovesIt()
    {
        var admin = await AdminAsync();
        var table = await CreateTableAsync(admin, (await CreateAreaAsync(admin)).Id);

        var delete = await Client(admin).DeleteAsync($"/api/tables/{table.Id}");
        var get = await Client(admin).GetAsync($"/api/tables/{table.Id}");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }
}

