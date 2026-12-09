# Student Course Registration

A traditional ASP.NET Core MVC application for student registration and administrator review. M1 provides a preview page, PostgreSQL infrastructure, an EF Core connectivity check and an HTTP smoke test. All [functional requirements](docs/REQUIREMENTS.md) remain pending.

## Local setup in PowerShell

Use .NET SDK 10.0.404 or a later 10.0.4xx patch, a trusted ASP.NET Core HTTPS development certificate, and Docker Desktop with Linux containers and Compose. The first restore and any missing image require network access.

```powershell
Set-Location C:\Dev\Projects\student-course-registration
dotnet --version
dotnet dev-certs https --check --trust
dotnet tool restore
dotnet ef --version
dotnet restore StudentCourseRegistration.slnx
dotnet build StudentCourseRegistration.slnx --no-restore
dotnet test StudentCourseRegistration.slnx --no-build
```

In a dedicated PowerShell session, run the following from the repository root. The script creates an ignored .env with a random password if absent and sets process environment variables for Compose and the application. Run it again in each new session. If script execution is disabled, inspect the script and use Set-ExecutionPolicy -Scope Process -ExecutionPolicy RemoteSigned for the dedicated session. Keep the file with the existing data volume. Never share it or print the resolved Compose configuration.

```powershell
.\scripts\Set-LocalDatabase.ps1
docker compose ps -a
Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Where-Object LocalPort -In 5435,5183,7183
```

Before the first start, confirm the ports and resource names in [compose.yaml](compose.yaml) are free. On later runs, port 5435 may already belong to this service. See the [PostgreSQL patch recommendation](docs/DECISIONS.md).

```powershell
docker compose up -d --wait postgres
docker compose ps
dotnet run --project src/StudentCourseRegistration.Web --no-build -- --check-db
dotnet run --project src/StudentCourseRegistration.Web --no-build --launch-profile https
```

Open [the preview](https://localhost:7183/). Stop the app with Ctrl+C. To pause this database while keeping its data, run `docker compose stop postgres`. Close the dedicated shell to discard its environment variables.

For more detail see [testing](docs/TESTING.md), [architecture](docs/ARCHITECTURE.md), [database](docs/DATABASE.md), [milestones](docs/MILESTONES.md), [learning notes](docs/LEARNING.md) and [demo plan](docs/DEMO.md).
