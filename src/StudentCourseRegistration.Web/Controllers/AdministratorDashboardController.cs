using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Web.Controllers;

[Authorize(Roles = RoleNames.Administrator)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdministratorDashboardController : Controller
{
    [HttpGet]
    public IActionResult Index() => View();
}
