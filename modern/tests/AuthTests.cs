using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using StockOrders.Api.Auth;
using StockOrders.Api.Contracts;
using StockOrders.Api.Data;

namespace StockOrders.Api.Tests;

public class AuthTests(ApiFixture api)
{
    [Theory]
    [InlineData("/api/auth/me")]
    [InlineData("/api/products")]
    [InlineData("/api/products/1")]
    [InlineData("/api/orders")]
    [InlineData("/api/orders/1")]
    public async Task Anonymous_requests_are_rejected(string url)
    {
        var response = await api.CreateApiClient().GetAsync(url);

        await response.ReadProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_returns_the_user_and_starts_a_session()
    {
        var client = api.CreateApiClient();

        var user = await (await client.LoginAsync("staff", ApiFixture.Password)).ReadAsync<UserResponse>();
        var current = await (await client.GetAsync("/api/auth/me")).ReadAsync<UserResponse>();

        Assert.Equal(new UserResponse("staff", "Test staff", UserRoles.Staff), user);
        Assert.Equal(user, current);
    }

    [Fact]
    public async Task Authentication_cookie_is_hidden_from_scripts()
    {
        var response = await api.CreateApiClient().LoginAsync("staff", ApiFixture.Password);

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("StockOrders.Auth="));
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=lax", cookie);
    }

    [Theory]
    [InlineData("staff", "wrong-password")]
    [InlineData("nobody", ApiFixture.Password)]
    public async Task Wrong_credentials_get_the_same_answer(string userName, string password)
    {
        var client = api.CreateApiClient();

        var problem = await (await client.LoginAsync(userName, password)).ReadProblemAsync(HttpStatusCode.Unauthorized);

        Assert.Equal("The user name or password is incorrect.", problem.Detail);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var client = await api.SignInAsync("staff");

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Legacy_password_hash_is_accepted_and_upgraded()
    {
        const string userName = "legacy-user";
        var legacyHash = CreateLegacyHash(ApiFixture.Password);
        await api.AddUserAsync(userName, UserRoles.Staff, legacyHash);

        (await api.CreateApiClient().LoginAsync(userName, ApiFixture.Password)).EnsureSuccessStatusCode();
        var upgradedHash = await api.GetPasswordHashAsync(userName);
        var secondLogin = await api.CreateApiClient().LoginAsync(userName, ApiFixture.Password);

        Assert.NotEqual(legacyHash, upgradedHash);
        Assert.Equal(1, Convert.FromBase64String(upgradedHash)[0]);
        Assert.Equal(HttpStatusCode.OK, secondLogin.StatusCode);
        Assert.Equal(upgradedHash, await api.GetPasswordHashAsync(userName));
    }

    [Fact]
    public async Task Login_requires_a_csrf_token()
    {
        var response = await api.CreateApiClient().PostAsync(
            "/api/auth/login", new { userName = "staff", password = ApiFixture.Password });

        await response.ReadProblemAsync(HttpStatusCode.BadRequest);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Changes_without_a_csrf_token_are_rejected()
    {
        var admin = await api.SignInAsync("admin");
        var product = await admin.AddProductAsync(stock: 5);
        admin.Http.DefaultRequestHeaders.Remove(CsrfMiddleware.HeaderName);

        var response = await admin.PostOrderAsync((product.Id, 1));

        await response.ReadProblemAsync(HttpStatusCode.BadRequest);
        Assert.Equal(5, await admin.GetStockAsync(product.Id));
    }

    [Fact]
    public async Task Csrf_token_from_before_login_is_rejected()
    {
        var client = api.CreateApiClient();
        await client.RefreshCsrfTokenAsync();
        (await client.Http.PostAsJsonAsync("/api/auth/login", new { userName = "staff", password = ApiFixture.Password }))
            .EnsureSuccessStatusCode();

        var response = await client.PostAsync("/api/auth/logout");

        await response.ReadProblemAsync(HttpStatusCode.BadRequest);
    }

    /// <summary>The format written by System.Web.Helpers.Crypto.HashPassword.</summary>
    private static string CreateLegacyHash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, 1000, HashAlgorithmName.SHA1, 32);
        return Convert.ToBase64String([0, .. salt, .. key]);
    }
}
