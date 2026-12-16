using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudentCourseRegistration.Web.Data;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Tests;

public partial class RegistrationTests
{
    private const string CatalogApi = "/api/course-offerings";
    private const string RegistrationApi = "/api/registrations";

    [Fact]
    public async Task Api_RequiresStudentCookieWithoutRedirecting()
    {
        using var anonymous = fixture.CreateClient();
        using var admin = fixture.CreateClient();
        using var login = await AuthenticationTests.SignInAsync(admin,
            PostgresAuthFixture.Administrator, fixture.AdministratorPassword);

        foreach (var (client, status) in new[]
                 {
                     (anonymous, HttpStatusCode.Unauthorized),
                     (admin, HttpStatusCode.Forbidden)
                 })
        {
            using var catalog = await client.GetAsync(CatalogApi);
            using var request = await ApiPostAsync(client, RegistrationApi, """{"offeringIds":[1]}""");
            await AssertProblemAsync(catalog, status);
            await AssertProblemAsync(request, status);
        }
    }

    [Fact]
    public async Task CatalogApi_FiltersSortsAndReturnsEligibilityAndSameOriginDetailsLinks()
    {
        var student = await CreateStudentAsync();
        using var client = await SignInAsync(student);
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fallId = await db.Semesters.Where(s => s.Term == AcademicTerm.Fall && s.Year == 2027)
            .Select(s => s.Id).SingleAsync();
        await AddCompletionAsync(db, student.Id, "CSC 320", Today);
        var page = await client.GetFromJsonAsync<CatalogResponse>(
            $"{CatalogApi}?search=%20soFTware&semesterId={fallId}&sort=name-desc");
        Assert.NotNull(page);
        Assert.True(page.HasStudentProfile);
        Assert.Equal(new CatalogFilterResponse("soFTware", fallId, "name-desc"), page.Filters);
        var group = Assert.Single(page.Groups);
        Assert.Equal("Fall 2027", group.Label);
        Assert.Equal(new[] { "CSC 350", "CSC 410" }, group.Courses.Select(c => c.Number));
        var advanced = group.Courses[1];
        Assert.Equal(new[] { "CSC 320", "CSC 350" }, advanced.Prerequisites);
        Assert.Equal("Missing: CSC 350", advanced.Eligibility);
        Assert.True(advanced.MissingPrerequisites);
        Assert.True(advanced.CanRequest);
        Assert.StartsWith("/CourseCatalog/Details/", advanced.DetailsUrl);
        Assert.Contains($"semesterId={fallId}", advanced.DetailsUrl);
        Assert.Contains("Missing: CSC 350", await client.GetStringAsync(advanced.DetailsUrl));

        await AddCompletionAsync(db, student.Id, "CSC 350", Today);
        var eligible = await FindCatalogOfferingAsync(client, advanced.OfferingId);
        Assert.Equal("Prerequisites met", eligible.Eligibility);
        Assert.False(eligible.MissingPrerequisites);
        var none = await FindCatalogOfferingAsync(client, await OfferingAsync(db, "CSC 150"));
        Assert.Empty(none.Prerequisites);
        Assert.Null(none.Eligibility);

        var empty = await client.GetFromJsonAsync<CatalogResponse>($"{CatalogApi}?search=no+such+course");
        Assert.Empty(empty!.Groups);
        using var badQuery = await client.GetAsync($"{CatalogApi}?semesterId=-1");
        await AssertProblemAsync(badQuery, HttpStatusCode.BadRequest, validation: true);
    }

    [Fact]
    public async Task RegistrationApi_RejectsBadJsonSelectionsAndMissingOrInvalidAntiforgery()
    {
        var student = await CreateStudentAsync();
        using var client = await SignInAsync(student);
        var token = await AuthenticationTests.GetAntiforgeryTokenAsync(client, Catalog);
        const string valid = """{"offeringIds":[1]}""";
        using var missing = await ApiPostAsync(client, RegistrationApi, valid);
        await AssertProblemAsync(missing, HttpStatusCode.BadRequest);
        using var invalid = await ApiPostAsync(client, RegistrationApi, valid, "invalid");
        await AssertProblemAsync(invalid, HttpStatusCode.BadRequest);
        using var wrongMedia = await ApiPostAsync(client, RegistrationApi, valid, token, "text/plain");
        await AssertProblemAsync(wrongMedia, HttpStatusCode.UnsupportedMediaType);

        foreach (var body in new[]
                 {
                     "{", "null", "{}", """{"offeringIds":null}""", """{"offeringIds":[]}""",
                     """{"offeringIds":[1,0]}""", """{"offeringIds":[-1]}""", """{"offeringIds":[1.5]}""",
                     """{"offeringIds":["1"]}""", """{"offeringIds":[1],"studentId":1}""",
                     JsonSerializer.Serialize(new { offeringIds = Enumerable.Repeat(1, 21) })
                 })
        {
            using var response = await ApiPostAsync(client, RegistrationApi, body, token);
            await AssertProblemAsync(response, HttpStatusCode.BadRequest, validation: true);
        }

        await using var scope = fixture.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .Registrations.AnyAsync(r => r.StudentId == student.Id));
    }

    [Fact]
    public async Task RegistrationApi_ReportsMixedResultsAndAgreesWithMvcWhileKeepingOwnership()
    {
        var student = await CreateStudentAsync();
        var other = await CreateStudentAsync();
        using var client = await SignInAsync(student);
        using var otherClient = await SignInAsync(other);
        var token = await AuthenticationTests.GetAntiforgeryTokenAsync(client, Catalog);
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var eligible = await OfferingAsync(db, "CSC 150");
        var blocked = await OfferingAsync(db, "CSC 250");
        var ids = new[] { eligible, blocked, eligible, int.MaxValue };
        using var response = await ApiPostAsync(client, RegistrationApi,
            JsonSerializer.Serialize(new { offeringIds = ids }), token);
        var outcomes = await ReadOutcomesAsync(response);
        Assert.Equal(new[] { eligible, blocked, int.MaxValue }, outcomes.Select(o => o.OfferingId));
        Assert.Equal(new[] { true, false, false }, outcomes.Select(o => o.Succeeded));
        Assert.Equal("Pending", outcomes[0].Status);
        Assert.Null(outcomes[1].Status);
        Assert.Contains("Missing completed prerequisites: CSC 150.", outcomes[1].Message);
        Assert.Contains("not found", outcomes[2].Message);
        Assert.Equal("Pending", (await FindCatalogOfferingAsync(client, eligible)).RegistrationStatus);
        Assert.Null((await FindCatalogOfferingAsync(otherClient, eligible)).RegistrationStatus);

        using var mvc = await PostAsync(otherClient, ids.Select(id => id.ToString()), Catalog);
        var html = await ReadRedirectAsync(otherClient, mvc);
        Assert.All(outcomes, outcome => Assert.Contains(outcome.Message, html));
        Assert.Contains("1 succeeded, 2 failed.", html);
        Assert.Contains("academic record shows them as completed", html);
        Assert.DoesNotContain("Registration results", await otherClient.GetStringAsync(Catalog));

        using var repeat = await ApiPostAsync(client, RegistrationApi, $$"""{"offeringIds":[{{eligible}}]}""", token);
        var duplicate = Assert.Single(await ReadOutcomesAsync(repeat));
        Assert.False(duplicate.Succeeded);
        Assert.Contains("already exists", duplicate.Message);
        var rows = await db.Registrations.Where(r => r.StudentId == student.Id || r.StudentId == other.Id).ToListAsync();
        Assert.Equal(new[] { student.Id, other.Id }.Order(), rows.Select(r => r.StudentId).Order());
        Assert.All(rows, row => Assert.Equal(eligible, row.CourseOfferingId));
    }

    [Fact]
    public async Task RegistrationApi_ResubmissionRequiresCurrentVersionAndOwnedRecord()
    {
        var student = await CreateStudentAsync();
        var other = await CreateStudentAsync();
        using var client = await SignInAsync(student);
        using var otherClient = await SignInAsync(other);
        var token = await AuthenticationTests.GetAntiforgeryTokenAsync(client, Catalog);
        var otherToken = await AuthenticationTests.GetAntiforgeryTokenAsync(otherClient, Catalog);
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var eligible = await OfferingAsync(db, "CSC 150");
        await RequestAsync(scope, student, eligible);
        var row = await db.Registrations.SingleAsync(r => r.StudentId == student.Id);
        var previousVersion = row.Version;
        row.Status = RegistrationStatus.Withdrawn;
        await db.SaveChangesAsync();
        var url = $"{RegistrationApi}/{eligible}/resubmit";

        using var missingToken = await ApiPostAsync(client, url, $$"""{"version":{{row.Version}}}""");
        await AssertProblemAsync(missingToken, HttpStatusCode.BadRequest);
        using var missingVersion = await ApiPostAsync(client, url, "{}", token);
        await AssertProblemAsync(missingVersion, HttpStatusCode.BadRequest, validation: true);
        using var invalidId = await ApiPostAsync(client, $"{RegistrationApi}/0/resubmit", """{"version":1}""", token);
        await AssertProblemAsync(invalidId, HttpStatusCode.BadRequest, validation: true);
        using var someoneElses = await ApiPostAsync(otherClient, url, $$"""{"version":{{row.Version}}}""", otherToken);
        Assert.Contains("was not found", Assert.Single(await ReadOutcomesAsync(someoneElses)).Message);
        using var stale = await ApiPostAsync(client, url, $$"""{"version":{{previousVersion}}}""", token);
        Assert.Contains("has changed", Assert.Single(await ReadOutcomesAsync(stale)).Message);
        await db.Entry(row).ReloadAsync();
        Assert.Equal(RegistrationStatus.Withdrawn, row.Status);

        using var current = await ApiPostAsync(client, url, $$"""{"version":{{row.Version}}}""", token);
        var result = Assert.Single(await ReadOutcomesAsync(current));
        Assert.Equal(eligible, result.OfferingId);
        Assert.True(result.Succeeded);
        await db.Entry(row).ReloadAsync();
        Assert.Equal(RegistrationStatus.Pending, row.Status);
    }

    private static async Task<CatalogOfferingResponse> FindCatalogOfferingAsync(HttpClient client, int id)
    {
        var page = await client.GetFromJsonAsync<CatalogResponse>(CatalogApi);
        return Assert.Single(page!.Groups.SelectMany(g => g.Courses), course => course.OfferingId == id);
    }

    private static async Task<HttpResponseMessage> ApiPostAsync(HttpClient client, string path, string body,
        string? token = null, string mediaType = "application/json")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(body, Encoding.UTF8, mediaType)
        };
        if (token is not null)
            request.Headers.Add("RequestVerificationToken", token);
        return await client.SendAsync(request);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, bool validation = false)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        if (validation)
            Assert.NotEmpty(problem.GetProperty("errors").EnumerateObject());
    }

    private static async Task<IReadOnlyList<RegistrationResultResponse>> ReadOutcomesAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Single(body.EnumerateObject());
        foreach (var outcome in body.GetProperty("outcomes").EnumerateArray())
            Assert.Equal(new[] { "message", "offeringId", "status", "succeeded" },
                outcome.EnumerateObject().Select(property => property.Name).Order());
        return body.Deserialize<RegistrationResponse>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!.Outcomes;
    }
}
