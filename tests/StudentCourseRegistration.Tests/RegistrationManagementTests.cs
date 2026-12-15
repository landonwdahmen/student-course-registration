using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudentCourseRegistration.Web.Data;
using StudentCourseRegistration.Web.Models;
using StudentCourseRegistration.Web.Services;

namespace StudentCourseRegistration.Tests;

public partial class RegistrationTests
{
    private const string Mine = "/MyRegistrations";
    private const string Requests = "/RegistrationRequests";
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task StudentCanManageOneOrManyOwnedRegistrationsWithPartialSuccess(bool drop, bool batch)
    {
        var student = await CreateStudentAsync();
        var otherStudent = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var administrator = await AdministratorIdAsync(db);
        var status = drop ? RegistrationStatus.Approved : RegistrationStatus.Pending;
        var wrongStatus = drop ? RegistrationStatus.Pending : RegistrationStatus.Approved;
        var first = await AddRegistrationAsync(db, student, "CSC 150", status, administrator: administrator);
        var second = await AddRegistrationAsync(db, student, "ENGL 101", status, administrator: administrator);
        var wrong = await AddRegistrationAsync(db, student, "CSC 250", wrongStatus, administrator: administrator);
        var other = await AddRegistrationAsync(db, otherStudent, "CSC 410", status, administrator: administrator);
        using var client = await SignInAsync(student);
        var html = await client.GetStringAsync(Mine);
        Assert.DoesNotContain("CSC 410", html);
        Assert.Contains("Spring 2027", html);
        Assert.Contains("Add courses from the catalog", html);
        var enrolled = html[html.IndexOf("Enrolled courses", StringComparison.Ordinal)..
            html.IndexOf("Pending requests", StringComparison.Ordinal)];
        Assert.Contains(drop ? "CSC 150" : "CSC 250", enrolled);
        Assert.DoesNotContain(drop ? "CSC 250" : "CSC 150", enrolled);
        var selections = new List<string> { ChoiceFromPage(html, first) };
        if (batch)
            selections.AddRange([Selection(other), "broken", Selection(wrong), ChoiceFromPage(html, second)]);

        var action = drop ? "Drop" : "Withdraw";
        using var response = await PostFormAsync(client, $"{Mine}/{action}", Mine,
            selections.Select(selection => KeyValuePair.Create("selections", selection)));
        var result = await ReadRedirectAsync(client, response);
        var changed = drop ? RegistrationStatus.Dropped : RegistrationStatus.Withdrawn;
        Assert.Contains($"CSC 150 (Spring 2027): {changed}.", result);
        using var stale = await PostFormAsync(client, $"{Mine}/{action}", Mine,
            [KeyValuePair.Create("selections", selections[0])]);
        Assert.Contains("has changed", await ReadRedirectAsync(client, stale));
        if (batch)
        {
            Assert.Contains($"ENGL 101 (Spring 2027): {changed}.", result);
            Assert.Contains("not found in your account", result);
            Assert.Contains("was invalid", result);
            Assert.Contains($"requires {status} status", result);
        }

        await db.Entry(first).ReloadAsync();
        await db.Entry(second).ReloadAsync();
        await db.Entry(wrong).ReloadAsync();
        await db.Entry(other).ReloadAsync();
        Assert.Equal(changed, first.Status);
        Assert.Equal(batch ? changed : status, second.Status);
        Assert.Equal(wrongStatus, wrong.Status);
        Assert.Equal(status, other.Status);
        Assert.Equal(drop ? administrator : null, first.DecidedByUserId);
        Assert.Equal(drop ? Now.AddHours(-1) : (DateTimeOffset?)null, first.DecidedAtUtc);
    }

    [Fact]
    public async Task AdministratorCanFilterReviewApproveAndDenyAndStudentCanAddAnotherCourse()
    {
        var student = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await AddCompletionAsync(db, student.Id, "CSC 150", Today);
        var pending = await AddRegistrationAsync(db, student, "CSC 250", RegistrationStatus.Pending);
        var fall = await AddRegistrationAsync(db, student, "CSC 150", RegistrationStatus.Pending, term: AcademicTerm.Fall);
        var denied = await AddRegistrationAsync(db, student, "ENGL 101", RegistrationStatus.Denied);
        var semesterId = await db.CourseOfferings.Where(o => o.Id == pending.CourseOfferingId).Select(o => o.SemesterId).SingleAsync();
        using var admin = await SignInAdministratorAsync();
        var list = await admin.GetStringAsync(Requests);
        Assert.Contains(student.UserName, list);
        Assert.Contains(DetailsPath(pending), list);
        Assert.Contains(DetailsPath(fall), list);
        Assert.DoesNotContain(DetailsPath(denied), list);
        var filtered = await admin.GetStringAsync($"{Requests}?status=Pending&semesterId={semesterId}");
        Assert.Contains(DetailsPath(pending), filtered);
        Assert.DoesNotContain(DetailsPath(fall), filtered);
        Assert.Contains(DetailsPath(denied), await admin.GetStringAsync($"{Requests}?status=Denied"));
        var details = DetailsPath(pending);
        var review = await admin.GetStringAsync(details);
        Assert.Contains("CSC 150", review);
        Assert.Contains("Completed Dec 10, 2026", review);
        Assert.Contains($"formaction=\"{Requests}/Deny\"", review);
        var version = VersionFromPage(review);
        using var approve = await PostFormAsync(admin, $"{Requests}/Approve", details,
            DecisionFields(pending, version).Append(KeyValuePair.Create("DecidedByUserId", student.UserId)));
        var approved = await ReadRedirectAsync(admin, approve);
        Assert.Contains("Request approved.", approved);
        Assert.Contains(PostgresAuthFixture.Administrator, approved);
        using var stale = await PostFormAsync(admin, $"{Requests}/Deny", details, DecisionFields(pending, version));
        Assert.Contains("has changed", await ReadRedirectAsync(admin, stale));
        using var invalid = await PostFormAsync(admin, $"{Requests}/Deny", details,
            DecisionFields(pending, VersionFromPage(review), includeVersion: false));
        Assert.Contains("decision form was invalid", await ReadRedirectAsync(admin, invalid));
        var fallVersion = VersionFromPage(await admin.GetStringAsync(DetailsPath(fall)));
        using var deny = await PostFormAsync(admin, $"{Requests}/Deny", DetailsPath(fall), DecisionFields(fall, fallVersion));
        Assert.Contains("Request denied.", await ReadRedirectAsync(admin, deny));

        var administrator = await AdministratorIdAsync(db);
        foreach (var (registration, expected) in new[] { (pending, RegistrationStatus.Approved), (fall, RegistrationStatus.Denied) })
        {
            await db.Entry(registration).ReloadAsync();
            Assert.Equal(expected, registration.Status);
            Assert.Equal(administrator, registration.DecidedByUserId);
            Assert.Equal(Now, registration.DecidedAtUtc);
            Assert.Equal(Now.AddDays(-1), registration.RequestedAtUtc);
        }

        using var client = await SignInAsync(student);
        using var duplicate = await PostAsync(client, [pending.CourseOfferingId.ToString()], Catalog);
        Assert.Contains("already exists (Approved)", await ReadRedirectAsync(client, duplicate));
        var addedOffering = await OfferingAsync(db, "CSC 150");
        using var add = await PostAsync(client, [addedOffering.ToString()], Catalog);
        Assert.Contains("Request submitted.", await ReadRedirectAsync(client, add));
        var mine = await client.GetStringAsync(Mine);
        Assert.Contains(Selection(pending), mine);
        Assert.Contains("Pending", mine);
        Assert.Equal(4, await db.Registrations.CountAsync(r => r.StudentId == student.Id));
    }

    [Theory]
    [InlineData(RegistrationStatus.Denied)]
    [InlineData(RegistrationStatus.Withdrawn)]
    [InlineData(RegistrationStatus.Dropped)]
    public async Task StudentResubmitsInactiveRegistrationUsingVersionFromDetails(RegistrationStatus status)
    {
        var student = await CreateStudentAsync();
        var outsider = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var row = await AddRegistrationAsync(db, student, "CSC 150", status, administrator: await AdministratorIdAsync(db));
        var details = $"{Catalog}/Details/{row.CourseOfferingId}";
        using var client = await SignInAsync(student);
        using var otherClient = await SignInAsync(outsider);
        Assert.Contains("Review and resubmit CSC 150", await client.GetStringAsync(Catalog));
        var html = await client.GetStringAsync(details);
        Assert.Contains("Resubmit request", html);
        var fields = DecisionFields(row, VersionFromPage(html), id: row.CourseOfferingId).ToList();
        using var rejected = await PostFormAsync(otherClient, $"{Catalog}/Resubmit", details, fields);
        Assert.Contains("was not found", await ReadRedirectAsync(otherClient, rejected));
        using var submit = await PostFormAsync(client, $"{Catalog}/Resubmit", details, fields);
        Assert.Contains("Request resubmitted.", await ReadRedirectAsync(client, submit));
        using var stale = await PostFormAsync(client, $"{Catalog}/Resubmit", details, fields);
        Assert.Contains("has changed", await ReadRedirectAsync(client, stale));
        Assert.DoesNotContain("Resubmit request", await client.GetStringAsync(details));
        using var duplicate = await PostAsync(client, [row.CourseOfferingId.ToString()], details);
        Assert.Contains("already exists (Pending)", await ReadRedirectAsync(client, duplicate));
        var persisted = await db.Registrations.AsNoTracking().SingleAsync(r => r.StudentId == student.Id);
        Assert.Equal(row.Id, persisted.Id);
        Assert.Equal(RegistrationStatus.Pending, persisted.Status);
        Assert.Equal(Now, persisted.RequestedAtUtc);
        Assert.Null(persisted.DecidedByUserId);
        Assert.Null(persisted.DecidedAtUtc);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task ApprovalAndResubmissionRecheckPrerequisitesAndAvailability(bool approve, bool expired)
    {
        var student = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (expired)
            await AddCompletionAsync(db, student.Id, "CSC 150", Today);
        var administrator = await AdministratorIdAsync(db);
        var status = approve ? RegistrationStatus.Pending : RegistrationStatus.Denied;
        var row = await AddRegistrationAsync(db, student, "CSC 250", status,
            expired ? 2026 : 2027, expired ? AcademicTerm.Fall : AcademicTerm.Spring);
        var service = scope.ServiceProvider.GetRequiredService<RegistrationService>();
        var result = approve
            ? await service.DecideAsync(administrator, Change(row), approve: true, default)
            : await service.ResubmitAsync(student.UserId, row.CourseOfferingId, row.Version, default);
        Assert.False(result.Succeeded);
        Assert.Contains(expired ? "no longer available" : "Missing completed prerequisites: CSC 150", result.Message);
        Assert.Equal(status, (await db.Registrations.AsNoTracking().SingleAsync(r => r.Id == row.Id)).Status);
    }

    [Theory]
    [InlineData(RegistrationStatus.Pending)]
    [InlineData(RegistrationStatus.Approved)]
    [InlineData(RegistrationStatus.Denied)]
    [InlineData(RegistrationStatus.Withdrawn)]
    [InlineData(RegistrationStatus.Dropped)]
    public async Task LifecycleRejectsAllDisallowedSourcesEvenWithCurrentVersion(RegistrationStatus status)
    {
        var student = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var administrator = await AdministratorIdAsync(db);
        var row = await AddRegistrationAsync(db, student, "CSC 150", status);
        var service = scope.ServiceProvider.GetRequiredService<RegistrationService>();
        var change = Change(row);
        if (status != RegistrationStatus.Pending)
        {
            foreach (var approve in new[] { true, false })
                Assert.False((await service.DecideAsync(administrator, change, approve, default)).Succeeded);
            Assert.False(Assert.Single((await service.ManageAsync(student.UserId, [Selection(row)], drop: false, default)).Outcomes).Succeeded);
        }
        if (status != RegistrationStatus.Approved)
            Assert.False(Assert.Single((await service.ManageAsync(student.UserId, [Selection(row)], drop: true, default)).Outcomes).Succeeded);
        if (status is RegistrationStatus.Approved or RegistrationStatus.Pending)
            Assert.False((await service.ResubmitAsync(student.UserId, row.CourseOfferingId, row.Version, default)).Succeeded);
        Assert.False((await service.DecideAsync(student.UserId, change, approve: false, default)).Succeeded);
        Assert.Equal(status, (await db.Registrations.AsNoTracking().SingleAsync(r => r.Id == row.Id)).Status);
    }

    [Theory]
    [InlineData(RegistrationStatus.Pending, "approve", "deny")]
    [InlineData(RegistrationStatus.Pending, "approve", "withdraw")]
    [InlineData(RegistrationStatus.Pending, "deny", "withdraw")]
    [InlineData(RegistrationStatus.Approved, "drop", "drop")]
    [InlineData(RegistrationStatus.Dropped, "resubmit", "resubmit")]
    public async Task CompetingChangesThatPassTheVersionCheckHaveOneWinner(RegistrationStatus status, string firstAction,
        string secondAction)
    {
        var student = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var administrator = await AdministratorIdAsync(db);
        var row = await AddRegistrationAsync(db, student, "CSC 150", status);
        var gate = new ConcurrentSaveGate(row.CourseOfferingId, EntityState.Modified);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(db.Database.GetConnectionString())
            .AddInterceptors(gate).Options;
        await using var first = new ApplicationDbContext(options);
        await using var second = new ApplicationDbContext(options);
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var results = await Task.WhenAll(RunAsync(first, firstAction), RunAsync(second, secondAction));
        var winner = Assert.Single(results, result => result.Outcome.Succeeded);
        Assert.Contains("has changed", Assert.Single(results, result => !result.Outcome.Succeeded).Outcome.Message);
        var saved = await db.Registrations.AsNoTracking().SingleAsync(r => r.Id == row.Id);
        Assert.Equal(winner.Status, saved.Status);
        Assert.NotEqual(row.Version, saved.Version);

        async Task<(RegistrationOutcome Outcome, RegistrationStatus Status)> RunAsync(ApplicationDbContext context, string action)
        {
            var service = new RegistrationService(context, clock);
            return action switch
            {
                "approve" => (await service.DecideAsync(administrator, Change(row), true, default), RegistrationStatus.Approved),
                "deny" => (await service.DecideAsync(administrator, Change(row), false, default), RegistrationStatus.Denied),
                "drop" => (Assert.Single((await service.ManageAsync(student.UserId, [Selection(row)], true, default)).Outcomes),
                    RegistrationStatus.Dropped),
                "withdraw" => (Assert.Single((await service.ManageAsync(student.UserId, [Selection(row)], false, default)).Outcomes),
                    RegistrationStatus.Withdrawn),
                "resubmit" => (await service.ResubmitAsync(student.UserId, row.CourseOfferingId, row.Version, default),
                    RegistrationStatus.Pending),
                _ => throw new ArgumentOutOfRangeException(nameof(action))
            };
        }
    }

    [Fact]
    public async Task ManagementRoutesEnforceRolesAndAntiforgery()
    {
        using var anonymous = fixture.CreateClient();
        using var student = await SignInAsync(await CreateStudentAsync());
        using var admin = await SignInAdministratorAsync();
        foreach (var (path, owner, other, post) in new[]
        {
            (Mine, student, admin, false), (Requests, admin, student, false),
            ($"{Requests}/Details/1", admin, student, false),
            ($"{Mine}/Drop", student, admin, true), ($"{Mine}/Withdraw", student, admin, true),
            ($"{Requests}/Approve", admin, student, true), ($"{Requests}/Deny", admin, student, true),
            ($"{Catalog}/Resubmit", student, admin, true)
        })
        {
            using var challenge = await SendAsync(anonymous, path, post);
            Assert.Equal("/Account/Login", challenge.Headers.Location?.AbsolutePath);
            using var denied = await SendAsync(other, path, post);
            Assert.Equal("/Account/AccessDenied", denied.Headers.Location?.AbsolutePath);
            if (post)
            {
                using var withoutToken = await SendAsync(owner, path, post);
                Assert.Equal(HttpStatusCode.BadRequest, withoutToken.StatusCode);
                using var get = await owner.GetAsync(path);
                Assert.True(get.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
            }
        }

        var empty = await student.GetStringAsync(Mine);
        Assert.Contains("You are not enrolled in any courses.", empty);
        Assert.Contains("You have no pending requests.", empty);
        using var selection = await PostFormAsync(student, $"{Mine}/Drop", Mine, []);
        Assert.Contains("Select at least one registration.", await ReadRedirectAsync(student, selection));
    }

    private async Task<HttpClient> SignInAdministratorAsync()
    {
        var client = fixture.CreateClient();
        using var login = await AuthenticationTests.SignInAsync(client,
            PostgresAuthFixture.Administrator, fixture.AdministratorPassword);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return client;
    }

    private static Task<string> AdministratorIdAsync(ApplicationDbContext db)
        => db.Users.Where(u => u.UserName == PostgresAuthFixture.Administrator).Select(u => u.Id).SingleAsync();

    private static async Task<Registration> AddRegistrationAsync(ApplicationDbContext db, TestStudent student, string number,
        RegistrationStatus status, int year = 2027, AcademicTerm term = AcademicTerm.Spring, string? administrator = null)
    {
        var hasDecision = administrator is not null && status is
            (RegistrationStatus.Approved or RegistrationStatus.Denied or RegistrationStatus.Dropped);
        var row = new Registration
        {
            StudentId = student.Id,
            CourseOfferingId = await OfferingAsync(db, number, year, term),
            Status = status,
            RequestedAtUtc = Now.AddDays(-1),
            DecidedByUserId = hasDecision ? administrator : null,
            DecidedAtUtc = hasDecision ? Now.AddHours(-1) : null
        };
        db.Registrations.Add(row);
        await db.SaveChangesAsync();
        return row;
    }

    private static string DetailsPath(Registration row) => $"{Requests}/Details/{row.Id}";
    private static string Selection(Registration row) => $"{row.Id}:{row.Version}";
    private static RegistrationChange Change(Registration row) => new() { Id = row.Id, Version = row.Version };

    private static string VersionFromPage(string html)
    {
        var version = Regex.Match(html, """name="Version" value="(\d+)""");
        Assert.True(version.Success, "The form should include the current version.");
        return version.Groups[1].Value;
    }

    private static string ChoiceFromPage(string html, Registration row)
    {
        var selection = Regex.Match(html, $"""name="selections" value="({row.Id}:\d+)""");
        Assert.True(selection.Success, "The registration should have a selectable versioned checkbox.");
        return selection.Groups[1].Value;
    }

    private static IEnumerable<KeyValuePair<string, string>> DecisionFields(Registration row, string version,
        int? id = null, bool includeVersion = true)
    {
        yield return KeyValuePair.Create("Id", (id ?? row.Id).ToString());
        if (includeVersion)
            yield return KeyValuePair.Create("Version", version);
    }

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string path, string source,
        IEnumerable<KeyValuePair<string, string>> fields)
    {
        var token = await AuthenticationTests.GetAntiforgeryTokenAsync(client, source);
        using var form = new FormUrlEncodedContent(fields.Append(KeyValuePair.Create("__RequestVerificationToken", token)));
        return await client.PostAsync(path, form);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string path, bool post)
    {
        using var request = new HttpRequestMessage(post ? HttpMethod.Post : HttpMethod.Get, path);
        return await client.SendAsync(request);
    }
}
