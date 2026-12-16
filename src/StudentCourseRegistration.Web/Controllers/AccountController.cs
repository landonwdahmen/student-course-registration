using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentCourseRegistration.Web.Models;

namespace StudentCourseRegistration.Web.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
/// <summary>Uses Identity to establish and end the session and sends signed-in users to their role's dashboard.</summary>
public class AccountController(SignInManager<ApplicationUser> signInManager) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToDashboard();
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToDashboard();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await signInManager.PasswordSignInAsync(
            model.UserName.Trim(), model.Password, isPersistent: false, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "Sign-in failed. Check your username and password and try again.");
            return View(model);
        }

        HttpContext.Session.Clear();
        return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl!) : RedirectToDashboard();
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        HttpContext.Session.Clear();
        await signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    private RedirectToActionResult RedirectToDashboard()
    {
        if (User.IsInRole(RoleNames.Administrator))
        {
            return RedirectToAction("Index", "AdministratorDashboard");
        }

        return User.IsInRole(RoleNames.Student)
            ? RedirectToAction("Index", "StudentDashboard")
            : RedirectToAction(nameof(AccessDenied));
    }
}
