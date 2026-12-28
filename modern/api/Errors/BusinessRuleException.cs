namespace StockOrders.Api.Errors;

/// <summary>A rule violation whose message can be shown to the user.</summary>
public class BusinessRuleException(string message) : Exception(message);
