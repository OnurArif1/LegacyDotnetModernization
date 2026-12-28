using System.ComponentModel.DataAnnotations;
using StockOrders.Api.Data;

namespace StockOrders.Api.Contracts;

public record OrderListItem(
    int Id,
    string CustomerName,
    OrderStatus Status,
    decimal TotalAmount,
    DateTime CreatedAt,
    string CreatedBy,
    int ItemCount);

public record OrderResponse(
    int Id,
    string CustomerName,
    OrderStatus Status,
    decimal TotalAmount,
    DateTime CreatedAt,
    string CreatedBy,
    DateTime? CancelledAt,
    string? CancelledBy,
    List<OrderItemResponse> Items);

public record OrderItemResponse(int ProductId, string Sku, string ProductName, int Quantity, decimal UnitPrice);

public record CreateOrderRequest : IValidatableObject
{
    [Required, StringLength(150)]
    public string CustomerName { get; init; } = "";

    [Required]
    [MinLength(1, ErrorMessage = "Add at least one product to the order.")]
    [MaxLength(50, ErrorMessage = "An order can have at most 50 lines.")]
    public List<OrderLineRequest> Lines { get; init; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // JSON can contain null entries even though the element type is not nullable.
        if (Lines.Any(line => line is null))
        {
            yield return new ValidationResult("Order lines cannot be null.", [nameof(Lines)]);
        }
    }
}

public record OrderLineRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Select a product.")]
    public int ProductId { get; init; }

    [Range(1, 10_000, ErrorMessage = "Quantity must be between 1 and 10,000.")]
    public int Quantity { get; init; }
}
