using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Web.Controllers;

[Authorize(Roles = RoleNames.Student)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class StudentDashboardController : Controller
{
    [HttpGet]
    public IActionResult Index() => View();
}
