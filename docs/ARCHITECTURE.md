# Architecture

StudentCourseRegistration.slnx groups a deployable MVC application and an xUnit project. Only the tests reference the web project.

A browser request passes through Kestrel, HTTPS redirection and endpoint routing. Static assets are mapped from wwwroot. For /, MVC chooses HomeController.Index, resolves Views/Home/Index.cshtml and renders it inside Views/Shared/_Layout.cshtml. The page has no database dependency. Production uses HSTS and a separate error view.

Program.cs registers ApplicationDbContext as a scoped EF Core service using Npgsql. Its configuration is read when the context is requested. The --check-db command creates a scope and issues a read-only query before starting any listener. A missing setting or failed query terminates the command with a failure.

Add view models and services when actual forms or business rules require them. Keep controllers focused on HTTP concerns. Identity and domain persistence remain future work.
