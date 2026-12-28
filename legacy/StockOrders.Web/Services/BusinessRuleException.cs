using System;

namespace StockOrders.Web.Services
{
    /// <summary>A rule violation whose message can be shown to the user.</summary>
    public class BusinessRuleException : Exception
    {
        public BusinessRuleException(string message)
            : base(message)
        {
        }
    }
}
