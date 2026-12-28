using System.Web.Mvc;

namespace StockOrders.Web
{
    /// <summary>
    /// Shows a 403 page to signed-in users without the role. The built-in attribute returns 401,
    /// which forms authentication turns into a redirect to the login page.
    /// </summary>
    public class RequireRoleAttribute : AuthorizeAttribute
    {
        public RequireRoleAttribute(string role)
        {
            Roles = role;
        }

        protected override void HandleUnauthorizedRequest(AuthorizationContext filterContext)
        {
            if (!filterContext.HttpContext.User.Identity.IsAuthenticated)
            {
                base.HandleUnauthorizedRequest(filterContext);
                return;
            }

            filterContext.HttpContext.Response.StatusCode = 403;
            filterContext.HttpContext.Response.TrySkipIisCustomErrors = true;
            filterContext.Result = new ViewResult { ViewName = "Forbidden" };
        }
    }
}
