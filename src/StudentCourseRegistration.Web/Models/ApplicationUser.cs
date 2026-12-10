using Microsoft.AspNetCore.Identity;

namespace StudentCourseRegistration.Web.Models;

public class ApplicationUser : IdentityUser
{
    public Student? Student { get; set; }
}
