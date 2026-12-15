using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using StudentCourseRegistration.Web.Data;
using StudentCourseRegistration.Web.Models;
using StudentCourseRegistration.Web.Services;

namespace StudentCourseRegistration.Tests;

[Collection(PostgresCollection.Name)]
public partial class RegistrationTests(PostgresAuthFixture fixture) : IAsyncLifetime
{
    private const string Catalog = "/CourseCatalog";
    private const string Submit = Catalog + "/RequestRegistration";
    private static readonly DateOnly Today = new(2026, 12, 10);
    private readonly List<TestStudent> _students = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        if (_students.Count == 0)
            return;
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var ids = _students.Select(s => s.Id).ToArray();
        var userIds = _students.Select(s => s.UserId).ToArray();
        await db.Registrations.Where(r => ids.Contains(r.StudentId)).ExecuteDeleteAsync();
        await db.CourseCompletions.Where(c => ids.Contains(c.StudentId)).ExecuteDeleteAsync();
        await db.Students.Where(s => ids.Contains(s.Id)).ExecuteDeleteAsync();
        await db.Users.Where(u => userIds.Contains(u.Id)).ExecuteDeleteAsync();
    }

    [Theory]
    [InlineData("CSC 150", false, false, 0, true, null)]
    [InlineData("CSC 410", true, true, 0, true, null)]
    [InlineData("CSC 410", false, false, 0, false, "CSC 320, CSC 350")]
    [InlineData("CSC 410", true, false, 0, false, "CSC 350")]
    [InlineData("CSC 410", true, true, 1, false, "CSC 350")]
    public async Task Request_RequiresEveryDirectPrerequisiteCompletedByToday(string number,
        bool completed320, bool completed350, int completionDateOffset, bool success, string? missing)
    {
        var student = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (completed320)
            await AddCompletionAsync(db, student.Id, "CSC 320", Today);
        if (completed350)
            await AddCompletionAsync(db, student.Id, "CSC 350", Today.AddDays(completionDateOffset));
        var offeringId = await OfferingAsync(db, number);

        var outcome = Assert.Single((await RequestAsync(scope, student, offeringId)).Outcomes);
        Assert.Equal(success, outcome.Succeeded);
        if (missing is not null)
            Assert.Contains($"Missing completed prerequisites: {missing}.", outcome.Message);

        var persisted = await db.Registrations.AsNoTracking().SingleOrDefaultAsync(r => r.StudentId == student.Id);
        if (success)
        {
            Assert.NotNull(persisted);
            Assert.Equal(offeringId, persisted.CourseOfferingId);
            Assert.Equal(RegistrationStatus.Pending, persisted.Status);
            Assert.Equal(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero), persisted.RequestedAtUtc);
            Assert.Null(persisted.DecidedAtUtc);
            Assert.Null(persisted.DecidedByUserId);
            Assert.NotEqual(0u, persisted.Version);
        }
        else
        {
            Assert.Null(persisted);
        }
    }

    [Fact]
    public async Task Request_PendingApprovedAndSameBatchSelectionsDoNotCountAsCompletions()
    {
        var student = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var first = await OfferingAsync(db, "CSC 150");
        var dependent = await OfferingAsync(db, "CSC 250");

        var mixed = (await RequestAsync(scope, student, first, dependent)).Outcomes;
        Assert.Equal(new[] { true, false }, mixed.Select(o => o.Succeeded));
        Assert.Contains("Missing completed prerequisites: CSC 150.", mixed[1].Message);
        Assert.False(Assert.Single((await RequestAsync(scope, student, dependent)).Outcomes).Succeeded);

        var registration = await db.Registrations.SingleAsync(r => r.StudentId == student.Id);
        registration.Status = RegistrationStatus.Approved;
        await db.SaveChangesAsync();
        Assert.False(Assert.Single((await RequestAsync(scope, student, dependent)).Outcomes).Succeeded);
        Assert.Equal(1, await db.Registrations.CountAsync(r => r.StudentId == student.Id));
    }

    [Fact]
    public async Task Request_SavesEligibleSelectionsOnceAndReturnsEachInvalidOrUnavailableOutcome()
    {
        var student = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var first = await OfferingAsync(db, "CSC 150");
        var second = await OfferingAsync(db, "ENGL 101");
        var historical = await OfferingAsync(db, "CSC 150", 2026, AcademicTerm.Fall);

        var outcomes = (await RequestAsync(scope, student, first, first, second, historical, -1)).Outcomes;
        Assert.Equal(new[] { first, second, historical, -1 }, outcomes.Select(o => o.OfferingId));
        Assert.Equal(new[] { true, true, false, false }, outcomes.Select(o => o.Succeeded));
        Assert.Contains("no longer available", outcomes[2].Message);
        Assert.Contains("was not found", outcomes[3].Message);

        var duplicate = Assert.Single((await RequestAsync(scope, student, first)).Outcomes);
        Assert.False(duplicate.Succeeded);
        Assert.Contains("already exists (Pending)", duplicate.Message);
        var rows = await db.Registrations.Where(r => r.StudentId == student.Id).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(RegistrationStatus.Pending, r.Status));
    }

    [Fact]
    public async Task ConcurrentRequests_OneWinsUniqueIndexAndOtherOfferingIsSaved()
    {
        var student = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var duplicate = await OfferingAsync(db, "CSC 150");
        var other = await OfferingAsync(db, "ENGL 101");
        var gate = new ConcurrentSaveGate(duplicate, EntityState.Added);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(db.Database.GetConnectionString()).AddInterceptors(gate).Options;
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        await using var first = new ApplicationDbContext(options);
        await using var second = new ApplicationDbContext(options);

        var results = await Task.WhenAll(
            new RegistrationService(first, clock).RequestAsync(student.UserId, [duplicate], default),
            new RegistrationService(second, clock).RequestAsync(student.UserId, [duplicate, other], default));
        var competing = results.SelectMany(r => r.Outcomes).Where(o => o.OfferingId == duplicate).ToList();
        Assert.Single(competing, o => o.Succeeded);
        Assert.Equal("CSC 150 (Spring 2027): A registration record already exists.",
            Assert.Single(competing, o => !o.Succeeded).Message);
        Assert.True(results[1].Outcomes[1].Succeeded);
        Assert.Equal(2, await db.Registrations.CountAsync(r => r.StudentId == student.Id));
    }

    [Fact]
    public async Task Persistence_RejectsUnknownStatusAndDetectsStaleUpdates()
    {
        var student = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        await using var competingScope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var competingDb = competingScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var offeringId = await OfferingAsync(db, "CSC 150");
        Assert.True(Assert.Single((await RequestAsync(scope, student, offeringId)).Outcomes).Succeeded);
        var current = await db.Registrations.SingleAsync(r => r.StudentId == student.Id);
        var stale = await competingDb.Registrations.SingleAsync(r => r.Id == current.Id);

        current.Status = RegistrationStatus.Approved;
        await db.SaveChangesAsync();
        stale.Status = RegistrationStatus.Denied;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => competingDb.SaveChangesAsync());

        current.Status = (RegistrationStatus)99;
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, postgres.SqlState);
        Assert.Equal("CK_Registrations_Status", postgres.ConstraintName);
    }

    [Fact]
    public async Task CatalogPost_UsesAuthenticatedOwnerAndPreservesFiltersAndFeedback()
    {
        var student = await CreateStudentAsync();
        var anotherStudent = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var eligible = await OfferingAsync(db, "CSC 150");
        var dependent = await OfferingAsync(db, "CSC 250");
        var semester = await db.CourseOfferings.Where(o => o.Id == eligible).Select(o => o.SemesterId).SingleAsync();
        using var client = await SignInAsync(student);
        var fields = new Dictionary<string, string>
        {
            ["StudentId"] = anotherStudent.Id.ToString(),
            ["Query.Search"] = "computer science",
            ["Query.SemesterId"] = semester.ToString(),
            ["Query.Sort"] = "name-desc"
        };
        var catalog = $"{Catalog}?search=computer%20science&semesterId={semester}&sort=name-desc";
        using var response = await PostAsync(client, [eligible.ToString(), dependent.ToString()], catalog, fields);
        var result = await ReadRedirectAsync(client, response);
        Assert.Contains("Pending administrator review.", result);
        Assert.Contains("Missing completed prerequisites: CSC 150.", result);
        Assert.Contains("Request pending", result);
        Assert.Contains("Missing: CSC 150", result);
        Assert.Contains("search=computer%20science", response.Headers.Location!.OriginalString);
        Assert.Contains($"semesterId={semester}", response.Headers.Location.OriginalString);
        Assert.Contains("sort=name-desc", response.Headers.Location.OriginalString);
        using var refresh = await client.GetAsync(response.Headers.Location);
        Assert.DoesNotContain("Registration results", await refresh.Content.ReadAsStringAsync());
        var row = Assert.Single(await db.Registrations.Where(r => r.CourseOfferingId == eligible
            && (r.StudentId == student.Id || r.StudentId == anotherStudent.Id)).ToListAsync());
        Assert.Equal(student.Id, row.StudentId);
        Assert.Equal(RegistrationStatus.Pending, row.Status);
        Assert.False(await db.Registrations.AnyAsync(r => r.StudentId == student.Id && r.CourseOfferingId == dependent));
    }

    [Fact]
    public async Task MaximumBatch_KeepsAllLongResultsServerSideUntilRedirect()
    {
        var student = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var course = new Course { Number = "BATCH-REVIEW", Name = "Batch review", Description = "Test course", Credits = 3 };
        var prerequisites = Enumerable.Range(1, 8).Select(i => new CoursePrerequisite
        {
            Course = course,
            PrerequisiteCourse = new Course
            {
                Number = $"PREREQUISITE-{i:000}", Name = $"Prerequisite {i}", Description = "Test prerequisite", Credits = 3
            }
        }).ToArray();
        var offerings = Enumerable.Range(2090, RegistrationService.MaxOfferings).Select(year => new CourseOffering
        {
            Course = course,
            Semester = new Semester
            {
                Term = AcademicTerm.Spring, Year = year, StartsOn = new DateOnly(year, 1, 1), EndsOn = new DateOnly(year, 5, 1)
            }
        }).ToArray();
        db.AddRange(prerequisites);
        db.AddRange(offerings);
        await db.SaveChangesAsync();

        try
        {
            using var client = await SignInAsync(student);
            using var response = await PostAsync(client, offerings.Select(o => o.Id.ToString()), Catalog);
            var session = Assert.Single(response.Headers.GetValues("Set-Cookie"));
            Assert.StartsWith(".AspNetCore.Session=", session);
            Assert.True(session.Length < 512);
            Assert.Contains("secure", session, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("httponly", session, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Registration results", await client.GetStringAsync("/MyRegistrations"));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            using var catalog = await client.GetAsync(response.Headers.Location);
            Assert.Equal(HttpStatusCode.OK, catalog.StatusCode);
            Assert.True(catalog.Headers.CacheControl?.NoStore);
            var result = await catalog.Content.ReadAsStringAsync();
            Assert.Contains("0 succeeded, 20 failed.", result);
            Assert.Equal(RegistrationService.MaxOfferings, result.Split("Missing completed prerequisites:").Length - 1);
            Assert.DoesNotContain("Registration results", await client.GetStringAsync(response.Headers.Location));
            Assert.False(await db.Registrations.AnyAsync(r => r.StudentId == student.Id));
        }
        finally
        {
            db.RemoveRange(offerings);
            db.RemoveRange(prerequisites);
            await db.SaveChangesAsync();
            db.RemoveRange(offerings.Select(o => o.Semester));
            db.RemoveRange(prerequisites.Select(p => p.PrerequisiteCourse));
            db.Remove(course);
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Logout_DiscardsUnreadRegistrationFeedbackForTheNextUser()
    {
        var student = await CreateStudentAsync();
        var nextStudent = await CreateStudentAsync();
        using var client = await SignInAsync(student);
        using var response = await PostAsync(client, [], Catalog);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var token = await AuthenticationTests.GetAntiforgeryTokenAsync(client, "/StudentDashboard");
        using var logoutForm = new FormUrlEncodedContent([KeyValuePair.Create("__RequestVerificationToken", token)]);
        using var logout = await client.PostAsync("/Account/Logout", logoutForm);
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        using var login = await AuthenticationTests.SignInAsync(client, nextStudent.UserName, nextStudent.Password);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.DoesNotContain("Registration results", await client.GetStringAsync(Catalog));
    }

    [Fact]
    public async Task DetailsPost_SubmitsOneOfferingWithCompletedPrerequisites()
    {
        var student = await CreateStudentAsync();
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await AddCompletionAsync(db, student.Id, "CSC 150", Today);
        var offering = await OfferingAsync(db, "CSC 250");
        using var client = await SignInAsync(student);
        var details = $"{Catalog}/Details/{offering}";
        var html = await client.GetStringAsync(details);
        Assert.Contains("Prerequisites met", html);
        Assert.Contains($"""name="OfferingIds" value="{offering}" """.TrimEnd(), html);

        using var response = await PostAsync(client, [offering.ToString()], details);
        Assert.Contains("Request submitted.", await ReadRedirectAsync(client, response));
        Assert.Contains("Request pending administrator review.", await client.GetStringAsync(details));
    }

    [Theory]
    [InlineData(0, null, "Select at least one course offering.")]
    [InlineData(1, "broken", "The course selection was invalid.")]
    [InlineData(21, "1", "Select up to 20 course offerings")]
    public async Task CatalogPost_RejectsEmptyMalformedAndOversizedSubmissions(int count, string? value, string message)
    {
        var student = await CreateStudentAsync();
        using var client = await SignInAsync(student);
        using var response = await PostAsync(client, Enumerable.Repeat(value ?? "", count), Catalog);
        Assert.Contains(message, await ReadRedirectAsync(client, response));
        await using var scope = fixture.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .Registrations.AnyAsync(r => r.StudentId == student.Id));
    }

    [Fact]
    public async Task CatalogPost_RequiresRoleProfileAndAntiforgeryToken()
    {
        using var anonymous = fixture.CreateClient();
        using var empty = new FormUrlEncodedContent([]);
        using var challenge = await anonymous.PostAsync(Submit, empty);
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        Assert.Equal("/Account/Login", challenge.Headers.Location?.AbsolutePath);
        using var admin = fixture.CreateClient();
        using var adminLogin = await AuthenticationTests.SignInAsync(admin,
            PostgresAuthFixture.Administrator, fixture.AdministratorPassword);
        using var denied = await PostAsync(admin, ["1"], "/AdministratorDashboard");
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.Equal("/Account/AccessDenied", denied.Headers.Location?.AbsolutePath);

        using var profileless = fixture.CreateClient();
        using var profilelessLogin = await AuthenticationTests.SignInAsync(profileless,
            PostgresAuthFixture.Student, fixture.StudentPassword);
        using var missing = await PostAsync(profileless, ["1"], Catalog);
        Assert.Contains("A student profile is required", await ReadRedirectAsync(profileless, missing));

        var student = await CreateStudentAsync();
        using var client = await SignInAsync(student);
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var eligible = await OfferingAsync(db, "CSC 150");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["OfferingIds"] = eligible.ToString() });
        using var rejected = await client.PostAsync(Submit, form);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.False(await db.Registrations.AnyAsync(r => r.StudentId == student.Id));
    }

    private async Task<TestStudent> CreateStudentAsync()
    {
        await using var scope = fixture.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var username = $"registration-test-{Guid.NewGuid():N}";
        var password = $"A1!{Guid.NewGuid():N}";
        var user = new ApplicationUser { UserName = username };
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, RoleNames.Student)).Succeeded);
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var student = new Student { ApplicationUserId = user.Id };
        db.Students.Add(student);
        await db.SaveChangesAsync();
        var testStudent = new TestStudent(student.Id, user.Id, username, password);
        _students.Add(testStudent);
        return testStudent;
    }

    private async Task<HttpClient> SignInAsync(TestStudent student)
    {
        var client = fixture.CreateClient();
        using var login = await AuthenticationTests.SignInAsync(client, student.UserName, student.Password);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return client;
    }

    private static Task<RegistrationSubmission> RequestAsync(AsyncServiceScope scope, TestStudent student, params int[] ids)
        => scope.ServiceProvider.GetRequiredService<RegistrationService>().RequestAsync(student.UserId, ids, default);

    private static Task<int> OfferingAsync(ApplicationDbContext db, string number, int year = 2027,
        AcademicTerm term = AcademicTerm.Spring)
        => db.CourseOfferings.Where(o => o.Course.Number == number && o.Semester.Year == year && o.Semester.Term == term)
            .Select(o => o.Id).SingleAsync();

    private static async Task AddCompletionAsync(ApplicationDbContext db, int studentId, string number, DateOnly date)
    {
        var courseId = await db.Courses.Where(c => c.Number == number).Select(c => c.Id).SingleAsync();
        db.CourseCompletions.Add(new CourseCompletion { StudentId = studentId, CourseId = courseId, CompletedOn = date });
        await db.SaveChangesAsync();
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, IEnumerable<string> ids,
        string source, Dictionary<string, string>? extra = null)
    {
        var token = await AuthenticationTests.GetAntiforgeryTokenAsync(client, source);
        var fields = ids.Select(id => KeyValuePair.Create("OfferingIds", id)).ToList();
        fields.Add(KeyValuePair.Create("__RequestVerificationToken", token));
        if (extra is not null)
            fields.AddRange(extra);
        using var form = new FormUrlEncodedContent(fields);
        return await client.PostAsync(Submit, form);
    }

    private static async Task<string> ReadRedirectAsync(HttpClient client, HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return await client.GetStringAsync(response.Headers.Location);
    }

    private sealed record TestStudent(int Id, string UserId, string UserName, string Password);

    private sealed class ConcurrentSaveGate(int offeringId, EntityState state) : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _bothReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrivals;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<Registration>()
                .Any(e => e.State == state && e.Entity.CourseOfferingId == offeringId))
            {
                if (Interlocked.Increment(ref _arrivals) == 2)
                    _bothReady.SetResult();
                await _bothReady.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            }
            return result;
        }
    }
}
