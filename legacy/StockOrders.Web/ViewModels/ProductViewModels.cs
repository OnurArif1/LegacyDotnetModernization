using System.ComponentModel.DataAnnotations;

namespace StockOrders.Web.ViewModels
{
    public class ProductListItem
    {
        public int Id { get; set; }
        public string Sku { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public decimal UnitPrice { get; set; }
        public int StockQuantity { get; set; }
    }

    public class ProductForm
    {
        public int Id { get; set; }

        [Required, StringLength(30)]
        [Display(Name = "SKU")]
        public string Sku { get; set; }

        [Required, StringLength(150)]
        public string Name { get; set; }

        [Required, StringLength(50)]
        public string Category { get; set; }

        [Required, Range(typeof(decimal), "0", "999999.99")]
        [RegularExpression(@"^\d+(\.\d{1,2})?$", ErrorMessage = "Use at most two decimal places.")]
        [Display(Name = "Unit price")]
        public decimal? UnitPrice { get; set; }

        [Required, Range(0, 1000000)]
        [Display(Name = "Stock quantity")]
        public int? StockQuantity { get; set; }

        public byte[] RowVersion { get; set; }
    }
}
