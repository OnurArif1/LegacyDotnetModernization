using Microsoft.AspNetCore.Antiforgery;

namespace StockOrders.Api.Auth;

/// <summary>
/// Requires an antiforgery token on every request that can change data. Clients get the token from
/// GET /api/auth/csrf and must ask for a new one after signing in or out.
/// </summary>
public class CsrfMiddleware(RequestDelegate next, IAntiforgery antiforgery)
{
    public const string HeaderName = "X-CSRF-TOKEN";

    public async Task InvokeAsync(HttpContext context)
    {
        // IsRequestValidAsync always accepts GET, HEAD, OPTIONS and TRACE.
        if (!await antiforgery.IsRequestValidAsync(context))
        {
            await Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid CSRF token",
                detail: $"Send a current token from /api/auth/csrf in the {HeaderName} header.").ExecuteAsync(context);
            return;
        }

        await next(context);
    }
}
