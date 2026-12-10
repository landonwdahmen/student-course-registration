using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentCourseRegistration.Web.Models;
using StudentCourseRegistration.Web.Services;

namespace StudentCourseRegistration.Web.Controllers;

[Authorize(Roles = RoleNames.Student)]
public class CourseCatalogController(ICourseCatalog catalog, RegistrationService registration,
    UserManager<ApplicationUser> userManager) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] CatalogQuery query, CancellationToken cancellationToken)
    {
        var page = await catalog.BrowseAsync(query, cancellationToken);
        var options = await registration.GetOptionsAsync(userManager.GetUserId(User),
            page.Groups.SelectMany(g => g.Courses).ToList(), cancellationToken);
        if (TempData["RegistrationFeedback"] is string feedback)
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
        TempData["RegistrationFeedback"] = JsonSerializer.Serialize(submission);
        return RedirectToAction(nameof(Index), new
        {
            search = input.Query.Search is { Length: <= 120 } ? input.Query.Search : null,
            semesterId = input.Query.SemesterId,
            sort = input.Query.Sort is { Length: <= 20 } ? input.Query.Sort : null
        });
    }
}
