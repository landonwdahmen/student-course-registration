# Architecture

StudentCourseRegistration.slnx groups a deployable MVC application and an xUnit project. Only the tests reference the web project.

A browser request passes through Kestrel, HTTPS redirection and endpoint routing. Static assets are mapped from wwwroot. For /, MVC chooses HomeController.Index, resolves Views/Home/Index.cshtml and renders it inside Views/Shared/_Layout.cshtml. The page has no database dependency. Production uses HSTS and a separate error view.

Program.cs registers ApplicationDbContext as a scoped Identity and academic context using EF Core and Npgsql. Its connection configuration is read when the context is requested. The --check-db command issues a read-only query before starting any listener. In Development, --seed-demo uses Identity managers and EF Core to initialize fictional accounts, roles and academic data in one transaction.

AccountController handles the shared login form and signs users in and out through Identity. MVC validates antiforgery tokens on unsafe requests. Authentication middleware reads the secure Identity cookie, and authorization middleware enforces the role requirements on the dashboards and course catalog. The login action accepts local return URLs and uses the role dashboard otherwise.

CourseCatalogController handles student-only MVC requests for browsing, details and registration. The scoped ICourseCatalog service queries PostgreSQL using no-tracking projections. Browse loads semester options and filtered, ordered rows with prerequisites. Details uses the offering ID to show the course description, offering dates and prerequisite names. The controller also asks RegistrationService for the signed-in student's eligibility and existing status for the displayed offerings.

The registration POST binds a typed form with offering IDs and catalog filters. The controller reads the user ID from the Identity principal and passes it to RegistrationService, which resolves ownership, rechecks availability and prerequisites, and persists eligible requests. Cookie-backed TempData carries the per-offering feedback through the redirect to the filtered catalog. JavaScript updates the selection count, and the form and its validation work without it.
