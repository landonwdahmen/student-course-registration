using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCourseRegistration.Web.Models;
using StudentCourseRegistration.Web.Services;

namespace StudentCourseRegistration.Web.Controllers;

[Authorize(Roles = RoleNames.Administrator)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdministratorDashboardController(RegistrationDashboard dashboard) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
        => View(await dashboard.ForAdministratorAsync(cancellationToken));
}
