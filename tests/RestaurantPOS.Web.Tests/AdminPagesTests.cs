using System.Net;
using Bunit;
using MudBlazor;
using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Application.Menu.Dtos;
using RestaurantPOS.Application.Tables.Dtos;
using RestaurantPOS.Domain.Enums;
using RestaurantPOS.Web.Pages;
using RestaurantPOS.Web.Tests.Support;

namespace RestaurantPOS.Web.Tests;

public sealed class AdminPagesTests : PosTestContext
{
    private readonly MenuCategoryDto _category = new(Guid.NewGuid(), "Platos", 1, true, 1);
    private readonly TableDto _table = Data.Table(3, TableStatus.Available);

    private MenuItemDto Dish => new(Guid.Parse("11111111-1111-1111-1111-111111111111"),
        "Lomo", null, 12m, true, _category.Id, _category.Name);

    private IRenderedComponent<MudDialogProvider> Dialogs { get; set; } = null!;

    private IRenderedComponent<T> Page<T>(string ready) where T : Microsoft.AspNetCore.Components.IComponent
    {
        Dialogs = Render<MudDialogProvider>();
        var page = Render<T>();
        page.WaitForElement(ready);
        return page;
    }

    private IRenderedComponent<AdminMenu> MenuPage()
    {
        SignIn("Admin");
        Api.On(HttpMethod.Get, "/api/menu-categories?includeInactive=true", new[] { _category });
        Api.On(HttpMethod.Get, "/api/menu-items", new[] { Dish });
        return Page<AdminMenu>("[data-testid=add-category]");
    }

    private IRenderedComponent<AdminTables> TablesPage()
    {
        SignIn("Admin");
        Api.On(HttpMethod.Get, "/api/dining-areas", new[] { Data.Hall });
        Api.On(HttpMethod.Get, "/api/tables", new[] { _table });
        return Page<AdminTables>("[data-testid=add-area]");
    }

    private void Type(string field, string value) => Dialogs.WaitForElement($"[data-testid={field}]").Change(value);

    private void Save() => Dialogs.Find("[data-testid=save]").Click();

    private void WaitForRequest(HttpMethod method, string path, params string[] bodyParts) =>
        Dialogs.WaitForAssertion(() => Assert.Contains(Api.Requests, r =>
            r.Method == method && r.Path == path && bodyParts.All(p => r.Body!.Contains(p, StringComparison.Ordinal))));

    [Fact]
    public void Menu_CreatesACategory()
    {
        var page = MenuPage();
        Api.On(HttpMethod.Post, "/api/menu-categories", _category, HttpStatusCode.Created);

        page.Find("[data-testid=add-category]").Click();
        Type("name", "Bebidas");
        Save();

        WaitForRequest(HttpMethod.Post, "/api/menu-categories", "\"name\":\"Bebidas\"", "\"isActive\":true");
    }

    [Fact]
    public void Menu_CreatesADishInTheChosenCategory()
    {
        var page = MenuPage();
        Api.On(HttpMethod.Post, "/api/menu-items", Dish, HttpStatusCode.Created);

        page.Find($"[data-testid=add-dish-{_category.Id}]").Click();
        Type("name", "Pasta");
        Type("price", "9.5");
        Save();

        WaitForRequest(HttpMethod.Post, "/api/menu-items", "\"price\":9.5", _category.Id.ToString());
    }

    [Fact]
    public void Menu_InvalidDish_IsNotSent()
    {
        var page = MenuPage();

        page.Find($"[data-testid=add-dish-{_category.Id}]").Click();
        Dialogs.WaitForElement("[data-testid=save]").Click();

        Assert.DoesNotContain(Api.Requests, r => r.Method == HttpMethod.Post);
    }

    [Fact]
    public void Menu_EditsADishKeepingItsData()
    {
        var page = MenuPage();
        Api.On(HttpMethod.Put, $"/api/menu-items/{Dish.Id}", Dish);

        page.Find($"[data-testid=edit-dish-{Dish.Id}]").Click();
        Type("price", "13");
        Save();

        WaitForRequest(HttpMethod.Put, $"/api/menu-items/{Dish.Id}", "\"name\":\"Lomo\"", "\"price\":13");
    }

    [Fact]
    public void Menu_DeletesADishAfterConfirming()
    {
        var page = MenuPage();
        Api.On(HttpMethod.Delete, $"/api/menu-items/{Dish.Id}", status: HttpStatusCode.NoContent);

        page.Find($"[data-testid=delete-dish-{Dish.Id}]").Click();
        Dialogs.WaitForElement("[data-testid=confirm]");
        Assert.DoesNotContain(Api.Requests, r => r.Method == HttpMethod.Delete);
        Dialogs.Find("[data-testid=confirm]").Click();

        page.WaitForAssertion(() => Assert.Contains(Api.Requests, r => r.Method == HttpMethod.Delete));
    }

    [Fact]
    public void Tables_CreatesAnAreaAndShowsTheApiConflict()
    {
        var page = TablesPage();
        Api.On(HttpMethod.Post, "/api/dining-areas", new { title = "Ya existe un área con ese nombre" }, HttpStatusCode.Conflict);

        page.Find("[data-testid=add-area]").Click();
        Type("name", "Salón");
        Save();

        Dialogs.WaitForAssertion(() => Assert.Contains("Ya existe un área con ese nombre", Dialogs.Markup));
        Assert.NotEmpty(Dialogs.FindAll("[data-testid=save]"));
    }

    [Fact]
    public void Tables_CreatesATableInTheChosenArea()
    {
        var page = TablesPage();
        Api.On(HttpMethod.Post, "/api/tables", _table, HttpStatusCode.Created);

        page.Find($"[data-testid=add-table-{Data.Hall.Id}]").Click();
        Type("number", "8");
        Type("capacity", "6");
        Save();

        WaitForRequest(HttpMethod.Post, "/api/tables", "\"number\":8", "\"capacity\":6", Data.Hall.Id.ToString());
    }

    [Fact]
    public void Users_CreatesAWaiterByDefault()
    {
        var admin = SignIn("Admin");
        Api.On(HttpMethod.Get, "/api/users", new[] { admin });
        Api.On(HttpMethod.Post, "/api/users", UserWith("Waiter"), HttpStatusCode.Created);
        var page = Page<AdminUsers>("[data-testid=add-user]");

        page.Find("[data-testid=add-user]").Click();
        Type("name", "Luis");
        Type("email", "luis@test.local");
        Type("password", "Passw0rdOk");
        Save();

        WaitForRequest(HttpMethod.Post, "/api/users", "\"role\":\"Waiter\"", "luis@test.local");
    }

    [Fact]
    public void Users_WeakPassword_ShowsTheSharedValidationMessage()
    {
        var admin = SignIn("Admin");
        Api.On(HttpMethod.Get, "/api/users", new[] { admin });
        var page = Page<AdminUsers>("[data-testid=add-user]");

        page.Find("[data-testid=add-user]").Click();
        Type("name", "Luis");
        Type("email", "luis@test.local");
        Type("password", "solominusculas");
        Save();

        Assert.DoesNotContain(Api.Requests, r => r.Method == HttpMethod.Post);
        Assert.Contains("mayúscula", Dialogs.Markup);
    }

    [Fact]
    public void Users_DeactivatesAnother_ButNotYourself()
    {
        var admin = SignIn("Admin");
        var other = new UserDto(Guid.NewGuid(), "o@test.local", "Otro", ["Waiter"], true);
        Api.On(HttpMethod.Get, "/api/users", new[] { admin, other });
        Api.On(HttpMethod.Patch, $"/api/users/{other.Id}/active", other with { IsActive = false });
        var page = Page<AdminUsers>("[data-testid=add-user]");

        Assert.True(page.Find($"[data-testid=active-{admin.Id}]").HasAttribute("disabled"));
        page.Find($"[data-testid=active-{other.Id}]").Change(false);

        page.WaitForAssertion(() => Assert.Contains(Api.Requests,
            r => r.Method == HttpMethod.Patch && r.Body!.Contains("\"isActive\":false", StringComparison.Ordinal)));
    }
}
