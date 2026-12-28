using System.Net;
using StockOrders.Api.Contracts;

namespace StockOrders.Api.Tests;

public class ProductTests(ApiFixture api)
{
    private static object Request(
        string? sku = null, string name = "Test product", object? price = null, object? stock = null, byte[]? rowVersion = null) => new
    {
        sku = sku ?? $"T-{Guid.NewGuid():N}"[..20],
        name,
        category = "Test",
        unitPrice = price ?? 12.5m,
        stockQuantity = stock ?? 10,
        rowVersion
    };

    [Fact]
    public async Task Staff_cannot_add_or_change_products()
    {
        var admin = await api.SignInAsync("admin");
        var staff = await api.SignInAsync("staff");
        var product = await admin.AddProductAsync(stock: 5);

        var create = await staff.PostAsync("/api/products", Request());
        var update = await staff.PutAsync($"/api/products/{product.Id}", Request(rowVersion: product.RowVersion));

        await create.ReadProblemAsync(HttpStatusCode.Forbidden);
        await update.ReadProblemAsync(HttpStatusCode.Forbidden);
        Assert.Equivalent(product, await staff.GetProductAsync(product.Id));
    }

    [Fact]
    public async Task Admin_can_add_a_product()
    {
        var admin = await api.SignInAsync("admin");

        var response = await admin.PostAsync("/api/products", Request(sku: "  ADD-1  ", price: 12.34m, stock: 7));
        var product = await response.ReadAsync<ProductResponse>(HttpStatusCode.Created);

        Assert.Equal(("ADD-1", 12.34m, 7), (product.Sku, product.UnitPrice, product.StockQuantity));
        Assert.EndsWith($"/api/products/{product.Id}", response.Headers.Location!.ToString());
        Assert.Equivalent(product, await admin.GetProductAsync(product.Id));
    }

    [Fact]
    public async Task Admin_can_change_a_product()
    {
        var admin = await api.SignInAsync("admin");
        var product = await admin.AddProductAsync(stock: 5);

        var response = await admin.PutAsync($"/api/products/{product.Id}",
            Request(product.Sku, "Renamed", 99.99m, 8, product.RowVersion));
        var changed = await response.ReadAsync<ProductResponse>();

        Assert.Equal(("Renamed", 99.99m, 8), (changed.Name, changed.UnitPrice, changed.StockQuantity));
        Assert.NotEqual(product.RowVersion, changed.RowVersion);
        Assert.Equivalent(changed, await admin.GetProductAsync(product.Id));
    }

    [Fact]
    public async Task Duplicate_sku_is_rejected_on_add_and_change()
    {
        var admin = await api.SignInAsync("admin");
        var first = await admin.AddProductAsync(stock: 1);
        var second = await admin.AddProductAsync(stock: 1);

        var create = await admin.PostAsync("/api/products", Request(first.Sku));
        var update = await admin.PutAsync($"/api/products/{second.Id}", Request(first.Sku, rowVersion: second.RowVersion));

        Assert.Contains("SKU", (await create.ReadProblemAsync(HttpStatusCode.Conflict)).Detail);
        Assert.Contains("SKU", (await update.ReadProblemAsync(HttpStatusCode.Conflict)).Detail);
    }

    [Fact]
    public async Task Change_based_on_stale_stock_is_rejected()
    {
        var admin = await api.SignInAsync("admin");
        var product = await admin.AddProductAsync(stock: 10);
        (await admin.PostOrderAsync((product.Id, 3))).EnsureSuccessStatusCode();

        var response = await admin.PutAsync($"/api/products/{product.Id}",
            Request(product.Sku, stock: 10, rowVersion: product.RowVersion));

        await response.ReadProblemAsync(HttpStatusCode.Conflict);
        Assert.Equal(7, await admin.GetStockAsync(product.Id));
    }

    [Theory]
    [InlineData("-0.01", 1, "UnitPrice")]
    [InlineData("1000000", 1, "UnitPrice")]
    [InlineData("1.999", 1, "UnitPrice")]
    [InlineData("1", -1, "StockQuantity")]
    [InlineData("1", 1000001, "StockQuantity")]
    public async Task Invalid_numbers_are_rejected(string price, int stock, string field)
    {
        var admin = await api.SignInAsync("admin");

        var response = await admin.PostAsync("/api/products",
            Request(price: decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture), stock: stock));

        Assert.Equal([field], (await response.ReadProblemAsync(HttpStatusCode.BadRequest)).Errors.Keys);
    }

    [Fact]
    public async Task Missing_fields_are_all_reported()
    {
        var admin = await api.SignInAsync("admin");

        var problem = await (await admin.PutAsync("/api/products/1", new { name = "   " }))
            .ReadProblemAsync(HttpStatusCode.BadRequest);

        Assert.Equal(["Category", "Name", "RowVersion", "Sku", "StockQuantity", "UnitPrice"], problem.Errors.Keys.Order());
    }

    [Fact]
    public async Task Unknown_product_returns_404()
    {
        var admin = await api.SignInAsync("admin");

        await (await admin.GetAsync("/api/products/999999")).ReadProblemAsync(HttpStatusCode.NotFound);
        await (await admin.PutAsync("/api/products/999999", Request(rowVersion: new byte[8])))
            .ReadProblemAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Search_matches_name_or_sku_and_is_paged()
    {
        var admin = await api.SignInAsync("admin");
        var tag = $"{Guid.NewGuid():N}"[..12];
        var c = await admin.AddProductAsync(1, name: $"C {tag}");
        var a = await admin.AddProductAsync(1, name: $"A {tag}");
        var b = await admin.AddProductAsync(1, name: $"B {tag}");

        var first = await SearchAsync(admin, tag, "&pageSize=2");
        var pastTheEnd = await SearchAsync(admin, tag, "&pageSize=2&page=2147483647");
        var bySku = await SearchAsync(admin, b.Sku[3..]);

        Assert.Equal([a.Id, b.Id], first.Items.Select(p => p.Id));
        Assert.Equal((1, 2, 3), (first.Page, first.TotalPages, first.TotalCount));
        Assert.Equal([c.Id], pastTheEnd.Items.Select(p => p.Id));
        Assert.Equal(2, pastTheEnd.Page);
        Assert.Equal([b.Id], bySku.Items.Select(p => p.Id));
    }

    [Fact]
    public async Task Search_treats_wildcards_as_text()
    {
        var admin = await api.SignInAsync("admin");
        var tag = $"{Guid.NewGuid():N}"[..12];
        await admin.AddProductAsync(1, name: $"{tag} plain");
        var percent = await admin.AddProductAsync(1, name: $"{tag}%plain");

        var result = await SearchAsync(admin, $"{tag}%");
        var empty = await SearchAsync(admin, $"{tag}_");

        Assert.Equal([percent.Id], result.Items.Select(p => p.Id));
        Assert.Empty(empty.Items);
        Assert.Equal((1, 1, 0), (empty.Page, empty.TotalPages, empty.TotalCount));
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=abc")]
    public async Task Invalid_paging_is_rejected(string query)
    {
        var staff = await api.SignInAsync("staff");

        await (await staff.GetAsync($"/api/products?{query}")).ReadProblemAsync(HttpStatusCode.BadRequest);
        await (await staff.GetAsync($"/api/orders?{query}")).ReadProblemAsync(HttpStatusCode.BadRequest);
    }

    private static async Task<PagedResult<ProductListItem>> SearchAsync(ApiClient client, string search, string extra = "") =>
        await (await client.GetAsync($"/api/products?search={Uri.EscapeDataString(search)}{extra}"))
            .ReadAsync<PagedResult<ProductListItem>>();
}
