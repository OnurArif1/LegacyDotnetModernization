using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace StockOrders.Api.Errors;

/// <summary>Turns rule violations into 409 responses. Other exceptions become a generic 500 response.</summary>
public class BusinessRuleExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not BusinessRuleException)
        {
            return false;
        }

        context.Response.StatusCode = StatusCodes.Status409Conflict;
        await problemDetails.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "The request conflicts with a business rule",
                Detail = exception.Message
            }
        });
        return true;
    }
}
