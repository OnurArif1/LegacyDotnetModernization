using System;
using System.Data.Entity;
using StockOrders.Web.Models;

namespace StockOrders.Web.Data
{
    public class StockOrdersContext : DbContext
    {
        public StockOrdersContext()
            : base("name=StockOrders")
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }

        protected override void OnModelCreating(DbModelBuilder modelBuilder)
        {
            modelBuilder.HasDefaultSchema("dbo");
            modelBuilder.Properties<DateTime>().Configure(p => p.HasColumnType("datetime2").HasPrecision(3));

            modelBuilder.Entity<Product>().Property(p => p.RowVersion).IsRowVersion();

            modelBuilder.Entity<Order>()
                .HasRequired(o => o.CreatedBy).WithMany()
                .HasForeignKey(o => o.CreatedByUserId).WillCascadeOnDelete(false);
            modelBuilder.Entity<Order>()
                .HasOptional(o => o.CancelledBy).WithMany()
                .HasForeignKey(o => o.CancelledByUserId);
        }
    }
}
