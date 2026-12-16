using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Web.Controllers;

/// <summary>Serves the public landing page and the general MVC error view.</summary>
public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
