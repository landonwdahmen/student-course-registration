# Verification

Run commands from the repository root in PowerShell. See the [setup guide](../README.md) for prerequisites.

## Automated

```powershell
dotnet tool restore
dotnet ef --version
dotnet restore StudentCourseRegistration.slnx -p:NuGetAuditMode=all
dotnet package list --vulnerable --include-transitive --no-restore
dotnet build StudentCourseRegistration.slnx --no-restore
dotnet test StudentCourseRegistration.slnx --no-build
```

HomePageTests exercises the MVC pipeline in memory with redirects disabled. It checks for HTTP 200, HTML, the shared page title and the preview text. No Docker, real TLS or browser is involved.

## Local diagnostics

```powershell
.\scripts\Set-LocalDatabase.ps1
docker compose up -d --wait postgres
docker compose ps
docker compose exec -T postgres psql -U registration -d student_registration -c 'SELECT current_database(), current_user, version();'
dotnet run --project src/StudentCourseRegistration.Web --no-build -- --check-db
dotnet run --project src/StudentCourseRegistration.Web --no-build --launch-profile https
```

Leave the app running. In a second PowerShell window, verify the redirect and every linked asset without disabling certificate checks.

```powershell
curl.exe -sSI http://localhost:5183/
$base = 'https://localhost:7183'
$page = Invoke-WebRequest "$base/" -UseBasicParsing
$page.StatusCode
$page.Content.Contains('Development preview')
[regex]::Matches($page.Content, '(?:href|src)="([^"]+)"') | ForEach-Object {
    $path = $_.Groups[1].Value
    if ($path -notmatch '^/[^/]') { throw "Unexpected asset path $path" }
    $asset = Invoke-WebRequest "$base$path" -UseBasicParsing
    "$($asset.StatusCode) $path"
}
```

Open https://localhost:7183/ and check the heading, illustration, preview message and local date. Stop Kestrel with Ctrl+C. The database check should report student_registration and exit without opening a web port.

## Evidence from December 9, 2026

- Both net10.0 projects restored using the default sources after recovery. Debug build passed with 0 warnings and 0 errors. xUnit passed 1 of 1 with no skips.
- Local dotnet-ef 10.0.16 reported ApplicationDbContext, the Npgsql provider, student_registration and tcp://127.0.0.1:5435. The application query returned student_registration. PostgreSQL 16.15 was healthy and the public schema had zero tables.
- Kestrel returned HTTP 307 from port 5183 to HTTPS on 7183. The trusted HTTPS request returned 200. All five distinct linked assets returned 200. Browser inspection confirmed the heading, campus graphic, styling, preview notice and JavaScript date.
- The existing four containers kept their IDs and stopped states. The project uses student-registration_default and student-registration-postgres-data. Git ignored .env and generated files. A scan of Git candidates found zero matches for the generated password.
- Initial NuGet transfers timed out or ended early. Retried through NuGet's CDN and the Microsoft public feed, resumed interrupted files, verified recovered packages and repeated restore with default sources. A first build exposed MSB3277. Pinning EF Relational in the web project resolved it.
- Restore with NuGetAuditMode=all produced no advisory warnings. The direct and transitive package audit reported no vulnerable packages in either project. A separate comparison of all resolved packages plus dotnet-ef against the December 9 NuGet vulnerability data found 0 affected versions across 72 distinct package/version pairs. This does not cover the container image. See [PostgreSQL risks](DECISIONS.md).
- Signature verification exited 0. Newtonsoft.Json 13.0.4 produced NU3028 on retry because its author timestamp revocation server could not be reached. Revocation status remains unknown. To repeat with network access, run the following in PowerShell.

```powershell
dotnet nuget verify "$HOME\.nuget\packages\newtonsoft.json\13.0.4\newtonsoft.json.13.0.4.nupkg" --all
```


## Independent owner verification - December 9, 2026

- Both projects built successfully.
- Automated testing passed: 1 of 1, no failures or skips.
- PostgreSQL was healthy on port 5435.
- Windows PowerShell initially blocked the database setup script.
- Process-scoped RemoteSigned resolved the execution policy issue.
- The application successfully queried student_registration through EF Core.
- Local HTTPS startup and browser rendering were independently verified.
- Git exclusions and staging candidates were reviewed.
- M1 source files were reviewed and the owner accepted M1.
- PostgreSQL patch and NuGet revocation verification remain outstanding.

## Infrastructure regression testing - December 10, 2026

- Docker Desktop post-update regression checks passed.
- Confirmed zero application tables before the PostgreSQL upgrade.
- PostgreSQL 16.16 container started successfully and reported healthy.
- SELECT version() confirmed PostgreSQL 16.16.
- Existing database volume remained present.
- All four unrelated project containers retained their original IDs.
- EF Core database connectivity passed with a 17 ms query.
- Both .NET projects built successfully in 2.7 seconds.
- Automated tests passed: 1 of 1, no failures or skips.
