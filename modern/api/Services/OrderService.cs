using Microsoft.EntityFrameworkCore;
using StockOrders.Api.Contracts;
using StockOrders.Api.Data;
using StockOrders.Api.Errors;

namespace StockOrders.Api.Services;

public class OrderService(StockOrdersContext db, TimeProvider clock)
{
    public Task<PagedResult<OrderListItem>> GetPageAsync(PageQuery query, CancellationToken cancellationToken) =>
        db.Orders
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Select(o => new OrderListItem(
                o.Id, o.CustomerName, o.Status, o.TotalAmount, o.CreatedAt, o.CreatedBy.DisplayName, o.Items.Count))
            .ToPagedResultAsync(query, cancellationToken);

    public Task<OrderResponse?> GetAsync(int id, CancellationToken cancellationToken) =>
        db.Orders
            .Where(o => o.Id == id)
            .Select(o => new OrderResponse(
                o.Id,
                o.CustomerName,
                o.Status,
                o.TotalAmount,
                o.CreatedAt,
                o.CreatedBy.DisplayName,
                o.CancelledAt,
                o.CancelledBy == null ? null : o.CancelledBy.DisplayName,
                o.Items
                    .OrderBy(i => i.Id)
                    .Select(i => new OrderItemResponse(i.ProductId, i.Product.Sku, i.Product.Name, i.Quantity, i.UnitPrice))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<int> CreateAsync(CreateOrderRequest request, int userId, CancellationToken cancellationToken)
    {
        // Stock rows are always locked in product id order to avoid deadlocks between orders.
        var lines = request.Lines
            .GroupBy(l => l.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(l => l.Quantity) })
            .OrderBy(l => l.ProductId)
            .ToList();

        var now = clock.GetUtcNow().UtcDateTime;
        var order = new Order
        {
            CustomerName = request.CustomerName.Trim(),
            Status = OrderStatus.Active,
            CreatedAt = now,
            CreatedByUserId = userId
        };

        // Leaving this method without a commit rolls back every stock change.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var line in lines)
        {
            // The stock check and the decrement are one UPDATE statement, so concurrent orders cannot oversell.
            var updated = await db.Products
                .Where(p => p.Id == line.ProductId && p.StockQuantity >= line.Quantity)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(p => p.StockQuantity, p => p.StockQuantity - line.Quantity)
                    .SetProperty(p => p.UpdatedAt, now), cancellationToken);

            var product = await db.Products
                .Where(p => p.Id == line.ProductId)
                .Select(p => new { p.Name, p.UnitPrice, p.StockQuantity })
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new BusinessRuleException("One of the products no longer exists.");

            if (updated == 0)
            {
                throw new BusinessRuleException(
                    $"Not enough stock for {product.Name}: {line.Quantity} requested, {product.StockQuantity} available.");
            }

            order.Items.Add(new OrderItem
            {
                ProductId = line.ProductId,
                Quantity = line.Quantity,
                UnitPrice = product.UnitPrice
            });
        }

        order.TotalAmount = order.Items.Sum(i => i.Quantity * i.UnitPrice);
        db.Orders.Add(order);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return order.Id;
    }

    /// <returns>False when the order does not exist.</returns>
    public async Task<bool> CancelAsync(int id, int userId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Only one request can move the order out of Active, so stock is returned exactly once.
        var updated = await db.Orders
            .Where(o => o.Id == id && o.Status == OrderStatus.Active)
            .ExecuteUpdateAsync(set => set
                .SetProperty(o => o.Status, OrderStatus.Cancelled)
                .SetProperty(o => o.CancelledAt, now)
                .SetProperty(o => o.CancelledByUserId, userId), cancellationToken);
        if (updated == 0)
        {
            return await db.Orders.AnyAsync(o => o.Id == id, cancellationToken)
                ? throw new BusinessRuleException("This order is already cancelled.")
                : false;
        }

        var items = await db.OrderItems
            .Where(i => i.OrderId == id)
            .OrderBy(i => i.ProductId)
            .Select(i => new { i.ProductId, i.Quantity })
            .ToListAsync(cancellationToken);
        foreach (var item in items)
        {
            await db.Products
                .Where(p => p.Id == item.ProductId)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(p => p.StockQuantity, p => p.StockQuantity + item.Quantity)
                    .SetProperty(p => p.UpdatedAt, now), cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
