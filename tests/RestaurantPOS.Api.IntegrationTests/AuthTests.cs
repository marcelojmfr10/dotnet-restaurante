using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using RestaurantPOS.Application.Auth.Dtos;

namespace RestaurantPOS.Api.IntegrationTests;

[Collection(DatabaseTestGroup.Name)]
public sealed class AuthTests(DatabaseFixture database)
{
    private const string StrongPassword = "Passw0rdOk";

    private HttpClient NewClient(string? token = null, string language = "es")
    {
        var client = database.Factory.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    private async Task<string> LoginTokenAsync(string email, string password)
    {
        var response = await NewClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LoginResponse>())!.Token;
    }

    private Task<string> AdminTokenAsync() => LoginTokenAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

    private async Task<(UserDto User, string Email)> CreateUserAsync(string role)
    {
        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@test.local";
        var response = await NewClient(await AdminTokenAsync()).PostAsJsonAsync(
            "/api/users", new CreateUserRequest(email, StrongPassword, "Test User", role));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return ((await response.Content.ReadFromJsonAsync<UserDto>())!, email);
    }

    private static async Task<string?> TitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString();

    [Fact]
    public async Task Login_SeededAdmin_ReturnsTokenAndUser()
    {
        var response = await NewClient().PostAsJsonAsync(
            "/api/auth/login", new LoginRequest(ApiFactory.AdminEmail, ApiFactory.AdminPassword));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        Assert.False(string.IsNullOrWhiteSpace(body.Token));
        Assert.True(body.ExpiresAt > DateTime.UtcNow);
        Assert.Equal(ApiFactory.AdminEmail, body.User.Email);
        Assert.Contains("Admin", body.User.Roles);
    }

    [Theory]
    [InlineData("es", "Correo o contraseña inválidos.")]
    [InlineData("en", "Invalid email or password.")]
    public async Task Login_WrongPasswordOrUnknownUser_Returns401WithSameMessage(string language, string title)
    {
        var wrongPassword = await NewClient(language: language).PostAsJsonAsync(
            "/api/auth/login", new LoginRequest(ApiFactory.AdminEmail, "Wrong123!"));
        var unknownUser = await NewClient(language: language).PostAsJsonAsync(
            "/api/auth/login", new LoginRequest("nobody@test.local", "Whatever123"));

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);
        Assert.Equal(title, await TitleAsync(wrongPassword));
        Assert.Equal(title, await TitleAsync(unknownUser));
    }

    [Fact]
    public async Task Login_EmptyBody_Returns400()
    {
        var response = await NewClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("", ""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_AfterFiveFailures_LocksAccount()
    {
        var (_, email) = await CreateUserAsync("Waiter");
        for (var i = 0; i < 5; i++)
        {
            var failed = await NewClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Wrong123!"));
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        var withCorrectPassword = await NewClient().PostAsJsonAsync(
            "/api/auth/login", new LoginRequest(email, StrongPassword));

        Assert.Equal(HttpStatusCode.Unauthorized, withCorrectPassword.StatusCode);
    }

    [Fact]
    public async Task Me_WithoutToken_Returns401()
    {
        var response = await NewClient().GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithGarbageToken_Returns401()
    {
        var response = await NewClient("not.a.jwt").GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithToken_ReturnsCurrentUser()
    {
        var (created, email) = await CreateUserAsync("Cashier");
        var token = await LoginTokenAsync(email, StrongPassword);

        var response = await NewClient(token).GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = (await response.Content.ReadFromJsonAsync<UserDto>())!;
        Assert.Equal(created.Id, me.Id);
        Assert.Equal(["Cashier"], me.Roles);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Waiter")]
    [InlineData("Kitchen")]
    [InlineData("Cashier")]
    public async Task CreateUser_AsAdmin_CreatesUserWhoCanLogin(string role)
    {
        var (user, email) = await CreateUserAsync(role);

        Assert.Equal([role], user.Roles);
        Assert.True(user.IsActive);
        Assert.False(string.IsNullOrWhiteSpace(await LoginTokenAsync(email, StrongPassword)));
    }

    [Fact]
    public async Task CreateUser_AsWaiter_Returns403()
    {
        var (_, email) = await CreateUserAsync("Waiter");
        var token = await LoginTokenAsync(email, StrongPassword);

        var response = await NewClient(token).PostAsJsonAsync(
            "/api/users", new CreateUserRequest("x@test.local", StrongPassword, "X", "Waiter"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateUser_WithoutToken_Returns401()
    {
        var response = await NewClient().PostAsJsonAsync(
            "/api/users", new CreateUserRequest("x@test.local", StrongPassword, "X", "Waiter"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("es", "Ya existe un usuario con este correo.")]
    [InlineData("en", "A user with this email already exists.")]
    public async Task CreateUser_DuplicateEmail_Returns409(string language, string title)
    {
        var (_, email) = await CreateUserAsync("Waiter");

        var response = await NewClient(await AdminTokenAsync(), language).PostAsJsonAsync(
            "/api/users", new CreateUserRequest(email, StrongPassword, "Dup", "Waiter"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(title, await TitleAsync(response));
    }

    [Fact]
    public async Task CreateUser_WeakPasswordAndBadRole_Returns400WithFieldErrors()
    {
        var response = await NewClient(await AdminTokenAsync()).PostAsJsonAsync(
            "/api/users", new CreateUserRequest("weak@test.local", "abc", "Weak", "Boss"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("Password", out _));
        Assert.True(errors.TryGetProperty("Role", out _));
    }

    [Fact]
    public async Task ListUsers_AdminSeesUsers_WaiterForbidden()
    {
        var (created, email) = await CreateUserAsync("Waiter");

        var asAdmin = await NewClient(await AdminTokenAsync()).GetAsync("/api/users");
        var asWaiter = await NewClient(await LoginTokenAsync(email, StrongPassword)).GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.OK, asAdmin.StatusCode);
        var users = (await asAdmin.Content.ReadFromJsonAsync<List<UserDto>>())!;
        Assert.Contains(users, u => u.Id == created.Id);
        Assert.Equal(HttpStatusCode.Forbidden, asWaiter.StatusCode);
    }

    [Fact]
    public async Task Deactivate_PreventsLogin_AndReactivateRestoresIt()
    {
        var (user, email) = await CreateUserAsync("Waiter");
        var admin = NewClient(await AdminTokenAsync());

        var off = await admin.PatchAsJsonAsync($"/api/users/{user.Id}/active", new SetUserActiveRequest(false));
        var loginWhileOff = await NewClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, StrongPassword));
        var on = await admin.PatchAsJsonAsync($"/api/users/{user.Id}/active", new SetUserActiveRequest(true));
        var loginWhenOn = await NewClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, StrongPassword));

        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, loginWhileOff.StatusCode);
        Assert.Equal(HttpStatusCode.OK, on.StatusCode);
        Assert.Equal(HttpStatusCode.OK, loginWhenOn.StatusCode);
    }

    [Fact]
    public async Task SetActive_UnknownUser_Returns404()
    {
        var response = await NewClient(await AdminTokenAsync()).PatchAsJsonAsync(
            $"/api/users/{Guid.NewGuid()}/active", new SetUserActiveRequest(false));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

