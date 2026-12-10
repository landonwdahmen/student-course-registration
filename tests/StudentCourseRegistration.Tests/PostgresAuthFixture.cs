using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using StudentCourseRegistration.Web.Data;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Tests;

public sealed class PostgresAuthFixture : IAsyncLifetime
{
    private readonly WebApplicationFactory<Program> _factory = new();
    private readonly string _database = $"registration_test_{Guid.NewGuid():N}";
    private WebApplicationFactory<Program>? _testApp;
    private string? _maintenanceConnection;
    private bool _databaseCreated;

    public const string Student = "test-student";
    public const string Administrator = "test-administrator";
    public string StudentPassword { get; } = GeneratePassword();
    public string AdministratorPassword { get; } = GeneratePassword();

    public async Task InitializeAsync()
    {
        var localConnection = Environment.GetEnvironmentVariable("ConnectionStrings__Registration")
            ?? throw new InvalidOperationException("Run scripts/Set-LocalDatabase.ps1 before running the PostgreSQL integration tests.");
        var connection = new NpgsqlConnectionStringBuilder(localConnection);
        if (connection.Host != "127.0.0.1" || connection.Port != 5435 || connection.Database != "student_registration")
        {
            throw new InvalidOperationException("Run the integration tests against this repository's loopback PostgreSQL service.");
        }

        connection.Pooling = false;
        connection.Database = "postgres";
        _maintenanceConnection = connection.ConnectionString;
        await ExecuteMaintenanceAsync($"""CREATE DATABASE "{_database}" TEMPLATE template0""");
        _databaseCreated = true;

        connection.Database = _database;
        var testConnection = connection.ConnectionString;
        _testApp = _factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Registration"] = testConnection
            });
        }));

        await using var scope = _testApp.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await AddUserAsync(Student, StudentPassword, RoleNames.Student);
        await AddUserAsync(Administrator, AdministratorPassword, RoleNames.Administrator);

        async Task AddUserAsync(string username, string password, string role)
        {
            Assert.True((await roleManager.CreateAsync(new IdentityRole(role))).Succeeded, $"Create test role {role}.");
            var user = new ApplicationUser { UserName = username };
            Assert.True((await userManager.CreateAsync(user, password)).Succeeded, $"Create test user {username}.");
            Assert.True((await userManager.AddToRoleAsync(user, role)).Succeeded, $"Assign test role {role}.");
        }
    }

    public HttpClient CreateClient() => _testApp!.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false
    });

    public async Task DisposeAsync()
    {
        try
        {
            await _factory.DisposeAsync();
        }
        finally
        {
            if (_databaseCreated)
            {
                await ExecuteMaintenanceAsync($"DROP DATABASE \"{_database}\"");
            }
        }
    }

    private async Task ExecuteMaintenanceAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_maintenanceConnection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static string GeneratePassword() => "Aa1!" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
}
