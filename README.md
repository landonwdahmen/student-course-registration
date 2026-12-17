# Student Course Registration

[![Build and test](https://github.com/landonwdahmen/student-course-registration/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/landonwdahmen/student-course-registration/actions/workflows/ci.yml)

A .NET 10 ASP.NET Core MVC application for student registration and administrator review. Students browse courses, request registration and manage enrollment. Administrators review prerequisites and approve or deny requests. ASP.NET Core Identity handles sign-in and PostgreSQL stores academic and registration records. See the [requirements and verification matrix](docs/REQUIREMENTS.md) and [release notes](docs/RELEASE-NOTES.md).

Version 2.0 was accepted on December 16, 2026, for local demonstration and independent technical review. All 16 original requirements remain satisfied, and all 91 automated tests passed in both Debug and Release. Version 2.0 adds a same-origin JSON API, an asynchronous catalog and database-backed dashboards. [API contract](docs/API.md) · [Technical comparisons](docs/TECHNICAL-COMPARISONS.md)

## Local setup in PowerShell

Use .NET SDK 10.0.404 or a later 10.0.4xx patch, PowerShell, and Docker Desktop running Linux containers with Compose. The first restore and any missing image require network access. To install from a source ZIP on Windows, choose **Extract All** and open the extracted folder that contains `StudentCourseRegistration.slnx`, `compose.yaml` and `scripts`. This folder is the repository root. In File Explorer, select the address bar, type `powershell` and press Enter to open a shell there. Paths containing spaces are supported. If changing directories in an existing shell, use `Set-Location -LiteralPath 'your extracted folder path'`.

```powershell
dotnet --version
dotnet dev-certs https --trust
dotnet dev-certs https --check --trust
dotnet tool restore
dotnet ef --version
dotnet restore StudentCourseRegistration.slnx
dotnet build StudentCourseRegistration.slnx --no-restore
```

The first certificate command creates or locates the ASP.NET Core development certificate and trusts it for the current Windows user. Windows may show a confirmation dialog. Confirm the localhost development certificate to continue. The second command verifies that a valid, trusted certificate is available for the HTTPS launch profile.

Run the following from the repository root. The script creates an ignored `.env` with a random password if absent and sets process environment variables for Compose and the application. Run it again in each new session. If script execution is disabled, inspect the scripts and use `Set-ExecutionPolicy -Scope Process -ExecutionPolicy RemoteSigned` in the dedicated session. If Windows marks the downloaded archive as Internet-origin, verify its source, use **Properties → Unblock** on the ZIP, and extract it again. Keep the local files with the existing data volume and out of shared archives.

```powershell
.\scripts\Set-LocalDatabase.ps1
docker compose ps -a
Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Where-Object LocalPort -In 5435,5183,7183
```

Before first startup, confirm that port 5435 and the container, network and volume names in [compose.yaml](compose.yaml) are available or already belong to this project. The project uses the fixed Compose name `student-registration` across checkout locations. Ports 5183 and 7183 are for the web app.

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

The fictional students start with different course completions dated before Spring 2027. Those records explain why some accounts can request advanced courses immediately. See the [demo account reference](docs/DEMO.md#fictional-demo-accounts).

Open the sign-in page and select **Course catalog** as a student. Request one course from its details page or select several offerings and choose **Request selected courses**. Open **My Registrations** to see enrollment and to drop courses or withdraw requests. As an administrator, open **Registration requests** to review and decide individual requests. For state-changing rehearsals, stop the development app with Ctrl+C and use the [isolated rehearsal script](docs/DEMO.md). To pause PostgreSQL while keeping its data, run `docker compose stop postgres`. Close the dedicated shell to discard its environment variables. [Sign in locally](https://localhost:7183/Account/Login)

For more detail see [testing](docs/TESTING.md), [architecture](docs/ARCHITECTURE.md), [database](docs/DATABASE.md), [milestones](docs/MILESTONES.md), [learning notes](docs/LEARNING.md) and [demo plan](docs/DEMO.md).
