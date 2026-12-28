using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using StockOrders.Api.Auth;
using StockOrders.Api.Contracts;

namespace StockOrders.Api.Tests;

/// <summary>A browser-like client: keeps cookies and sends the CSRF token.</summary>
public class ApiClient(HttpClient http)
{
    public HttpClient Http => http;

    public async Task RefreshCsrfTokenAsync()
    {
        var response = await http.GetFromJsonAsync<CsrfTokenResponse>("/api/auth/csrf");
        http.DefaultRequestHeaders.Remove(CsrfMiddleware.HeaderName);
        http.DefaultRequestHeaders.Add(CsrfMiddleware.HeaderName, response!.Token);
    }

    public async Task<HttpResponseMessage> LoginAsync(string userName, string password)
    {
        await RefreshCsrfTokenAsync();
        var response = await http.PostAsJsonAsync("/api/auth/login", new { userName, password });
        await RefreshCsrfTokenAsync();
        return response;
    }

    public Task<HttpResponseMessage> GetAsync(string url) => http.GetAsync(url);

    public Task<HttpResponseMessage> PostAsync(string url, object? body = null) => http.PostAsJsonAsync(url, body);

    public Task<HttpResponseMessage> PutAsync(string url, object body) => http.PutAsJsonAsync(url, body);

    public async Task<ProductResponse> AddProductAsync(int stock, decimal price = 10m, string name = "Test product")
    {
        var response = await PostAsync("/api/products", new
        {
            sku = $"T-{Guid.NewGuid():N}"[..20],
            name,
            category = "Test",
            unitPrice = price,
            stockQuantity = stock
        });
        return await response.ReadAsync<ProductResponse>(HttpStatusCode.Created);
    }

    public async Task<ProductResponse> GetProductAsync(int id) =>
        await (await GetAsync($"/api/products/{id}")).ReadAsync<ProductResponse>();

    public async Task<int> GetStockAsync(int productId) => (await GetProductAsync(productId)).StockQuantity;

    public Task<HttpResponseMessage> PostOrderAsync(params (int ProductId, int Quantity)[] lines) =>
        PostAsync("/api/orders", new
        {
            customerName = "Test customer",
            lines = lines.Select(l => new { productId = l.ProductId, quantity = l.Quantity })
        });
}

public static class ResponseExtensions
{
    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.True(expected == response.StatusCode,
            $"Expected {expected}, got {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    /// <summary>Every error must have the same shape: RFC 9457 problem details with a matching status.</summary>
    public static async Task<ValidationProblemDetails> ReadProblemAsync(this HttpResponseMessage response, HttpStatusCode expected)
    {
        var problem = await response.ReadAsync<ValidationProblemDetails>(expected);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal((int)expected, problem.Status);
        Assert.False(string.IsNullOrEmpty(problem.Title));
        return problem;
    }
}
