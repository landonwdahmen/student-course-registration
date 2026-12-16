using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using StudentCourseRegistration.Web.Data;
using StudentCourseRegistration.Web.Models;
using StudentCourseRegistration.Web.Services;

namespace StudentCourseRegistration.Tests;

public partial class RegistrationTests
{
    [Fact]
    public async Task Dashboards_AggregateOwnedRecordsAndMatchParameterizedSql()
    {
        var student = await CreateStudentAsync();
        var other = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var dashboard = scope.ServiceProvider.GetRequiredService<RegistrationDashboard>();
        var baseline = await dashboard.ForAdministratorAsync(default);
        var spring = await OfferingAsync(db, "CSC 150");
        var fall = await OfferingAsync(db, "CSC 150", term: AcademicTerm.Fall);
        var composition = await OfferingAsync(db, "ENGL 101");
        var math = await OfferingAsync(db, "MATH 123");
        await RequestAsync(scope, student, spring, fall, composition, math);
        await RequestAsync(scope, other, spring);
        var rows = await db.Registrations.Where(r => r.StudentId == student.Id).ToListAsync();
        rows.Single(r => r.CourseOfferingId == spring).Status = RegistrationStatus.Approved;
        rows.Single(r => r.CourseOfferingId == fall).Status = RegistrationStatus.Approved;
        rows.Single(r => r.CourseOfferingId == math).Status = RegistrationStatus.Denied;
        await db.SaveChangesAsync();

        var summary = await dashboard.ForStudentAsync(student.UserId, default);
        Assert.Equal(2, summary.Count(RegistrationStatus.Approved));
        Assert.Equal(1, summary.Count(RegistrationStatus.Pending));
        Assert.Equal(1, summary.Count(RegistrationStatus.Denied));
        Assert.Equal(new[] { "Spring 2027", "Fall 2027" }, summary.Semesters.Select(s => s.Semester.Label));
        Assert.Equal(new[] { 4, 4 }, summary.Semesters.Select(s => s.ApprovedCredits));
        var otherSummary = await dashboard.ForStudentAsync(other.UserId, default);
        Assert.Equal(0, otherSummary.Count(RegistrationStatus.Approved));
        Assert.Equal(0, Assert.Single(otherSummary.Semesters).ApprovedCredits);
        Assert.Empty((await dashboard.ForStudentAsync(null, default)).Semesters);

        var administrator = await dashboard.ForAdministratorAsync(default);
        Assert.Equal(baseline.GetValueOrDefault(RegistrationStatus.Pending) + 2, administrator[RegistrationStatus.Pending]);
        Assert.Equal(baseline.GetValueOrDefault(RegistrationStatus.Approved) + 2, administrator[RegistrationStatus.Approved]);
        Assert.Equal(baseline.GetValueOrDefault(RegistrationStatus.Denied) + 1, administrator[RegistrationStatus.Denied]);

        using var studentClient = await SignInAsync(student);
        var studentHtml = await studentClient.GetStringAsync("/StudentDashboard");
        Assert.Contains("<dt>Approved courses</dt><dd>2</dd>", studentHtml);
        Assert.Contains("<dt>Fall 2027</dt><dd>4</dd>", studentHtml);
        using var adminClient = fixture.CreateClient();
        using var login = await AuthenticationTests.SignInAsync(adminClient,
            PostgresAuthFixture.Administrator, fixture.AdministratorPassword);
        var adminHtml = await adminClient.GetStringAsync("/AdministratorDashboard");
        Assert.Contains("<dt>Pending</dt><dd>" + administrator[RegistrationStatus.Pending] + "</dd>", adminHtml);
        Assert.Contains("/RegistrationRequests?status=Pending", adminHtml);

        // The equivalent parameterized SQL example in docs/TECHNICAL-COMPARISONS.md.
        await db.Database.OpenConnectionAsync();
        await using var command = (NpgsqlCommand)db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            SELECT sem."Id", sem."Term", sem."Year", r."Status", count(*)::integer,
                   sum(CASE WHEN r."Status" = $2 THEN c."Credits" ELSE 0 END)::integer
            FROM "Registrations" r
            JOIN "Students" st ON st."Id" = r."StudentId"
            JOIN "CourseOfferings" o ON o."Id" = r."CourseOfferingId"
            JOIN "Semesters" sem ON sem."Id" = o."SemesterId"
            JOIN "Courses" c ON c."Id" = o."CourseId"
            WHERE st."ApplicationUserId" = $1
            GROUP BY sem."Id", sem."Term", sem."Year", sem."StartsOn", r."Status"
            ORDER BY sem."StartsOn", sem."Id";
            """;
        command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = student.UserId });
        command.Parameters.Add(new NpgsqlParameter<int> { TypedValue = (int)RegistrationStatus.Approved });
        var sql = new List<(CatalogSemester Semester, RegistrationStatus Status, int Count, int Credits)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var semester = new CatalogSemester(reader.GetInt32(0), (AcademicTerm)reader.GetInt32(1), reader.GetInt32(2));
            sql.Add((semester, (RegistrationStatus)reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5)));
        }
        var linq = summary.Semesters.SelectMany(semester => semester.Counts.Select(count =>
            (semester.Semester, count.Status, count.Count,
                count.Status == RegistrationStatus.Approved ? semester.ApprovedCredits : 0)));
        Assert.Equal(linq.OrderBy(row => row.Semester.Id).ThenBy(row => row.Status),
            sql.OrderBy(row => row.Semester.Id).ThenBy(row => row.Status));
    }
}
