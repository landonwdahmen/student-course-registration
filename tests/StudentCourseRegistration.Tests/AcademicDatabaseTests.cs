using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using StudentCourseRegistration.Web.Data;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Tests;

[Collection(PostgresCollection.Name)]
public class AcademicDatabaseTests(PostgresAuthFixture fixture)
{
    [Fact]
    public async Task Upgrade_AppliesAcademicMigrationAlongsideIdentity()
    {
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.True(migrations.Length >= 2);
        Assert.EndsWith("_InitialIdentity", migrations[0]);
        Assert.EndsWith("_AddAcademicCatalog", migrations[1]);
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.False(await db.Students.AnyAsync(s => s.ApplicationUser.UserName == PostgresAuthFixture.Student));
        Assert.True(await db.CourseOfferings.AnyAsync(o => o.Course.Number == "CSC 150"
            && o.Semester.Term == AcademicTerm.Spring && o.Semester.Year == 2027));
    }

    [Fact]
    public async Task DemoSeed_RerunsKeepCountsRelationshipsAndIdentityIntact()
    {
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var before = await db.Users.AsNoTracking().OrderBy(u => u.Id)
            .Select(u => new { u.Id, u.PasswordHash, u.SecurityStamp }).ToListAsync();

        await Task.WhenAll(fixture.SeedDemoAsync(), fixture.SeedDemoAsync());

        var after = await db.Users.AsNoTracking().OrderBy(u => u.Id)
            .Select(u => new { u.Id, u.PasswordHash, u.SecurityStamp }).ToListAsync();
        Assert.True(before.SequenceEqual(after), "Reruns must preserve user IDs, hashes and security stamps.");
        Assert.Equal(7, await db.Users.CountAsync());
        Assert.Equal(7, await db.UserRoles.CountAsync());
        Assert.Equal(8, await db.Courses.CountAsync());
        Assert.Equal(3, await db.Semesters.CountAsync());
        Assert.Equal(18, await db.CourseOfferings.CountAsync());
        Assert.Equal(6, await db.CoursePrerequisites.CountAsync());
        Assert.Equal(9, await db.CourseCompletions.CountAsync());
        Assert.All(await db.CourseCompletions.ToListAsync(), c => Assert.True(c.CompletedOn < new DateOnly(2027, 1, 11)));

        var profiles = await db.Students.AsNoTracking().OrderBy(s => s.ApplicationUser.UserName)
            .Select(s => new
            {
                s.ApplicationUser.UserName,
                Courses = s.Completions.OrderBy(c => c.Course.Number).Select(c => c.Course.Number).ToList()
            }).ToListAsync();
        Assert.Equal(new[] { "student1", "student2", "student3", "student4" }, profiles.Select(p => p.UserName));
        Assert.Empty(profiles[0].Courses);
        Assert.Equal(new[] { "CSC 150", "CSC 250" }, profiles[1].Courses);
        Assert.Equal(new[] { "CSC 150", "CSC 250", "CSC 320", "CSC 350" }, profiles[2].Courses);
        Assert.Equal(new[] { "CSC 150", "CSC 250", "CSC 320" }, profiles[3].Courses);

        var prerequisites = await db.CoursePrerequisites.AsNoTracking()
            .OrderBy(p => p.Course.Number).ThenBy(p => p.PrerequisiteCourse.Number)
            .Select(p => p.Course.Number + "/" + p.PrerequisiteCourse.Number).ToListAsync();
        Assert.Equal(new[] { "CSC 250/CSC 150", "CSC 300/CSC 250", "CSC 320/CSC 250", "CSC 350/CSC 250",
            "CSC 410/CSC 320", "CSC 410/CSC 350" }, prerequisites);
    }

    [Theory]
    [InlineData("profile", PostgresErrorCodes.UniqueViolation)]
    [InlineData("number", PostgresErrorCodes.UniqueViolation)]
    [InlineData("semester", PostgresErrorCodes.UniqueViolation)]
    [InlineData("offering", PostgresErrorCodes.UniqueViolation)]
    [InlineData("prerequisite", PostgresErrorCodes.UniqueViolation)]
    [InlineData("completion", PostgresErrorCodes.UniqueViolation)]
    [InlineData("self-prerequisite", PostgresErrorCodes.CheckViolation)]
    [InlineData("zero-credits", PostgresErrorCodes.CheckViolation)]
    [InlineData("date-order", PostgresErrorCodes.CheckViolation)]
    [InlineData("missing-user", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("delete-course", PostgresErrorCodes.ForeignKeyViolation)]
    public async Task Database_RejectsInvalidAcademicRecords(string scenario, string sqlState)
    {
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var course = await db.Courses.AsNoTracking().SingleAsync(c => c.Number == "CSC 150");
        var term = await db.Semesters.AsNoTracking().SingleAsync(s => s.Term == AcademicTerm.Spring);
        switch (scenario)
        {
            case "profile":
                var userId = await db.Students.Select(s => s.ApplicationUserId).FirstAsync();
                db.Students.Add(new Student { ApplicationUserId = userId });
                break;
            case "number":
            case "zero-credits":
                db.Courses.Add(new Course
                {
                    Number = scenario == "number" ? course.Number : "TEST 101", Name = course.Name,
                    Description = course.Description, Credits = scenario == "zero-credits" ? 0 : course.Credits
                });
                break;
            case "semester":
            case "date-order":
                db.Semesters.Add(new Semester
                {
                    Term = term.Term, Year = scenario == "semester" ? term.Year : 2030,
                    StartsOn = term.StartsOn, EndsOn = scenario == "date-order" ? term.StartsOn.AddDays(-1) : term.EndsOn
                });
                break;
            case "offering":
                db.CourseOfferings.Add(new CourseOffering { CourseId = course.Id, SemesterId = term.Id });
                break;
            case "prerequisite":
                db.CoursePrerequisites.Add(await db.CoursePrerequisites.AsNoTracking().FirstAsync());
                break;
            case "completion":
                db.CourseCompletions.Add(await db.CourseCompletions.AsNoTracking().FirstAsync());
                break;
            case "self-prerequisite":
                db.CoursePrerequisites.Add(new CoursePrerequisite { CourseId = course.Id, PrerequisiteCourseId = course.Id });
                break;
            case "missing-user":
                db.Students.Add(new Student { ApplicationUserId = "missing-test-user" });
                break;
            case "delete-course":
                db.Courses.Remove(course);
                break;
        }

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(sqlState, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }
}
