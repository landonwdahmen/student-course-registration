using Microsoft.AspNetCore.Identity;

namespace StudentCourseRegistration.Web.Models;

/// <summary>Uses the ASP.NET Core Identity account model for authentication and role membership.</summary>
public class ApplicationUser : IdentityUser
{
    public Student? Student { get; set; }
}
