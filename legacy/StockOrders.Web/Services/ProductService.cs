using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Data.SqlClient;
using System.Linq;
using StockOrders.Web.Data;
using StockOrders.Web.Models;
using StockOrders.Web.ViewModels;

namespace StockOrders.Web.Services
{
    public class ProductService
    {
        private const int LookupLimit = 10;

        private readonly StockOrdersContext _db;

        public ProductService(StockOrdersContext db)
        {
            _db = db;
        }

        public PagedList<ProductListItem> GetPage(string search, int page, int pageSize)
        {
            var query = Filter(search)
                .OrderBy(p => p.Name).ThenBy(p => p.Id)
                .Select(p => new ProductListItem
                {
                    Id = p.Id,
                    Sku = p.Sku,
                    Name = p.Name,
                    Category = p.Category,
                    UnitPrice = p.UnitPrice,
                    StockQuantity = p.StockQuantity
                });

            return PagedList<ProductListItem>.Create(query, page, pageSize);
        }

        public List<ProductListItem> Lookup(string search)
        {
            return GetPage(search, 1, LookupLimit).Items;
        }

        public ProductForm GetForm(int id)
        {
            return _db.Products
                .Where(p => p.Id == id)
                .Select(p => new ProductForm
                {
                    Id = p.Id,
                    Sku = p.Sku,
                    Name = p.Name,
                    Category = p.Category,
                    UnitPrice = p.UnitPrice,
                    StockQuantity = p.StockQuantity,
                    RowVersion = p.RowVersion
                })
                .SingleOrDefault();
        }

        public void Create(ProductForm form)
        {
            var now = DateTime.UtcNow;
            var product = new Product { CreatedAt = now };
            Apply(form, product, now);
            _db.Products.Add(product);
            Save();
        }

        /// <returns>False when the product does not exist.</returns>
        public bool Update(int id, ProductForm form)
        {
            var product = _db.Products.Find(id);
            if (product == null)
            {
                return false;
            }

            // Orders also change the row version, so a stale form cannot overwrite a newer stock level.
            _db.Entry(product).OriginalValues["RowVersion"] = form.RowVersion ?? new byte[8];
            Apply(form, product, DateTime.UtcNow);
            Save();
            return true;
        }

        private IQueryable<Product> Filter(string search)
        {
            IQueryable<Product> query = _db.Products.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(p => p.Name.Contains(term) || p.Sku.Contains(term));
            }

            return query;
        }

        private static void Apply(ProductForm form, Product product, DateTime now)
        {
            product.Sku = form.Sku.Trim();
            product.Name = form.Name.Trim();
            product.Category = form.Category.Trim();
            product.UnitPrice = form.UnitPrice.Value;
            product.StockQuantity = form.StockQuantity.Value;
            product.UpdatedAt = now;
        }

        private void Save()
        {
            try
            {
                _db.SaveChanges();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new BusinessRuleException("This product was changed by someone else. Reload the page and try again.");
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                throw new BusinessRuleException("Another product already uses this SKU.");
            }
        }

        private static bool IsUniqueViolation(DbUpdateException ex)
        {
            var sqlException = ex.GetBaseException() as SqlException;
            return sqlException != null && (sqlException.Number == 2601 || sqlException.Number == 2627);
        }
    }
}
