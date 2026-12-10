using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using StudentCourseRegistration.Web.Models;
using StudentCourseRegistration.Web.Services;

namespace StudentCourseRegistration.Tests;

[Collection(PostgresCollection.Name)]
public class CourseCatalogTests(PostgresAuthFixture fixture)
{
    private const string Catalog = "/CourseCatalog";

    [Fact]
    public async Task Browse_GroupsOnlyAvailableOfferingsBySemester()
    {
        var page = await BrowseAsync(new());
        Assert.Equal(new[] { "Spring 2027", "Fall 2027" }, page.Semesters.Select(s => s.Label));
        Assert.Equal(page.Semesters, page.Groups.Select(g => g.Semester));
        Assert.Equal(new[] { 7, 6 }, page.Groups.Select(g => g.Courses.Count));
        var spring = Assert.Single(page.Groups[0].Courses, c => c.Number == "CSC 410");
        var fall = Assert.Single(page.Groups[1].Courses, c => c.Number == "CSC 410");
        Assert.NotEqual(spring.OfferingId, fall.OfferingId);
        Assert.Equal(new[] { "CSC 320", "CSC 350" }, spring.Prerequisites.Select(p => p.Number));
    }

    [Theory]
    [InlineData(" cSc 150 ", "CSC 150")]
    [InlineData("sOfTwArE DeVeLoP", "CSC 410")]
    public async Task Browse_FindsNumbersAndNamesRegardlessOfCase(string search, string courseNumber)
    {
        var page = await BrowseAsync(new() { Search = search });
        Assert.Equal(search.Trim(), page.Query.Search);
        Assert.Equal(2, page.Groups.Count);
        Assert.All(page.Groups, group => Assert.Equal(courseNumber, Assert.Single(group.Courses).Number));
    }

    [Theory]
    [InlineData("number-asc", "Spring 2027", "CSC 150", "MATH 123")]
    [InlineData("number-desc", "Spring 2027", "MATH 123", "CSC 150")]
    [InlineData("name-asc", "Spring 2027", "CSC 410", "CSC 300")]
    [InlineData("name-desc", "Spring 2027", "CSC 300", "CSC 410")]
    [InlineData("semester-asc", "Spring 2027", "CSC 150", "MATH 123")]
    [InlineData("semester-desc", "Fall 2027", "CSC 150", "MATH 123")]
    public async Task Browse_SortsEachGroupAndOrdersSemesters(string sort, string firstTerm, string first, string last)
    {
        var page = await BrowseAsync(new() { Sort = sort });
        Assert.Equal(firstTerm, page.Groups[0].Semester.Label);
        Assert.Equal(first, page.Groups[0].Courses[0].Number);
        Assert.Equal(last, page.Groups[0].Courses[^1].Number);
        foreach (var group in page.Groups)
        {
            string[] orderedNumbers = sort.StartsWith("name-", StringComparison.Ordinal)
                ? ["CSC 410", "MATH 123", "ENGL 101", "CSC 150", "CSC 250", "CSC 320", "CSC 300", "CSC 350"]
                : ["CSC 150", "CSC 250", "CSC 300", "CSC 320", "CSC 350", "CSC 410", "ENGL 101", "MATH 123"];
            var groupNumbers = group.Courses.Select(c => c.Number).ToArray();
            var expected = orderedNumbers.Where(groupNumbers.Contains);
            if (sort is "name-desc" or "number-desc")
                expected = expected.Reverse();
            Assert.Equal(expected, groupNumbers);
        }
    }

    [Theory]
    [InlineData("no matching course")]
    [InlineData("%")]
    [InlineData("_")]
    public async Task Browse_HandlesEmptyResultsAndInvalidOptions(string search)
    {
        var page = await BrowseAsync(new() { Search = search, SemesterId = int.MaxValue, Sort = "invalid" });
        Assert.Empty(page.Groups);
        Assert.Null(page.Query.SemesterId);
        Assert.Equal("number-asc", page.Query.Sort);
        Assert.Equal(2, page.Semesters.Count);
    }

    [Fact]
    public async Task Browse_CombinesSearchSemesterAndSortAndKeepsSelectionsOnDetails()
    {
        var page = await BrowseAsync(new());
        var fall = page.Semesters.Single(s => s.Term == AcademicTerm.Fall);
        using var client = fixture.CreateClient();
        using var login = await AuthenticationTests.SignInAsync(client, PostgresAuthFixture.Student, fixture.StudentPassword);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        using var result = await client.GetAsync($"{Catalog}?search=soFTware&semesterId={fall.Id}&sort=name-desc");
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        var html = await result.Content.ReadAsStringAsync();

        Assert.Contains($"""{fall.Label}</h2>""", html);
        Assert.DoesNotContain("Spring 2027</h2>", html);
        Assert.Contains("""value="soFTware" """.TrimEnd(), html);
        Assert.Matches($"""<option value="{fall.Id}" selected="selected">""", html);
        Assert.Contains("""value="name-desc" selected="selected" """.TrimEnd(), html);
        var rows = Regex.Matches(html, """<th scope="row">([^<]+)</th>""").Select(m => m.Groups[1].Value);
        Assert.Equal(new[] { "CSC 350", "CSC 410" }, rows);

        var link = Regex.Match(html, """href="([^"]+)">Advanced Software Development</a>""");
        Assert.True(link.Success);
        using var detail = await client.GetAsync(WebUtility.HtmlDecode(link.Groups[1].Value));
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var detailHtml = await detail.Content.ReadAsStringAsync();
        Assert.Contains("Design and deliver a database-backed application", detailHtml);
        Assert.Contains("Database Management Systems", detailHtml);
        Assert.Contains("Software Engineering", detailHtml);
        var back = Regex.Match(detailHtml, """href="([^"]+)">Back to course catalog</a>""");
        Assert.True(back.Success);
        var backUrl = WebUtility.HtmlDecode(back.Groups[1].Value);
        Assert.Contains("search=soFTware", backUrl);
        Assert.Contains($"semesterId={fall.Id}", backUrl);
        Assert.Contains("sort=name-desc", backUrl);
    }

    [Fact]
    public async Task Browse_RendersFallbackAndEmptyStateForMalformedQuery()
    {
        using var client = fixture.CreateClient();
        using var login = await AuthenticationTests.SignInAsync(client, PostgresAuthFixture.Student, fixture.StudentPassword);
        using var result = await client.GetAsync($"{Catalog}?search=missing&semesterId=text&sort=invalid");
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        var html = await result.Content.ReadAsStringAsync();
        Assert.Contains("No available courses match your selections.", html);
        Assert.Contains("""value="number-asc" selected="selected" """.TrimEnd(), html);
        using var detail = await client.GetAsync($"{Catalog}/Details/999999");
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
    }

    [Theory]
    [InlineData(Catalog)]
    [InlineData(Catalog + "/Details/1")]
    public async Task Catalog_RequiresStudentRole(string path)
    {
        using var anonymous = fixture.CreateClient();
        using var challenge = await anonymous.GetAsync(path);
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        Assert.Equal("/Account/Login", challenge.Headers.Location?.AbsolutePath);

        using var admin = fixture.CreateClient();
        using var login = await AuthenticationTests.SignInAsync(admin, PostgresAuthFixture.Administrator, fixture.AdministratorPassword);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        using var denied = await admin.GetAsync(path);
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        var deniedUrl = Assert.IsType<Uri>(denied.Headers.Location);
        Assert.Equal("/Account/AccessDenied", deniedUrl.AbsolutePath);
        using var denialPage = await admin.GetAsync(deniedUrl);
        Assert.Equal(HttpStatusCode.Forbidden, denialPage.StatusCode);
    }

    private async Task<CatalogViewModel> BrowseAsync(CatalogQuery query)
    {
        await using var scope = fixture.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ICourseCatalog>().BrowseAsync(query, CancellationToken.None);
    }
}
