using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentCourseRegistration.Web.Models;
using StudentCourseRegistration.Web.Services;

namespace StudentCourseRegistration.Web.Controllers;

/// <summary>Lets administrators review prerequisite evidence and make versioned decisions on pending requests.</summary>
[Authorize(Roles = RoleNames.Administrator)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class RegistrationRequestsController(RegistrationService registrations, UserManager<ApplicationUser> users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? status, int? semesterId, CancellationToken cancellationToken)
    {
        RegistrationStatus? filter = RegistrationStatus.Pending;
        if (string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
            filter = null;
        else if (Enum.TryParse<RegistrationStatus>(status, true, out var parsed) && Enum.IsDefined(parsed))
            filter = parsed;
        return View(await registrations.ListRequestsAsync(filter, semesterId, cancellationToken));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var review = await registrations.ReviewAsync(id, cancellationToken);
        return review is null ? NotFound() : View(review);
    }

    [HttpPost]
    public Task<IActionResult> Approve([FromForm] RegistrationChange change, CancellationToken cancellationToken)
        => DecideAsync(change, approve: true, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Deny([FromForm] RegistrationChange change, CancellationToken cancellationToken)
        => DecideAsync(change, approve: false, cancellationToken);

    private async Task<IActionResult> DecideAsync(RegistrationChange change, bool approve, CancellationToken cancellationToken)
    {
        var result = ModelState.IsValid && change.Version.HasValue
            ? await registrations.DecideAsync(users.GetUserId(User), change, approve, cancellationToken)
            : new RegistrationOutcome(change.Id, "The decision form was invalid. Review the current request before trying again.");
        TempData["DecisionFeedback"] = result.Message;
        TempData["DecisionSucceeded"] = result.Succeeded;
        return RedirectToAction(nameof(Details), new { id = change.Id });
    }
}
