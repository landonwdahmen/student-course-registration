# Architecture

StudentCourseRegistration.slnx groups a deployable MVC application and an xUnit project. Only the tests reference the web project.

A browser request passes through Kestrel, HTTPS redirection and endpoint routing. Static assets are mapped from wwwroot. For /, MVC chooses HomeController.Index, resolves Views/Home/Index.cshtml and renders it inside Views/Shared/_Layout.cshtml. The page has no database dependency. Production uses HSTS and a separate error view.

Program.cs registers ApplicationDbContext as a scoped Identity context using EF Core and Npgsql. Its connection configuration is read when the context is requested. The --check-db command issues a read-only query before starting any listener. The --seed-demo command uses Identity managers to create fictional accounts and roles in a database transaction in Development.

AccountController handles the shared login form and signs users in and out through Identity. MVC validates antiforgery tokens on unsafe requests. Authentication middleware reads the secure Identity cookie, and authorization middleware enforces the Student and Administrator role requirements on each dashboard controller. The login action accepts local return URLs and uses the role dashboard otherwise. Domain persistence remains future work.
