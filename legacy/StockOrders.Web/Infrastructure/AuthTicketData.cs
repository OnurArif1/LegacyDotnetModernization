using System;
using System.Globalization;
using System.Web;

namespace StockOrders.Web
{
    /// <summary>User details stored in the encrypted forms authentication ticket.</summary>
    public class AuthTicketData
    {
        public const string ContextKey = "StockOrders.User";

        public int UserId { get; set; }
        public string Role { get; set; }
        public string DisplayName { get; set; }

        public static AuthTicketData Current
        {
            get { return (AuthTicketData)HttpContext.Current.Items[ContextKey]; }
        }

        public override string ToString()
        {
            return string.Join("|", UserId.ToString(CultureInfo.InvariantCulture), Role, DisplayName);
        }

        public static AuthTicketData Parse(string value)
        {
            var parts = value.Split(new[] { '|' }, 3);
            if (parts.Length != 3)
            {
                throw new FormatException("Unexpected authentication ticket data.");
            }

            return new AuthTicketData
            {
                UserId = int.Parse(parts[0], CultureInfo.InvariantCulture),
                Role = parts[1],
                DisplayName = parts[2]
            };
        }
    }
}
