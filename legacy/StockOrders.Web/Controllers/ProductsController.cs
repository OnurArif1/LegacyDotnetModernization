using System.Linq;
using System.Web.Mvc;
using StockOrders.Web.Data;
using StockOrders.Web.Models;
using StockOrders.Web.Services;
using StockOrders.Web.ViewModels;

namespace StockOrders.Web.Controllers
{
    public class ProductsController : Controller
    {
        private const int PageSize = 20;

        private readonly StockOrdersContext _db = new StockOrdersContext();
        private readonly ProductService _products;

        public ProductsController()
        {
            _products = new ProductService(_db);
        }

        public ActionResult Index(string search, int page = 1)
        {
            ViewBag.Search = search;
            return View(_products.GetPage(search, page, PageSize));
        }

        /// <summary>Product search used by the order form.</summary>
        public ActionResult Lookup(string term)
        {
            var products = _products.Lookup(term)
                .Select(p => new { id = p.Id, sku = p.Sku, name = p.Name, price = p.UnitPrice, stock = p.StockQuantity });
            return Json(products, JsonRequestBehavior.AllowGet);
        }

        [RequireRole(UserRoles.Admin)]
        public ActionResult Create()
        {
            return View(new ProductForm());
        }

        [HttpPost, ValidateAntiForgeryToken, RequireRole(UserRoles.Admin)]
        public ActionResult Create(ProductForm form)
        {
            if (!ModelState.IsValid)
            {
                return View(form);
            }

            try
            {
                _products.Create(form);
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View(form);
            }

            TempData["Message"] = "Product added.";
            return RedirectToAction("Index");
        }

        [RequireRole(UserRoles.Admin)]
        public ActionResult Edit(int id)
        {
            var form = _products.GetForm(id);
            if (form == null)
            {
                return HttpNotFound();
            }

            return View(form);
        }

        [HttpPost, ValidateAntiForgeryToken, RequireRole(UserRoles.Admin)]
        public ActionResult Edit(int id, ProductForm form)
        {
            if (!ModelState.IsValid)
            {
                return View(form);
            }

            try
            {
                if (!_products.Update(id, form))
                {
                    return HttpNotFound();
                }
            }
            catch (BusinessRuleException ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View(form);
            }

            TempData["Message"] = "Product saved.";
            return RedirectToAction("Index");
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
