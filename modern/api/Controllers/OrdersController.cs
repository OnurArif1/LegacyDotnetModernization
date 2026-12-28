using Microsoft.AspNetCore.Mvc;
using StockOrders.Api.Auth;
using StockOrders.Api.Contracts;
using StockOrders.Api.Services;

namespace StockOrders.Api.Controllers;

[ApiController]
[Route("api/orders")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public class OrdersController(OrderService orders) : ControllerBase
{
    /// <summary>Lists orders, newest first.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<OrderListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<OrderListItem>> GetPage([FromQuery] PageQuery query, CancellationToken cancellationToken) =>
        orders.GetPageAsync(query, cancellationToken);

    [HttpGet("{id:int}")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderResponse>> Get(int id, CancellationToken cancellationToken) =>
        await orders.GetAsync(id, cancellationToken) is { } order ? order : NotFound();

    /// <summary>Creates an order and takes its items out of stock. Fails as a whole if any item is short.</summary>
    [HttpPost]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderResponse>> Create(CreateOrderRequest request, CancellationToken cancellationToken)
    {
        var id = await orders.CreateAsync(request, User.GetUserId(), cancellationToken);
        return CreatedAtAction(nameof(Get), new { id }, await orders.GetAsync(id, cancellationToken));
    }

    /// <summary>Cancels an active order and returns its items to stock.</summary>
    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderResponse>> Cancel(int id, CancellationToken cancellationToken) =>
        await orders.CancelAsync(id, User.GetUserId(), cancellationToken)
            ? (await orders.GetAsync(id, cancellationToken))!
            : NotFound();
}
