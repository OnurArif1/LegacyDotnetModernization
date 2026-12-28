using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace StockOrders.Api.Data;

/// <summary>Maps the existing schema, which is owned by the scripts in /database.</summary>
public class StockOrdersContext(DbContextOptions<StockOrdersContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        configuration.Properties<DateTime>().HaveColumnType("datetime2(3)").HaveConversion<UtcConverter>();
        configuration.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().Property(p => p.RowVersion).IsRowVersion();
        modelBuilder.Entity<Order>().HasOne(o => o.CreatedBy).WithMany().HasForeignKey(o => o.CreatedByUserId);
        modelBuilder.Entity<Order>().HasOne(o => o.CancelledBy).WithMany().HasForeignKey(o => o.CancelledByUserId);
    }

    /// <summary>Marks stored values as UTC so that JSON dates end in "Z".</summary>
    private class UtcConverter() : ValueConverter<DateTime, DateTime>(
        value => value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
