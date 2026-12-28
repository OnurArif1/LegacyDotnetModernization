using System.ComponentModel.DataAnnotations;

namespace StockOrders.Api.Contracts;

public record ProductResponse(
    int Id, string Sku, string Name, string Category, decimal UnitPrice, int StockQuantity, byte[] RowVersion);

public record ProductListItem(
    int Id, string Sku, string Name, string Category, decimal UnitPrice, int StockQuantity);

public record CreateProductRequest
{
    [Required, StringLength(30)]
    public string Sku { get; init; } = "";

    [Required, StringLength(150)]
    public string Name { get; init; } = "";

    [Required, StringLength(50)]
    public string Category { get; init; } = "";

    [Required, Price]
    public decimal? UnitPrice { get; init; }

    [Required, Range(0, 1_000_000)]
    public int? StockQuantity { get; init; }
}

public record UpdateProductRequest : CreateProductRequest
{
    /// <summary>The value received with the product. The update is refused if the product changed since then.</summary>
    [Required]
    public byte[]? RowVersion { get; init; }
}

/// <summary>Checks the decimal itself, because the built-in range check parses its limits with the server's locale.</summary>
public class PriceAttribute() : ValidationAttribute("The {0} field must be between 0 and 999999.99 with at most two decimal places.")
{
    public override bool IsValid(object? value) =>
        value is not decimal price || (price is >= 0 and <= 999_999.99m && decimal.Round(price, 2) == price);
}
