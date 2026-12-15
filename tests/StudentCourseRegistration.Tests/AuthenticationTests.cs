using System.Net;
using System.Text.RegularExpressions;

namespace StudentCourseRegistration.Tests;

[Collection(PostgresCollection.Name)]
public class AuthenticationTests(PostgresAuthFixture fixture)
{
    private const string Login = "/Account/Login";
    private const string Logout = "/Account/Logout";
    private const string StudentDashboard = "/StudentDashboard";
    private const string AdministratorDashboard = "/AdministratorDashboard";
    private const string InvalidLogin = "Sign-in failed. Check your username and password and try again.";

    [Theory]
    [InlineData(PostgresAuthFixture.Student, StudentDashboard, "Student dashboard")]
    [InlineData(PostgresAuthFixture.Administrator, AdministratorDashboard, "Administrator dashboard")]
    public async Task ValidLogin_IssuesSecureCookieAndOpensRoleDashboard(string username, string dashboard, string title)
    {
        using var client = fixture.CreateClient();
        var password = username == PostgresAuthFixture.Student ? fixture.StudentPassword : fixture.AdministratorPassword;
        using var login = await SignInAsync(client, username, password);

        AssertRedirect(login, dashboard);
        Assert.Contains(login.Headers.GetValues("Set-Cookie"), cookie =>
            cookie.StartsWith(".AspNetCore.Identity.Application=", StringComparison.Ordinal)
            && cookie.Contains("; secure", StringComparison.OrdinalIgnoreCase)
            && cookie.Contains("; httponly", StringComparison.OrdinalIgnoreCase));

        using var page = await client.GetAsync(dashboard);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync();
        Assert.Contains($"<h1>{title}</h1>", html);
        Assert.Contains(username, html);
        Assert.Contains("Sign out", html);
    }

    [Theory]
    [InlineData(PostgresAuthFixture.Student)]
    [InlineData("missing-user")]
    public async Task InvalidCredentials_ShowSameMessageAndKeepSessionAnonymous(string username)
    {
        using var client = fixture.CreateClient();
        using var response = await SignInAsync(client, username, Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(InvalidLogin, await response.Content.ReadAsStringAsync());
        using var dashboard = await client.GetAsync(StudentDashboard);
        AssertLoginChallenge(dashboard, StudentDashboard);
    }

    [Fact]
    public async Task BlankCredentials_ShowFieldValidation()
    {
        using var client = fixture.CreateClient();
        using var response = await SignInAsync(client, "", "");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("The Username field is required.", html);
        Assert.Contains("The Password field is required.", html);
    }

    [Theory]
    [InlineData(StudentDashboard)]
    [InlineData(AdministratorDashboard)]
    public async Task AnonymousRequest_ChallengesWithLocalReturnUrl(string path)
    {
        using var client = fixture.CreateClient();
        using var response = await client.GetAsync(path);
        AssertLoginChallenge(response, path);
    }

    [Theory]
    [InlineData(PostgresAuthFixture.Student, AdministratorDashboard)]
    [InlineData(PostgresAuthFixture.Administrator, StudentDashboard)]
    public async Task WrongRole_IsDeniedOnDirectRequest(string username, string path)
    {
        using var client = fixture.CreateClient();
        var password = username == PostgresAuthFixture.Student ? fixture.StudentPassword : fixture.AdministratorPassword;
        using var login = await SignInAsync(client, username, password);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);

        using var forbidden = await client.GetAsync(path);
        var deniedUrl = Assert.IsType<Uri>(forbidden.Headers.Location);
        Assert.Equal(HttpStatusCode.Redirect, forbidden.StatusCode);
        Assert.Equal("/Account/AccessDenied", deniedUrl.AbsolutePath);
        using var denied = await client.GetAsync(deniedUrl);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Contains("<h1>Access denied</h1>", await denied.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("https://example.invalid/", StudentDashboard)]
    [InlineData("//example.invalid/", StudentDashboard)]
    [InlineData("/StudentDashboard?source=login", "/StudentDashboard?source=login")]
    public async Task ReturnUrl_OnlyRedirectsToLocalPaths(string returnUrl, string expected)
    {
        using var client = fixture.CreateClient();
        using var response = await SignInAsync(client, PostgresAuthFixture.Student, fixture.StudentPassword, returnUrl);
        AssertRedirect(response, expected);
    }

    [Fact]
    public async Task Logout_WithTokenClearsSession()
    {
        using var client = fixture.CreateClient();
        using var login = await SignInAsync(client, PostgresAuthFixture.Student, fixture.StudentPassword);
        AssertRedirect(login, StudentDashboard);

        var token = await GetAntiforgeryTokenAsync(client, StudentDashboard);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token });
        using var logout = await client.PostAsync(Logout, form);
        AssertRedirect(logout, "/");
        using var dashboard = await client.GetAsync(StudentDashboard);
        AssertLoginChallenge(dashboard, StudentDashboard);
    }

    [Fact]
    public async Task Login_WithoutTokenIsRejected()
    {
        using var client = fixture.CreateClient();
        using var page = await client.GetAsync(Login);
        Assert.Contains(page.Headers.GetValues("Set-Cookie"), cookie =>
            cookie.StartsWith(".AspNetCore.Antiforgery.", StringComparison.Ordinal)
            && cookie.Contains("; secure", StringComparison.OrdinalIgnoreCase)
            && cookie.Contains("; httponly", StringComparison.OrdinalIgnoreCase));
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["UserName"] = PostgresAuthFixture.Student,
            ["Password"] = fixture.StudentPassword
        });
        using var response = await client.PostAsync(Login, form);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var dashboard = await client.GetAsync(StudentDashboard);
        AssertLoginChallenge(dashboard, StudentDashboard);
    }

    [Fact]
    public async Task Logout_WithoutTokenOrUsingGetKeepsSession()
    {
        using var client = fixture.CreateClient();
        using var login = await SignInAsync(client, PostgresAuthFixture.Student, fixture.StudentPassword);
        AssertRedirect(login, StudentDashboard);

        using var get = await client.GetAsync(Logout);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        using var form = new FormUrlEncodedContent([]);
        using var post = await client.PostAsync(Logout, form);
        Assert.Equal(HttpStatusCode.BadRequest, post.StatusCode);
        using var dashboard = await client.GetAsync(StudentDashboard);
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
    }

    internal static async Task<HttpResponseMessage> SignInAsync(
        HttpClient client, string username, string password, string? returnUrl = null)
    {
        var token = await GetAntiforgeryTokenAsync(client, Login);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["UserName"] = username,
            ["Password"] = password,
            ["ReturnUrl"] = returnUrl ?? "",
            ["__RequestVerificationToken"] = token
        });
        return await client.PostAsync(Login, form);
    }

    internal static async Task<string> GetAntiforgeryTokenAsync(HttpClient client, string path)
    {
        using var page = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync();
        var input = Regex.Match(html, """<input name="__RequestVerificationToken"[^>]*\bvalue="([^"]+)""");
        Assert.True(input.Success, $"Expected an antiforgery token at {path}.");
        return WebUtility.HtmlDecode(input.Groups[1].Value);
    }

    private static void AssertRedirect(HttpResponseMessage response, string expected)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(expected, response.Headers.Location?.OriginalString);
    }

    private static void AssertLoginChallenge(HttpResponseMessage response, string returnUrl)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = Assert.IsType<Uri>(response.Headers.Location);
        Assert.Equal(Login, location.AbsolutePath);
        Assert.Equal($"?ReturnUrl={returnUrl}", Uri.UnescapeDataString(location.Query));
    }
}
