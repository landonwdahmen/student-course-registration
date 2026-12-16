using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using StudentCourseRegistration.Web.Data;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Tests;

[CollectionDefinition(Name)]
public class PostgresCollection : ICollectionFixture<PostgresAuthFixture>
{
    public const string Name = "PostgreSQL integration";
}

/// <summary>Runs the real application and migrations in a temporary database with generated test credentials.</summary>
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
    private readonly Dictionary<string, string?> _demoPasswords = new[] { "student1", "student2", "student3", "student4", "admin" }
        .ToDictionary(name => $"DemoPasswords:{name}", _ => (string?)GeneratePassword());

    public async Task InitializeAsync()
    {
        var localConnection = Environment.GetEnvironmentVariable("ConnectionStrings__Registration")
            ?? throw new InvalidOperationException("Run scripts/Set-LocalDatabase.ps1 before running the PostgreSQL integration tests.");
        var connection = new NpgsqlConnectionStringBuilder(localConnection);
        if (connection.Host != "127.0.0.1" || connection.Port != 5435 || connection.Database != "student_registration")
        {
            throw new InvalidOperationException("Run the integration tests against this repository's loopback PostgreSQL service.");
        }

        // Disable pooling so closed test sessions cannot keep the disposable database open during cleanup.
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
        }).ConfigureServices(services => services.AddSingleton<TimeProvider, CatalogClock>()));

        await using var scope = CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.GetService<IMigrator>().MigrateAsync("20261210161803_InitialIdentity");

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await AddUserAsync(Student, StudentPassword, RoleNames.Student);
        await AddUserAsync(Administrator, AdministratorPassword, RoleNames.Administrator);
        var beforeUpgrade = await db.Users.AsNoTracking().OrderBy(u => u.Id)
            .Select(u => new { u.Id, u.PasswordHash }).ToListAsync();
        await db.Database.MigrateAsync();
        var afterUpgrade = await db.Users.AsNoTracking().OrderBy(u => u.Id)
            .Select(u => new { u.Id, u.PasswordHash }).ToListAsync();
        Assert.True(beforeUpgrade.SequenceEqual(afterUpgrade), "Migration must preserve the existing Identity rows.");
        await SeedDemoAsync();

        async Task AddUserAsync(string username, string password, string role)
        {
            Assert.True((await roleManager.CreateAsync(new IdentityRole(role))).Succeeded, $"Create test role {role}.");
            var user = new ApplicationUser { UserName = username };
            Assert.True((await userManager.CreateAsync(user, password)).Succeeded, $"Create test user {username}.");
            Assert.True((await userManager.AddToRoleAsync(user, role)).Succeeded, $"Assign test role {role}.");
        }
    }

    public AsyncServiceScope CreateScope() => _testApp!.Services.CreateAsyncScope();

    public async Task SeedDemoAsync()
    {
        await using var scope = CreateScope();
        await DemoAccountSeeder.SeedAsync(scope.ServiceProvider,
            new ConfigurationBuilder().AddInMemoryCollection(_demoPasswords).Build());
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

    private sealed class CatalogClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    }
}
