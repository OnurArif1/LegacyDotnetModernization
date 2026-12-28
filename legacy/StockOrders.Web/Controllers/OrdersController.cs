using System.Web.Mvc;
using StockOrders.Web.Data;
using StockOrders.Web.Services;
using StockOrders.Web.ViewModels;

namespace StockOrders.Web.Controllers
{
    public class OrdersController : Controller
    {
        private const int PageSize = 20;

        private readonly StockOrdersContext _db = new StockOrdersContext();
        private readonly OrderService _orders;

        public OrdersController()
        {
            _orders = new OrderService(_db);
        }

        public ActionResult Index(int page = 1)
        {
            return View(_orders.GetPage(page, PageSize));
        }

        public ActionResult Details(int id)
        {
            var order = _orders.GetDetails(id);
            if (order == null)
            {
                return HttpNotFound();
            }

            return View(order);
        }

        public ActionResult Create()
        {
            return View(new OrderForm());
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Create(OrderForm form)
        {
            if (!ModelState.IsValid)
            {
                return View(form);
            }

            int orderId;
            try
            {
                orderId = _orders.Create(form.CustomerName, form.Lines, AuthTicketData.Current.UserId);
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View(form);
            }

            TempData["Message"] = "Order created.";
            return RedirectToAction("Details", new { id = orderId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Cancel(int id)
        {
            if (_db.Orders.Find(id) == null)
            {
                return HttpNotFound();
            }

            try
            {
                _orders.Cancel(id, AuthTicketData.Current.UserId);
                TempData["Message"] = "Order cancelled and stock returned.";
            }
            catch (BusinessRuleException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction("Details", new { id });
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
