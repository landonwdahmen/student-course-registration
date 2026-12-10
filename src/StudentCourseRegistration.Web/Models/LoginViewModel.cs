using System.ComponentModel.DataAnnotations;

namespace StudentCourseRegistration.Web.Models;

public class LoginViewModel
{
    [Required]
    [StringLength(256)]
    [Display(Name = "Username")]
    public string UserName { get; set; } = "";

    [Required]
    [StringLength(256)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}
