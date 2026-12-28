using System.ComponentModel.DataAnnotations;

namespace StockOrders.Api.Contracts;

public record LoginRequest
{
    [Required, StringLength(50)]
    public string UserName { get; init; } = "";

    [Required, StringLength(128)]
    public string Password { get; init; } = "";
}

public record UserResponse(string UserName, string DisplayName, string Role);

public record CsrfTokenResponse(string Token);
