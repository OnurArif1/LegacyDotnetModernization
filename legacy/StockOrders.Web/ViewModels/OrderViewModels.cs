using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using StockOrders.Web.Models;

namespace StockOrders.Web.ViewModels
{
    public class OrderListItem
    {
        public int Id { get; set; }
        public string CustomerName { get; set; }
        public OrderStatus Status { get; set; }
        public decimal TotalAmount { get; set; }
        public DateTime CreatedAt { get; set; }
        public string CreatedBy { get; set; }
        public int ItemCount { get; set; }
    }

    public class OrderForm
    {
        public OrderForm()
        {
            Lines = new List<OrderLineForm>();
        }

        [Required, StringLength(150)]
        [Display(Name = "Customer name")]
        public string CustomerName { get; set; }

        public List<OrderLineForm> Lines { get; set; }
    }

    public class OrderLineForm
    {
        [Range(1, int.MaxValue, ErrorMessage = "Select a product.")]
        public int ProductId { get; set; }

        /// <summary>Only used to redisplay the form after a validation error.</summary>
        public string ProductName { get; set; }

        [Range(1, 10000, ErrorMessage = "Quantity must be between 1 and 10,000.")]
        public int Quantity { get; set; }
    }
}
