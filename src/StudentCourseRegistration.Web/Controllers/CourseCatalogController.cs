using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentCourseRegistration.Web.Models;
using StudentCourseRegistration.Web.Services;

namespace StudentCourseRegistration.Web.Controllers;

/// <summary>Renders the catalog and accepts standard forms so registration works without JavaScript.</summary>
[Authorize(Roles = RoleNames.Student)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CourseCatalogController(ICourseCatalog catalog, RegistrationService registration,
    UserManager<ApplicationUser> userManager) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] CatalogQuery query, CancellationToken cancellationToken)
    {
        var page = await catalog.BrowseAsync(query, cancellationToken);
        var options = await registration.GetOptionsAsync(userManager.GetUserId(User),
            page.Groups.SelectMany(g => g.Courses).ToList(), cancellationToken);
        if (TempData["CatalogFeedback"] is string feedback)
            ViewData["RegistrationFeedback"] = JsonSerializer.Deserialize<RegistrationSubmission>(feedback);
        return View(page with { Registration = options });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, [FromQuery] CatalogQuery query, CancellationToken cancellationToken)
    {
        var details = await catalog.FindAsync(id, cancellationToken);
        if (details is null)
            return NotFound();
        var options = await registration.GetOptionsAsync(userManager.GetUserId(User), [details.Course], cancellationToken);
        return View(new CatalogDetailsViewModel(query, details, options));
    }

    [HttpPost]
    public async Task<IActionResult> RequestRegistration([FromForm] RegistrationInput input,
        CancellationToken cancellationToken)
    {
        var submission = ModelState.IsValid
            ? await registration.RequestAsync(userManager.GetUserId(User), input.OfferingIds, cancellationToken)
            : new RegistrationSubmission("The course selection was invalid. Refresh the catalog and try again.", []);
        return CatalogWithFeedback(input.Query, submission);
    }

    [HttpPost]
    public async Task<IActionResult> Resubmit([FromForm] RegistrationChange change, [FromForm] RegistrationInput input,
        CancellationToken cancellationToken)
    {
        var submission = ModelState.IsValid && change.Version.HasValue
            ? new RegistrationSubmission(null, [await registration.ResubmitAsync(userManager.GetUserId(User),
                change.Id, change.Version, cancellationToken)])
            : new RegistrationSubmission("The registration selection was invalid. Refresh the catalog and try again.", []);
        return CatalogWithFeedback(input.Query, submission);
    }

    private IActionResult CatalogWithFeedback(CatalogQuery query, RegistrationSubmission submission)
    {
        // Redirect to a GET so refreshing the browser cannot repeat the registration POST.
        TempData["CatalogFeedback"] = JsonSerializer.Serialize(submission);
        return RedirectToAction(nameof(Index), new
        {
            search = query.Search is { Length: <= 120 } ? query.Search : null,
            semesterId = query.SemesterId,
            sort = query.Sort is { Length: <= 20 } ? query.Sort : null
        });
    }
}
