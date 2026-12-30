using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Template.Api.Models;
using Template.Model.Accounts;
using Template.Services.Email;
using Template.Services.Interfaces;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Template.Api.Tests;

internal sealed class CapturedEmailService : IEmailService
{
    public List<(string Recipient, string Subject, string Body)> Messages { get; } = [];
    public bool FailDelivery { get; set; }
    public Task SendAsync(string recipient, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        if (FailDelivery)
            throw new IOException("Simulated transport failure.");
        Messages.Add((recipient, subject, htmlBody));
        return Task.CompletedTask;
    }
}

internal sealed class TestApplication : IAsyncDisposable
{
    public const string AdminEmail = "admin@example.test";
    public const string AdminPassword = "Integration-Admin-Password123!";
    public const string UserPassword = "Integration-User-Password123!";
    private readonly string _databaseName = $"template_test_{Guid.NewGuid():N}";
    private readonly string _keysPath = Path.Combine(Path.GetTempPath(), "template-keys-" + Guid.NewGuid().ToString("N"));
    private readonly Dictionary<string, string?> _previous = [];
    private NpgsqlConnection? _server;
    private WebApplicationFactory<Program>? _factory;
    public CapturedEmailService Email { get; } = new();
    public HttpClient Client { get; private set; } = null!;
    public IServiceProvider Services => _factory!.Services;

    public static async Task<TestApplication> StartAsync()
    {
        var app = new TestApplication();
        try { await app.InitializeAsync(); return app; }
        catch { await app.DisposeAsync(); throw; }
    }

    private async Task InitializeAsync()
    {
        var connection = Environment.GetEnvironmentVariable("TEST_POSTGRES_CONNECTION")
            ?? throw new InvalidOperationException("Use python3 scripts/test.py or set TEST_POSTGRES_CONNECTION.");
        _server = new NpgsqlConnection(connection);
        await _server.OpenAsync();
        await using (var command = new NpgsqlCommand($"CREATE DATABASE {_databaseName}", _server))
            await command.ExecuteNonQueryAsync();
        var settings = new Dictionary<string, string>
        {
            ["ConnectionStrings__DefaultConnection"] = new NpgsqlConnectionStringBuilder(connection) { Database = _databaseName }.ToString(),
            ["Jwt__Key"] = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48)),
            ["Database__ApplyMigrations"] = "true",
            ["Seed__Enabled"] = "true",
            ["Seed__AdminEmail"] = AdminEmail,
            ["Seed__AdminPassword"] = AdminPassword,
            ["Hangfire__Enabled"] = "false",
            ["HttpsRedirection__Enabled"] = "false",
            ["PasswordRecovery__Enabled"] = "true",
            ["PasswordRecovery__ProcessQueue"] = "false",
            ["PasswordRecovery__ResetUrl"] = "https://frontend.example.test/reset-password",
            ["DataProtection__KeysPath"] = _keysPath
        };
        foreach (var (key, value) in settings)
        {
            _previous[key] = Environment.GetEnvironmentVariable(key);
            Environment.SetEnvironmentVariable(key, value);
        }
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton<IEmailService>(Email))));
        Client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    public async Task<LoginResponse> LoginAsync(string email = AdminEmail, string password = AdminPassword)
    {
        Client.DefaultRequestHeaders.Authorization = null;
        var response = await Client.PostAsJsonAsync("/api/users/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        UseToken(login.Token);
        return login;
    }

    public void UseToken(string token) => Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    public async Task<UserViewModel> CreateUserAsync(string email = "user@example.test")
    {
        var result = await Client.PostAsJsonAsync("/api/users", new { email, password = UserPassword, name = "Nombre", lastName = "Apellido" });
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        return (await result.Content.ReadFromJsonAsync<UserViewModel>())!;
    }

    public async Task DispatchAsync()
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PasswordResetDispatcher>().DispatchOneAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();
        foreach (var (key, value) in _previous)
            Environment.SetEnvironmentVariable(key, value);
        if (_server is not null)
        {
            NpgsqlConnection.ClearAllPools();
            if (_server.State == System.Data.ConnectionState.Open)
            {
                await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS {_databaseName} WITH (FORCE)", _server);
                await drop.ExecuteNonQueryAsync();
            }
            await _server.DisposeAsync();
        }
        if (Directory.Exists(_keysPath))
            Directory.Delete(_keysPath, recursive: true);
    }
}
