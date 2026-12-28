using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockOrders.Api.Contracts;
using StockOrders.Api.Data;
using StockOrders.Api.Errors;

namespace StockOrders.Api.Services;

public class ProductService(StockOrdersContext db, TimeProvider clock)
{
    public Task<PagedResult<ProductListItem>> GetPageAsync(ProductQuery query, CancellationToken cancellationToken)
    {
        IQueryable<Product> products = db.Products;
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            products = products.Where(p => p.Name.Contains(term) || p.Sku.Contains(term));
        }

        return products
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Select(p => new ProductListItem(p.Id, p.Sku, p.Name, p.Category, p.UnitPrice, p.StockQuantity))
            .ToPagedResultAsync(query, cancellationToken);
    }

    public Task<ProductResponse?> GetAsync(int id, CancellationToken cancellationToken) =>
        db.Products
            .Where(p => p.Id == id)
            .Select(p => new ProductResponse(p.Id, p.Sku, p.Name, p.Category, p.UnitPrice, p.StockQuantity, p.RowVersion))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<ProductResponse> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var product = new Product { Sku = "", Name = "", Category = "", CreatedAt = now };
        Apply(request, product, now);
        db.Products.Add(product);
        await SaveAsync(cancellationToken);
        return ToResponse(product);
    }

    /// <returns>Null when the product does not exist.</returns>
    public async Task<ProductResponse?> UpdateAsync(int id, UpdateProductRequest request, CancellationToken cancellationToken)
    {
        var product = await db.Products.FindAsync([id], cancellationToken);
        if (product is null)
        {
            return null;
        }

        // Orders also change the row version, so a stale form cannot overwrite a newer stock level.
        db.Entry(product).Property(p => p.RowVersion).OriginalValue = request.RowVersion!;
        Apply(request, product, clock.GetUtcNow().UtcDateTime);
        await SaveAsync(cancellationToken);
        return ToResponse(product);
    }

    private static void Apply(CreateProductRequest request, Product product, DateTime now)
    {
        product.Sku = request.Sku.Trim();
        product.Name = request.Name.Trim();
        product.Category = request.Category.Trim();
        product.UnitPrice = request.UnitPrice!.Value;
        product.StockQuantity = request.StockQuantity!.Value;
        product.UpdatedAt = now;
    }

    private static ProductResponse ToResponse(Product p) =>
        new(p.Id, p.Sku, p.Name, p.Category, p.UnitPrice, p.StockQuantity, p.RowVersion);

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessRuleException("This product was changed by someone else. Reload it and try again.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new BusinessRuleException("Another product already uses this SKU.");
        }
    }
}
