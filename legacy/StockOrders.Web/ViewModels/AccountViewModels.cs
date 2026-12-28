using System.ComponentModel.DataAnnotations;

namespace StockOrders.Web.ViewModels
{
    public class LoginForm
    {
        [Required, StringLength(50)]
        [Display(Name = "User name")]
        public string UserName { get; set; }

        [Required, StringLength(128)]
        [DataType(DataType.Password)]
        public string Password { get; set; }
    }
}
