// Application entry point for the web host and local database commands.
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentCourseRegistration.Web.Data;
using StudentCourseRegistration.Web.Models;
using StudentCourseRegistration.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// Validate unsafe MVC and API requests centrally. Session-backed TempData holds full batch feedback across redirects.
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))
    .AddSessionStateTempDataProvider()
    .AddJsonOptions(options => options.AllowInputFormatterExceptionMessages = false);
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
});
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    // Razor forms send a field; Fetch carries that request token in this header.
    options.HeaderName = "RequestVerificationToken";
});
builder.Services.AddProblemDetails();
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("Registration")
        ?? throw new InvalidOperationException("Set ConnectionStrings__Registration before using the database.");
    options.UseNpgsql(connectionString);
});
builder.Services.AddIdentity<ApplicationUser, IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});
builder.Services.AddAuthorization();
// Request-scoped services share one DbContext. Tests can replace the clock to freeze catalog availability.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ICourseCatalog, CourseCatalog>();
builder.Services.AddScoped<RegistrationService>();
builder.Services.AddScoped<RegistrationDashboard>();

var app = builder.Build();

if (args.Contains("--check-db"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var database = await db.Database.SqlQuery<string>($"SELECT current_database() AS \"Value\"").SingleAsync();
    Console.WriteLine($"Connected to PostgreSQL database '{database}'.");
    return;
}

if (args.Contains("--seed-demo"))
{
    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("Demo data can only be seeded in Development.");
    }

    await using var scope = app.Services.CreateAsyncScope();
    await DemoAccountSeeder.SeedAsync(scope.ServiceProvider, app.Configuration);
    Console.WriteLine("Development demo accounts, roles and academic records are ready.");
    return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// API clients receive problem responses; personal catalog and registration responses are never cached.
app.UseWhen(context => context.Request.Path.StartsWithSegments("/api"), api =>
{
    api.UseExceptionHandler(new ExceptionHandlerOptions
    {
        StatusCodeSelector = error => error is BadHttpRequestException badRequest
            ? badRequest.StatusCode : StatusCodes.Status500InternalServerError,
        ExceptionHandler = context => Results.Problem(statusCode: context.Response.StatusCode).ExecuteAsync(context)
    });
    api.UseStatusCodePages();
    api.Use(async (context, next) =>
    {
        context.Response.Headers.CacheControl = "no-store";
        await next(context);
    });
});
app.UseHttpsRedirection();
app.UseRouting();
// Route selection exposes endpoint metadata; authentication must establish the user before authorization runs.
app.UseAuthentication();
app.UseAuthorization();
app.UseSession();
app.MapStaticAssets();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

// WebApplicationFactory uses this entry point to start the real MVC pipeline in tests.
public partial class Program { }
