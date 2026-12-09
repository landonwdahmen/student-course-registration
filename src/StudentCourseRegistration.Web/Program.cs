using Microsoft.EntityFrameworkCore;
using StudentCourseRegistration.Web.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("Registration")
        ?? throw new InvalidOperationException("Set ConnectionStrings__Registration before using the database.");
    options.UseNpgsql(connectionString);
});

var app = builder.Build();

if (args.Contains("--check-db"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var database = await db.Database.SqlQuery<string>($"SELECT current_database() AS \"Value\"").SingleAsync();
    Console.WriteLine($"Connected to PostgreSQL database '{database}'.");
    return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.MapStaticAssets();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

// WebApplicationFactory uses this entry point to start the real MVC pipeline in tests.
public partial class Program { }
