using Microsoft.EntityFrameworkCore;

namespace StudentCourseRegistration.Web.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
}
