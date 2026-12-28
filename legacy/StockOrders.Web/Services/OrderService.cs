using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.Linq;
using StockOrders.Web.Data;
using StockOrders.Web.Models;
using StockOrders.Web.ViewModels;

namespace StockOrders.Web.Services
{
    public class OrderService
    {
        private const int MaxLines = 50;

        private readonly StockOrdersContext _db;

        public OrderService(StockOrdersContext db)
        {
            _db = db;
        }

        public PagedList<OrderListItem> GetPage(int page, int pageSize)
        {
            var query = _db.Orders.AsNoTracking()
                .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id);

            // The second sort keeps the order of the page after the join with users.
            return PagedList<OrderListItem>.Create(
                query,
                orders => orders
                    .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
                    .Select(o => new OrderListItem
                    {
                        Id = o.Id,
                        CustomerName = o.CustomerName,
                        Status = o.Status,
                        TotalAmount = o.TotalAmount,
                        CreatedAt = o.CreatedAt,
                        CreatedBy = o.CreatedBy.DisplayName,
                        ItemCount = o.Items.Count()
                    }),
                page,
                pageSize);
        }

        public Order GetDetails(int id)
        {
            return _db.Orders.AsNoTracking()
                .Include(o => o.CreatedBy)
                .Include(o => o.CancelledBy)
                .Include(o => o.Items.Select(i => i.Product))
                .SingleOrDefault(o => o.Id == id);
        }

        public int Create(string customerName, IEnumerable<OrderLineForm> lines, int userId)
        {
            // Stock rows are always locked in product id order to avoid deadlocks between orders.
            var quantities = lines
                .GroupBy(l => l.ProductId)
                .Select(g => new { ProductId = g.Key, Quantity = g.Sum(l => l.Quantity) })
                .OrderBy(l => l.ProductId)
                .ToList();
            if (quantities.Count == 0)
            {
                throw new BusinessRuleException("Add at least one product to the order.");
            }

            if (quantities.Count > MaxLines)
            {
                throw new BusinessRuleException("An order can have at most 50 products.");
            }

            var now = DateTime.UtcNow;
            using (var transaction = _db.Database.BeginTransaction(IsolationLevel.ReadCommitted))
            {
                var order = new Order
                {
                    CustomerName = customerName.Trim(),
                    Status = OrderStatus.Active,
                    CreatedAt = now,
                    CreatedByUserId = userId
                };

                foreach (var line in quantities)
                {
                    // The stock check and the decrement are one statement, so concurrent orders cannot oversell.
                    var updated = _db.Database.ExecuteSqlCommand(
                        "UPDATE dbo.Products SET StockQuantity = StockQuantity - @p0, UpdatedAt = @p1 WHERE Id = @p2 AND StockQuantity >= @p0",
                        line.Quantity, now, line.ProductId);

                    var product = _db.Products.AsNoTracking()
                        .Where(p => p.Id == line.ProductId)
                        .Select(p => new { p.Name, p.UnitPrice, p.StockQuantity })
                        .SingleOrDefault();
                    if (product == null)
                    {
                        throw new BusinessRuleException("One of the products no longer exists.");
                    }

                    if (updated == 0)
                    {
                        throw new BusinessRuleException(string.Format(
                            "Not enough stock for {0}: {1} requested, {2} available.",
                            product.Name, line.Quantity, product.StockQuantity));
                    }

                    order.Items.Add(new OrderItem
                    {
                        ProductId = line.ProductId,
                        Quantity = line.Quantity,
                        UnitPrice = product.UnitPrice
                    });
                }

                order.TotalAmount = order.Items.Sum(i => i.Quantity * i.UnitPrice);
                _db.Orders.Add(order);
                _db.SaveChanges();
                transaction.Commit();
                return order.Id;
            }
        }

        public void Cancel(int id, int userId)
        {
            var now = DateTime.UtcNow;
            using (var transaction = _db.Database.BeginTransaction(IsolationLevel.ReadCommitted))
            {
                // Only one request can move the order out of Active, so stock is returned exactly once.
                var updated = _db.Database.ExecuteSqlCommand(
                    "UPDATE dbo.Orders SET Status = @p0, CancelledAt = @p1, CancelledByUserId = @p2 WHERE Id = @p3 AND Status = @p4",
                    (int)OrderStatus.Cancelled, now, userId, id, (int)OrderStatus.Active);
                if (updated == 0)
                {
                    throw new BusinessRuleException("This order is already cancelled.");
                }

                var items = _db.OrderItems.AsNoTracking()
                    .Where(i => i.OrderId == id)
                    .OrderBy(i => i.ProductId)
                    .Select(i => new { i.ProductId, i.Quantity })
                    .ToList();
                foreach (var item in items)
                {
                    _db.Database.ExecuteSqlCommand(
                        "UPDATE dbo.Products SET StockQuantity = StockQuantity + @p0, UpdatedAt = @p1 WHERE Id = @p2",
                        item.Quantity, now, item.ProductId);
                }

                transaction.Commit();
            }
        }
    }
}
