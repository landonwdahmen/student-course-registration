using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Web.Data;

/// <summary>Creates or verifies fictional users and role memberships before seeding their academic records.</summary>
internal static class DemoAccountSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration)
    {
        var accounts = new[]
        {
            (UserName: "student1", Role: RoleNames.Student),
            (UserName: "student2", Role: RoleNames.Student),
            (UserName: "student3", Role: RoleNames.Student),
            (UserName: "student4", Role: RoleNames.Student),
            (UserName: "admin", Role: RoleNames.Administrator)
        };

        var passwords = accounts.ToDictionary(
            account => account.UserName,
            account => configuration[$"DemoPasswords:{account.UserName}"]);
        if (passwords.Values.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException("Configure all demo passwords with scripts/Initialize-DemoAccounts.ps1.");
        }

        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var db = services.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // Serialize this development command so concurrent reruns can safely see the first run's inserts.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(281469193)");
        var studentUserIds = new Dictionary<string, string>();

        foreach (var role in new[] { RoleNames.Student, RoleNames.Administrator })
        {
            if (!await roles.RoleExistsAsync(role))
            {
                EnsureSucceeded(await roles.CreateAsync(new IdentityRole(role)), $"create role '{role}'");
            }
        }

        foreach (var (userName, role) in accounts)
        {
            var user = await users.FindByNameAsync(userName);
            if (user is null)
            {
                user = new ApplicationUser { UserName = userName };
                EnsureSucceeded(await users.CreateAsync(user, passwords[userName]!), $"create account '{userName}'");
            }
            else if (user.PasswordHash is null ||
                users.PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, passwords[userName]!) == PasswordVerificationResult.Failed)
            {
                throw new InvalidOperationException($"The configured password does not match existing demo account '{userName}'.");
            }

            if (!await users.IsInRoleAsync(user, role))
            {
                EnsureSucceeded(await users.AddToRoleAsync(user, role), $"assign role '{role}' to '{userName}'");
            }

            if (role == RoleNames.Student)
                studentUserIds.Add(userName, user.Id);
        }

        await DemoAcademicSeeder.SeedAsync(db, studentUserIds);
        await transaction.CommitAsync();
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            var codes = string.Join(", ", result.Errors.Select(error => error.Code));
            throw new InvalidOperationException($"Could not {operation}. Identity errors: {codes}.");
        }
    }
}
