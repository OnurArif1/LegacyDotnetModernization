using System;
using System.Data.Entity;
using System.Security.Principal;
using System.Web;
using System.Web.Mvc;
using System.Web.Optimization;
using System.Web.Routing;
using System.Web.Security;
using StockOrders.Web.Data;

namespace StockOrders.Web
{
    public class MvcApplication : HttpApplication
    {
        protected void Application_Start()
        {
            // The schema is owned by the scripts in /database.
            Database.SetInitializer<StockOrdersContext>(null);

            FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            BundleConfig.RegisterBundles(BundleTable.Bundles);
        }

        protected void Application_PostAuthenticateRequest(object sender, EventArgs e)
        {
            var identity = Context.User?.Identity as FormsIdentity;
            if (identity == null)
            {
                return;
            }

            var user = AuthTicketData.Parse(identity.Ticket.UserData);
            Context.User = new GenericPrincipal(identity, new[] { user.Role });
            Context.Items[AuthTicketData.ContextKey] = user;
        }
    }
}
