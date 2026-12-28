using System.Net;
using StockOrders.Api.Contracts;
using StockOrders.Api.Data;

namespace StockOrders.Api.Tests;

public class OrderTests(ApiFixture api)
{
    [Fact]
    public async Task Order_takes_items_out_of_stock_at_the_current_price()
    {
        var admin = await api.SignInAsync("admin");
        var staff = await api.SignInAsync("staff");
        var hammer = await admin.AddProductAsync(stock: 10, price: 12.5m);
        var drill = await admin.AddProductAsync(stock: 4, price: 99.99m);

        var response = await staff.PostOrderAsync((drill.Id, 2), (hammer.Id, 3));
        var order = await response.ReadAsync<OrderResponse>(HttpStatusCode.Created);

        Assert.Equal((OrderStatus.Active, 237.48m, "Test staff"), (order.Status, order.TotalAmount, order.CreatedBy));
        Assert.Equal(2, order.Items.Count);
        Assert.Equal(DateTimeKind.Utc, order.CreatedAt.Kind);
        Assert.EndsWith($"/api/orders/{order.Id}", response.Headers.Location!.ToString());
        Assert.Equal(7, await staff.GetStockAsync(hammer.Id));
        Assert.Equal(2, await staff.GetStockAsync(drill.Id));
    }

    [Fact]
    public async Task Order_keeps_its_price_when_the_product_price_changes()
    {
        var admin = await api.SignInAsync("admin");
        var product = await admin.AddProductAsync(stock: 10, price: 5m);
        var order = await CreateOrderAsync(admin, (product.Id, 2));
        var current = await admin.GetProductAsync(product.Id);

        (await admin.PutAsync($"/api/products/{product.Id}", new
        {
            current.Sku, current.Name, current.Category, unitPrice = 50m, current.StockQuantity, current.RowVersion
        })).EnsureSuccessStatusCode();

        var reloaded = await GetOrderAsync(admin, order.Id);
        Assert.Equal((10m, 5m), (reloaded.TotalAmount, reloaded.Items[0].UnitPrice));
    }

    [Fact]
    public async Task Order_can_take_the_last_item()
    {
        var admin = await api.SignInAsync("admin");
        var product = await admin.AddProductAsync(stock: 3);

        await CreateOrderAsync(admin, (product.Id, 3));

        Assert.Equal(0, await admin.GetStockAsync(product.Id));
    }

    [Fact]
    public async Task Order_above_stock_is_rejected_and_changes_nothing()
    {
        var admin = await api.SignInAsync("admin");
        var available = await admin.AddProductAsync(stock: 10);
        var scarce = await admin.AddProductAsync(stock: 2, name: "Scarce product");

        var problem = await (await admin.PostOrderAsync((available.Id, 1), (scarce.Id, 3)))
            .ReadProblemAsync(HttpStatusCode.Conflict);

        Assert.Equal("Not enough stock for Scarce product: 3 requested, 2 available.", problem.Detail);
        Assert.Equal(10, await admin.GetStockAsync(available.Id));
        Assert.Equal(2, await admin.GetStockAsync(scarce.Id));
    }

    [Fact]
    public async Task Repeated_lines_are_added_up_before_the_stock_check()
    {
        var admin = await api.SignInAsync("admin");
        var product = await admin.AddProductAsync(stock: 5);

        await (await admin.PostOrderAsync((product.Id, 3), (product.Id, 3))).ReadProblemAsync(HttpStatusCode.Conflict);
        var order = await CreateOrderAsync(admin, (product.Id, 2), (product.Id, 3));

        Assert.Equal(5, Assert.Single(order.Items).Quantity);
        Assert.Equal(0, await admin.GetStockAsync(product.Id));
    }

    [Fact]
    public async Task Order_for_an_unknown_product_is_rejected()
    {
        var admin = await api.SignInAsync("admin");
        var product = await admin.AddProductAsync(stock: 5);

        await (await admin.PostOrderAsync((product.Id, 1), (int.MaxValue, 1))).ReadProblemAsync(HttpStatusCode.Conflict);

        Assert.Equal(5, await admin.GetStockAsync(product.Id));
    }

    [Theory]
    [InlineData("""{"customerName":"Test","lines":[]}""")]
    [InlineData("""{"customerName":"Test"}""")]
    [InlineData("""{"customerName":"Test","lines":null}""")]
    [InlineData("""{"customerName":"Test","lines":[null]}""")]
    [InlineData("""{"customerName":" ","lines":[{"productId":1,"quantity":1}]}""")]
    [InlineData("""{"customerName":"Test","lines":[{"productId":1,"quantity":0}]}""")]
    [InlineData("""{"customerName":"Test","lines":[{"productId":1,"quantity":-5}]}""")]
    [InlineData("""{"customerName":"Test","lines":[{"productId":1,"quantity":10001}]}""")]
    [InlineData("""{"customerName":"Test","lines":[{"quantity":1}]}""")]
    [InlineData("""{"customerName":"Test","lines":[{"productId":1,"quantity":99999999999}]}""")]
    [InlineData("""{"customerName":""")]
    public async Task Invalid_orders_are_rejected(string json)
    {
        var staff = await api.SignInAsync("staff");

        var response = await staff.Http.PostAsync("/api/orders", new StringContent(json, null, "application/json"));

        Assert.NotEmpty((await response.ReadProblemAsync(HttpStatusCode.BadRequest)).Errors);
    }

    [Fact]
    public async Task Order_with_more_than_50_lines_is_rejected()
    {
        var staff = await api.SignInAsync("staff");

        var response = await staff.PostOrderAsync([.. Enumerable.Range(1, 51).Select(id => (id, 1))]);

        await response.ReadProblemAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Cancelling_returns_stock_once()
    {
        var admin = await api.SignInAsync("admin");
        var staff = await api.SignInAsync("staff");
        var first = await admin.AddProductAsync(stock: 10);
        var second = await admin.AddProductAsync(stock: 10);
        var order = await CreateOrderAsync(staff, (first.Id, 4), (second.Id, 1));

        var cancelled = await (await admin.PostAsync($"/api/orders/{order.Id}/cancel")).ReadAsync<OrderResponse>();
        await (await admin.PostAsync($"/api/orders/{order.Id}/cancel")).ReadProblemAsync(HttpStatusCode.Conflict);

        Assert.Equal((OrderStatus.Cancelled, "Test staff", "Test admin"),
            (cancelled.Status, cancelled.CreatedBy, cancelled.CancelledBy));
        Assert.NotNull(cancelled.CancelledAt);
        Assert.Equal(10, await admin.GetStockAsync(first.Id));
        Assert.Equal(10, await admin.GetStockAsync(second.Id));
    }

    [Fact]
    public async Task Unknown_order_returns_404()
    {
        var staff = await api.SignInAsync("staff");

        await (await staff.GetAsync("/api/orders/999999")).ReadProblemAsync(HttpStatusCode.NotFound);
        await (await staff.PostAsync("/api/orders/999999/cancel")).ReadProblemAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task List_shows_newest_orders_first()
    {
        var admin = await api.SignInAsync("admin");
        var product = await admin.AddProductAsync(stock: 10, price: 2m);
        var older = await CreateOrderAsync(admin, (product.Id, 1));
        await Task.Delay(20, TestContext.Current.CancellationToken);
        var newer = await CreateOrderAsync(admin, (product.Id, 3));

        var page = await (await admin.GetAsync("/api/orders?pageSize=100")).ReadAsync<PagedResult<OrderListItem>>();

        var ids = page.Items.Select(o => o.Id).ToList();
        Assert.InRange(ids.IndexOf(newer.Id), 0, ids.IndexOf(older.Id) - 1);
        var item = page.Items.Single(o => o.Id == newer.Id);
        Assert.Equal((6m, 1, "Test admin", OrderStatus.Active), (item.TotalAmount, item.ItemCount, item.CreatedBy, item.Status));
    }

    [Fact]
    public async Task Simultaneous_orders_cannot_oversell()
    {
        var admin = await api.SignInAsync("admin");
        var product = await admin.AddProductAsync(stock: 10);

        var responses = await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => admin.PostOrderAsync((product.Id, 1))));

        Assert.Equal(10, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(30, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(0, await admin.GetStockAsync(product.Id));
    }

    [Fact]
    public async Task Simultaneous_orders_for_the_same_products_in_different_order_all_succeed()
    {
        var admin = await api.SignInAsync("admin");
        var first = await admin.AddProductAsync(stock: 40);
        var second = await admin.AddProductAsync(stock: 40);

        var responses = await Task.WhenAll(Enumerable.Range(0, 40).Select(i => i % 2 == 0
            ? admin.PostOrderAsync((first.Id, 1), (second.Id, 1))
            : admin.PostOrderAsync((second.Id, 1), (first.Id, 1))));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        Assert.Equal(0, await admin.GetStockAsync(first.Id));
        Assert.Equal(0, await admin.GetStockAsync(second.Id));
    }

    [Fact]
    public async Task Simultaneous_cancellations_return_stock_once()
    {
        var admin = await api.SignInAsync("admin");
        var product = await admin.AddProductAsync(stock: 10);
        var order = await CreateOrderAsync(admin, (product.Id, 4));

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(_ => admin.PostAsync($"/api/orders/{order.Id}/cancel")));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(19, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(10, await admin.GetStockAsync(product.Id));
    }

    private static async Task<OrderResponse> CreateOrderAsync(ApiClient client, params (int, int)[] lines) =>
        await (await client.PostOrderAsync(lines)).ReadAsync<OrderResponse>(HttpStatusCode.Created);

    private static async Task<OrderResponse> GetOrderAsync(ApiClient client, int id) =>
        await (await client.GetAsync($"/api/orders/{id}")).ReadAsync<OrderResponse>();
}
