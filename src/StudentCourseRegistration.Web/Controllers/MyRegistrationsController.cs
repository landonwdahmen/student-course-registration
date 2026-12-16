using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentCourseRegistration.Web.Models;
using StudentCourseRegistration.Web.Services;

namespace StudentCourseRegistration.Web.Controllers;

/// <summary>Shows a student's own registrations and handles versioned drop and withdrawal forms.</summary>
[Authorize(Roles = RoleNames.Student)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class MyRegistrationsController(RegistrationService registrations, UserManager<ApplicationUser> users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (TempData["RegistrationFeedback"] is string feedback)
            ViewData["RegistrationFeedback"] = JsonSerializer.Deserialize<RegistrationSubmission>(feedback);
        return View(await registrations.ListForStudentAsync(users.GetUserId(User), cancellationToken));
    }

    [HttpPost]
    public Task<IActionResult> Drop([FromForm] List<string> selections, CancellationToken cancellationToken)
        => ManageAsync(selections, drop: true, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Withdraw([FromForm] List<string> selections, CancellationToken cancellationToken)
        => ManageAsync(selections, drop: false, cancellationToken);

    private async Task<IActionResult> ManageAsync(List<string> selections, bool drop, CancellationToken cancellationToken)
    {
        var result = ModelState.IsValid
            ? await registrations.ManageAsync(users.GetUserId(User), selections, drop, cancellationToken)
            : new RegistrationSubmission("The selection was invalid. Review your registrations and try again.", []);
        TempData["RegistrationFeedback"] = JsonSerializer.Serialize(result);
        return RedirectToAction(nameof(Index));
    }
}
