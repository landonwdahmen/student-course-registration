# Student Course Registration

A .NET 10 ASP.NET Core MVC application for student registration and administrator review. Students browse courses, request registration and manage enrollment. Administrators review prerequisites and approve or deny requests. ASP.NET Core Identity handles sign-in and PostgreSQL stores academic and registration records. See the [requirements and verification matrix](docs/REQUIREMENTS.md) and [Version 1.0 release notes](docs/RELEASE-NOTES.md).

The Version 2.0 work in M7 adds a same-origin JSON API, an asynchronous catalog and data-derived dashboards. [API contract](docs/API.md) · [Technical comparisons](docs/TECHNICAL-COMPARISONS.md)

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
```

In a dedicated PowerShell session, run the following from the repository root. The script creates an ignored .env with a random password if absent and sets process environment variables for Compose and the application. Run it again in each new session. If script execution is disabled, inspect the script and use Set-ExecutionPolicy -Scope Process -ExecutionPolicy RemoteSigned for the dedicated session. Keep the file with the existing data volume. Never share it or print the resolved Compose configuration.

```powershell
.\scripts\Set-LocalDatabase.ps1
docker compose ps -a
Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Where-Object LocalPort -In 5435,5183,7183
```

Before the first start, confirm the ports and resource names in [compose.yaml](compose.yaml) are free. On later runs, port 5435 may already belong to this service.

```powershell
docker compose up -d --wait postgres
docker compose ps
dotnet run --project src/StudentCourseRegistration.Web --no-build -- --check-db
dotnet ef database update --project src/StudentCourseRegistration.Web --no-build
.\scripts\Initialize-DemoAccounts.ps1
dotnet test StudentCourseRegistration.slnx --no-build
dotnet run --project src/StudentCourseRegistration.Web --no-build --launch-profile https
```

On a fresh setup, the development seed script generates a different password for each fictional account and stores it in the ignored `.local/demo-accounts.json` file. Open it locally with `notepad.exe .\.local\demo-accounts.json` and use the value for `student1`, `student2`, `student3`, `student4` or `admin`. For custom passwords on a fresh database, privately create the same JSON file with those five keys and your chosen Identity-compliant values before seeding. Keep the file with the database volume. Rerunning the script verifies existing passwords, fills in missing role memberships and seeds missing academic records. Keep the file private and avoid printing it. The full suite creates and cleans up its own temporary database.

Open the sign-in page and select **Course catalog** as a student. Request one course from its details page or select several offerings and choose **Request selected courses**. Open **My Registrations** to see enrollment and to drop courses or withdraw requests. As an administrator, open **Registration requests** to review and decide individual requests. For state-changing rehearsals, stop the development app with Ctrl+C and use the [isolated rehearsal script](docs/DEMO.md). To pause PostgreSQL while keeping its data, run `docker compose stop postgres`. Close the dedicated shell to discard its environment variables. [Sign in locally](https://localhost:7183/Account/Login)

For more detail see [testing](docs/TESTING.md), [architecture](docs/ARCHITECTURE.md), [database](docs/DATABASE.md), [milestones](docs/MILESTONES.md), [learning notes](docs/LEARNING.md) and [demo plan](docs/DEMO.md).
