using System;
using System.Linq;
using System.Web;
using System.Web.Helpers;
using System.Web.Mvc;
using System.Web.Security;
using StockOrders.Web.Data;
using StockOrders.Web.ViewModels;

namespace StockOrders.Web.Controllers
{
    public class AccountController : Controller
    {
        private readonly StockOrdersContext _db = new StockOrdersContext();

        [AllowAnonymous]
        public ActionResult Login(string returnUrl)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View(new LoginForm());
        }

        [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
        public ActionResult Login(LoginForm form, string returnUrl)
        {
            ViewBag.ReturnUrl = returnUrl;
            if (!ModelState.IsValid)
            {
                return View(form);
            }

            var user = _db.Users.AsNoTracking().SingleOrDefault(u => u.UserName == form.UserName);
            if (user == null || !Crypto.VerifyHashedPassword(user.PasswordHash, form.Password))
            {
                ModelState.AddModelError("", "The user name or password is incorrect.");
                return View(form);
            }

            var data = new AuthTicketData { UserId = user.Id, Role = user.Role, DisplayName = user.DisplayName };
            var now = DateTime.Now;
            var ticket = new FormsAuthenticationTicket(
                2, user.UserName, now, now.Add(FormsAuthentication.Timeout), false, data.ToString());
            Response.Cookies.Add(new HttpCookie(FormsAuthentication.FormsCookieName, FormsAuthentication.Encrypt(ticket))
            {
                HttpOnly = true,
                Secure = FormsAuthentication.RequireSSL,
                SameSite = SameSiteMode.Lax,
                Path = FormsAuthentication.FormsCookiePath
            });

            if (Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("Index", "Products");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Logout()
        {
            FormsAuthentication.SignOut();
            return RedirectToAction("Login");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _db.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
