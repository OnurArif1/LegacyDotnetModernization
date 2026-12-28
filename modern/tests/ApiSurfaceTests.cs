using System.Net;
using System.Text.Json;

namespace StockOrders.Api.Tests;

public class ApiSurfaceTests(ApiFixture api)
{
    [Fact]
    public async Task Unknown_route_returns_problem_details()
    {
        await (await api.CreateApiClient().GetAsync("/api/unknown")).ReadProblemAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task OpenApi_document_describes_every_endpoint()
    {
        var response = await api.CreateApiClient().GetAsync("/openapi/v1.json");
        var document = await response.ReadAsync<JsonElement>();

        var paths = document.GetProperty("paths").EnumerateObject().Select(p => p.Name).Order();
        Assert.Equal(
        [
            "/api/auth/csrf", "/api/auth/login", "/api/auth/logout", "/api/auth/me",
            "/api/orders", "/api/orders/{id}", "/api/orders/{id}/cancel",
            "/api/products", "/api/products/{id}"
        ], paths);
    }

    [Fact]
    public async Task Dates_are_sent_as_utc()
    {
        var admin = await api.SignInAsync("admin");
        var product = await admin.AddProductAsync(stock: 1);

        var response = await admin.PostOrderAsync((product.Id, 1));

        var order = await response.ReadAsync<JsonElement>(HttpStatusCode.Created);
        Assert.EndsWith("Z", order.GetProperty("createdAt").GetString());
        Assert.Equal("Active", order.GetProperty("status").GetString());
    }
}
