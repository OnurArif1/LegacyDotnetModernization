using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using StockOrders.Api.Data;
using StockOrders.Api.Tests;

[assembly: AssemblyFixture(typeof(ApiFixture))]

namespace StockOrders.Api.Tests;

/// <summary>
/// Runs the API against a temporary database on a real SQL Server, because the stock rules depend on its locking.
/// Uses STOCKORDERS_TEST_SQL when set, otherwise the local container described by .env.
/// </summary>
public class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Test-Password-1";

    private readonly string _serverConnection = GetServerConnection();
    private readonly string _databaseName = $"StockOrdersTest_{Guid.NewGuid():N}";

    private string DatabaseConnection =>
        new SqlConnectionStringBuilder(_serverConnection) { InitialCatalog = _databaseName }.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        await ExecuteAsync(_serverConnection, $"CREATE DATABASE [{_databaseName}]");
        await ExecuteAsync(_serverConnection, $"ALTER DATABASE [{_databaseName}] SET READ_COMMITTED_SNAPSHOT ON");

        var schema = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "01-schema.sql"));
        foreach (var batch in Regex.Split(schema, @"^GO\s*$", RegexOptions.Multiline).Where(b => !string.IsNullOrWhiteSpace(b)))
        {
            await ExecuteAsync(DatabaseConnection, batch);
        }

        await AddUserAsync("admin", UserRoles.Admin);
        await AddUserAsync("staff", UserRoles.Staff);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        SqlConnection.ClearAllPools();
        await ExecuteAsync(_serverConnection,
            $"ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_databaseName}]");
        GC.SuppressFinalize(this);
    }

    public ApiClient CreateApiClient() =>
        new(CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }));

    public async Task<ApiClient> SignInAsync(string userName)
    {
        var client = CreateApiClient();
        var response = await client.LoginAsync(userName, Password);
        response.EnsureSuccessStatusCode();
        return client;
    }

    public async Task AddUserAsync(string userName, string role, string? passwordHash = null)
    {
        var user = new User { UserName = userName, DisplayName = $"Test {userName}", PasswordHash = "", Role = role };
        user.PasswordHash = passwordHash ?? new PasswordHasher<User>().HashPassword(user, Password);
        await ExecuteAsync(DatabaseConnection,
            "INSERT dbo.Users (UserName, DisplayName, PasswordHash, Role) VALUES (@p0, @p1, @p2, @p3)",
            user.UserName, user.DisplayName, user.PasswordHash, user.Role);
    }

    public async Task<string> GetPasswordHashAsync(string userName)
    {
        await using var connection = new SqlConnection(DatabaseConnection);
        await connection.OpenAsync();
        await using var command = new SqlCommand("SELECT PasswordHash FROM dbo.Users WHERE UserName = @p0", connection);
        command.Parameters.AddWithValue("@p0", userName);
        return (string)(await command.ExecuteScalarAsync())!;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:StockOrders"] = DatabaseConnection }));

    private static async Task ExecuteAsync(string connectionString, string sql, params object[] parameters)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        for (var i = 0; i < parameters.Length; i++)
        {
            command.Parameters.AddWithValue($"@p{i}", parameters[i]);
        }

        await command.ExecuteNonQueryAsync();
    }

    private static string GetServerConnection()
    {
        if (Environment.GetEnvironmentVariable("STOCKORDERS_TEST_SQL") is { Length: > 0 } configured)
        {
            return configured;
        }

        const string key = "MSSQL_SA_PASSWORD=";
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var file = Path.Combine(directory.FullName, ".env");
            if (File.Exists(file) && File.ReadLines(file).FirstOrDefault(l => l.StartsWith(key, StringComparison.Ordinal)) is { } line)
            {
                return new SqlConnectionStringBuilder
                {
                    DataSource = "127.0.0.1,14333",
                    UserID = "sa",
                    Password = line[key.Length..].Trim(),
                    TrustServerCertificate = true
                }.ConnectionString;
            }
        }

        throw new InvalidOperationException("Run scripts/setup-database.ps1 or set STOCKORDERS_TEST_SQL.");
    }
}
