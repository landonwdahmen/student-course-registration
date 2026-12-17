# Verification

## M8 evidence - December 16, 2026

The owner approved Version 2.0 for local demonstration on December 16, 2026. See the [automated results](#automated-and-dependency-results), [browser checks](#browser-and-offline-results), [data and tag checks](#data-and-tag-results) and [independent M8 owner verification](#independent-m8-owner-verification---december-16-2026).

### Owner verification commands

Run in PowerShell from the [extracted repository root](../README.md#local-setup-in-powershell). Complete the initial setup first if the local PostgreSQL service and HTTPS certificate are new.

```powershell
dotnet dev-certs https --trust
dotnet dev-certs https --check --trust
dotnet tool restore
dotnet restore StudentCourseRegistration.slnx --force-evaluate -p:NuGetAudit=true -p:NuGetAuditMode=all
dotnet package list --project StudentCourseRegistration.slnx --vulnerable --include-transitive --no-restore
.\scripts\Set-LocalDatabase.ps1
docker compose -p student-registration up -d --wait --pull never postgres
dotnet build StudentCourseRegistration.slnx --no-restore -c Debug
dotnet test StudentCourseRegistration.slnx --no-build -c Debug
dotnet build StudentCourseRegistration.slnx --no-restore -c Release
dotnet test StudentCourseRegistration.slnx --no-build -c Release
dotnet ef migrations has-pending-model-changes --project src/StudentCourseRegistration.Web --no-build
dotnet nuget verify "$HOME\.nuget\packages\newtonsoft.json\13.0.4\newtonsoft.json.13.0.4.nupkg" --all
```

Run these additional checks in a Git checkout that includes the Version 1.0 tag. Skip this block when reviewing a source ZIP, which omits Git history and tags.

```powershell
git diff --check
git status --short
git check-ignore -v .env .local/demo-accounts.json
git cat-file -t v1.0.0
git rev-parse 'v1.0.0^{commit}'
```

Use the [Version 2.0 rehearsal](DEMO.md#version-20-rehearsal) for the visual and state-changing checks. With the app stopped, run `.\scripts\Start-RegistrationRehearsal.ps1`, then use this checklist.

1. Sign in as `student1`, filter Fall 2027 for `software` and sort by name descending. Compare the seeded CSC 410 indicators for `student3` and `student4`. Check desktop, tablet and mobile widths, tab visibility and table scrolling.
2. As `student1`, request CSC 150 and CSC 250 together in Spring 2027. Verify one success and one missing-prerequisite failure. Switch DevTools to Offline and try a search and a submission. Restore connectivity, review My Registrations and reload. Verify that no POST retries automatically.
3. Disable JavaScript, reload the catalog, filter for Spring 2027 ENGL 101 and submit it. Verify the MVC redirect and fresh feedback. Restore JavaScript, approve CSC 150 as `admin`, then drop it as `student1`. Compare the dashboard totals and role access.
4. With the local image and build cached, keep localhost reachable while external browser requests are blocked and check layout, images and scripts. Stop the rehearsal by pressing Enter and confirm its cleanup and development fingerprint messages.

Confirm the final read-only database and cleanup checks:

```powershell
@'
SELECT "Id", "Status", xmin::text FROM "Registrations" ORDER BY "Id";
'@ | docker compose -p student-registration exec -T postgres psql -X -v ON_ERROR_STOP=1 -U registration -d student_registration
docker compose -p student-registration exec -T postgres psql -X -v ON_ERROR_STOP=1 -U registration -d postgres -c "SELECT datname FROM pg_database WHERE datname ~ '^registration_(test|review)_[0-9a-f]{32}$';"
```

### Automated and dependency results

- Debug and Release each built with zero warnings and errors and passed all 91 tests with zero failures or skips. The mixed-registration test now also checks MVC counts, academic history guidance and one-time display of the redirected feedback. Coverage includes all 16 original requirements, authentication and role authorization, student ownership, antiforgery, independent batch outcomes, duplicate INSERT races and optimistic concurrency on updates. EF reported no pending model changes.
- Audited restore and the vulnerable-package query completed successfully. The configured sources reported no vulnerable direct or transitive packages.
- The owner's Newtonsoft.Json 13.0.4 verification exited 0 with NU3018, a signing-certificate chain warning, and NU3028, a timestamp-certificate chain warning, when revocation services were unreachable. The M8 run exited 0 and reproduced NU3028 for the author timestamp with revocation status unknown. Certificate revocation remains unconfirmed. Signature and revocation verification settings were retained. [NU3018](https://learn.microsoft.com/en-us/nuget/reference/errors-and-warnings/nu3018) · [NU3028](https://learn.microsoft.com/en-us/nuget/reference/errors-and-warnings/nu3028)
- A source-only copy in a new temporary directory containing spaces restored the EF tool and dependencies and built successfully. Running the database configuration script from its `src` directory generated the ignored `.env` in the source root. The primary rehearsal separately verified migration, seeding and app startup using the already installed PostgreSQL service.

### Browser and offline results

- Headless Chrome over trusted localhost HTTPS exercised sign-in, Fall search and sort, the single empty state, a mixed Fetch submission with focus on its summary, expired-session recovery, MVC filtering and submission with page scripts disabled, administrator approval, student drop, and separate CSC 410 indicators for `student3` and `student4`.
- The catalog and student dashboard fit 1440, 768 and 390 CSS pixels without page-level horizontal overflow. The check also exercised keyboard focus and verified that the catalog's scroll regions remain keyboard-focusable.
- Blocking non-local browser requests still allowed the rehearsal workflow. Simulated network loss retained prior filter results, marked a write unconfirmed and left submission locked even after a later successful filter. The browser issued one POST for that attempt. Trusted HTTPS returned 200 for the landing and sign-in pages, both stylesheets, both scripts and both demo images. HTTP redirected to HTTPS with 307.
- A fresh Docker host, physical mobile devices, assistive technology and a host-wide network disconnect were outside this run. Browser isolation used an external request block with localhost reachable, plus simulated offline mode for catalog error recovery.

### Data and tag results

- The rehearsal stopped its web process, dropped its disposable database and reconnected to `student_registration`. All development table fingerprints and registration row versions matched before and after. ID 1 remained Pending at `xmin` 1377, and ID 2 remained Pending at `xmin` 1378.
- The final PostgreSQL inventory returned zero matching test or rehearsal databases. Verification used the existing `student-registration` service and volume.
- The annotated `v1.0.0` tag object is `bee317f84dea1b54a1b81f444b5c84f9dbb83cbb` and still resolves to the accepted commit `fb5a15627416622a8b0ccf71b8a84f2caaebb25c`.

## M7 evidence - December 14, 2026

The starting worktree was clean. The annotated `v1.0.0` tag and HEAD resolved to `fb5a15627416622a8b0ccf71b8a84f2caaebb25c`. The repository's already healthy PostgreSQL 16.16 service occupied `127.0.0.1:5435`.

Run these checks from the repository root in PowerShell. Run the [disposable browser rehearsal](DEMO.md#version-20-rehearsal) separately from the automated tests.

```powershell
git status --short
git cat-file -t v1.0.0
git rev-parse HEAD 'v1.0.0^{}'
dotnet restore StudentCourseRegistration.slnx
dotnet tool restore
.\scripts\Set-LocalDatabase.ps1
docker compose -p student-registration ps postgres
dotnet build StudentCourseRegistration.slnx --no-restore
dotnet test StudentCourseRegistration.slnx --no-build
dotnet build StudentCourseRegistration.slnx --no-restore -c Release
dotnet test StudentCourseRegistration.slnx --no-build -c Release
dotnet ef migrations has-pending-model-changes --project src/StudentCourseRegistration.Web --no-build
node --check src/StudentCourseRegistration.Web/wwwroot/js/course-catalog.js
git diff --check
.\scripts\Start-RegistrationRehearsal.ps1
```

- Restore and EF tool restore succeeded. Debug and Release built with zero warnings and errors, and both suites passed 91 cases with zero failures or skips. EF reported no pending model changes and JavaScript passed the Node syntax check.
- Five new API cases cover cookie challenge and forbid, query and response contracts, antiforgery, malformed payload validation, mixed outcomes, duplicates, ownership, MVC parity and stale-version resubmission. The dashboard test checks scoped totals and confirms SQL/LINQ parity for a student with 4 approved credits in Spring and 4 in Fall.
- Trusted HTTPS returned HTTP 200 for both local scripts, site and Bootstrap CSS, and both local SVGs. A signed-in POST exceeding 4 KiB returned HTTP 413 with Problem Details.
- In the browser, the Fall software filter returned CSC 350 followed by CSC 410. Details links carried search, semester and sort. An empty search showed the empty state. A same-page JSON batch put CSC 150 in Pending and reported the missing prerequisite for CSC 250.
- A scoped database failure and a separate dropped connection both left the previous search results visible. The ambiguous POST displayed a check-My-Registrations message and disabled further submission. A browser pass with scripts blocked by a temporary loopback response policy used an MVC GET for filtering and a form POST followed by the redirected GET for ENGL 101. Pending feedback appeared after the redirect.
- The rehearsal removed its disposable database and matched all development table fingerprints and registration versions. Development IDs 1 and 2 remained Pending at row versions 1377 and 1378. The verification scopes used the repository's Compose service and disposable databases.
- The existing Newtonsoft.Json timestamp revocation warning remains open from the Version 1.0 evidence below.

## Version 1.0 verification

Run commands from the repository root in PowerShell. See the [setup guide](../README.md) for prerequisites.

## Automated

```powershell
dotnet tool restore
dotnet ef --version
dotnet restore StudentCourseRegistration.slnx --force-evaluate -p:NuGetAudit=true -p:NuGetAuditMode=all
dotnet package list --project StudentCourseRegistration.slnx --vulnerable --include-transitive --no-restore
dotnet build StudentCourseRegistration.slnx --no-restore
dotnet build StudentCourseRegistration.slnx --no-restore -c Release
.\scripts\Set-LocalDatabase.ps1
docker compose -p student-registration up -d --wait --pull never postgres
dotnet test StudentCourseRegistration.slnx --no-build
dotnet test StudentCourseRegistration.slnx -c Release --no-build
dotnet ef migrations has-pending-model-changes --project src/StudentCourseRegistration.Web --no-build
dotnet nuget verify "$HOME\.nuget\packages\newtonsoft.json\13.0.4\newtonsoft.json.13.0.4.nupkg" --all
git check-ignore .env .local/demo-accounts.json
git -c core.safecrlf=false diff --check
git status --short --branch
```

HomePageTests checks the welcome page and sign-in link in memory. To run only that check without PostgreSQL, use `dotnet test StudentCourseRegistration.slnx --no-build --filter FullyQualifiedName~HomePageTests`. Run the PostgreSQL suite builds sequentially and use the [rehearsal](DEMO.md) for state-changing live checks.

AuthenticationTests exercises the MVC pipeline and cookie handling in memory with redirects disabled and real PostgreSQL for Identity. The shared PostgreSQL fixture creates a uniquely named temporary database using the local Compose connection. It applies the Identity migration, creates independent test accounts with random passwords, then applies the academic migration and runs the development seed with separate test passwords. It drops its temporary database after the suite.

AcademicDatabaseTests checks the migration, database constraints, concurrent seed reruns and completion histories. CourseCatalogTests queries real PostgreSQL for grouping, search, filtering and all six sorts. It also checks the rendered MVC pages, query-state preservation and student role enforcement.

RegistrationTests exercises the real registration service, database constraints and MVC POST flow. Each state-changing case uses its own student and removes that student's test rows from the temporary database. The concurrency case holds both submissions before their first INSERT so both pass the initial duplicate check and the PostgreSQL unique index resolves the race. M6 adds a 20-offering long-feedback redirect and an account-switch case.

RegistrationManagementTests extends that suite with student and administrator workflows. The concurrency cases pause both operations before their UPDATE so both pass the browser-version check and PostgreSQL resolves the conflict through `xmin`.

## Local diagnostics

```powershell
.\scripts\Set-LocalDatabase.ps1
docker compose up -d --wait postgres
docker compose ps
docker compose exec -T postgres psql -U registration -d student_registration -c 'SELECT current_database(), current_user, version();'
dotnet run --project src/StudentCourseRegistration.Web --no-build -- --check-db
dotnet ef migrations has-pending-model-changes --project src/StudentCourseRegistration.Web --no-build
dotnet run --project src/StudentCourseRegistration.Web --no-build --launch-profile https
```

Leave the app running. In a second PowerShell window, verify the redirect and every linked asset without disabling certificate checks.

```powershell
curl.exe -sSI http://localhost:5183/
$base = 'https://localhost:7183'
$page = Invoke-WebRequest "$base/" -UseBasicParsing
$page.StatusCode
$page.Content.Contains('Browse courses by semester')
[regex]::Matches($page.Content, '(?:href|src)="(/[^"]+\.(?:css|js|svg)(?:\?[^"]*)?)"') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique | ForEach-Object {
    $path = $_
    $asset = Invoke-WebRequest "$base$path" -UseBasicParsing
    "$($asset.StatusCode) $path"
}
```

Open [the sign-in page](https://localhost:7183/Account/Login) at desktop and narrow widths. From a private window, visit `/StudentDashboard` and `/AdministratorDashboard` while signed out and confirm both prompt for sign-in. Then sign in from the shared login page as `student1` and check the Student dashboard. Visit `/AdministratorDashboard` directly and confirm Access denied. Sign out and revisit the Student dashboard to confirm the login prompt. Repeat as `admin` and confirm access to the Administrator dashboard and denial from the Student dashboard. Try an incorrect password and confirm the generic sign-in error. Use the local password file described in the [setup guide](../README.md).

Stop Kestrel with Ctrl+C. The database diagnostic should report `student_registration` and exit without opening a web port.

## M3 manual catalog check

Sign in as `student1` and open **Course catalog** from the dashboard. Confirm Spring 2027 shows seven offerings and Fall 2027 shows six. Search for `soFTware`, select Fall 2027 and choose **Course name (Z–A)**. Apply the filters and confirm CSC 350 appears above CSC 410. Open CSC 410, confirm both prerequisites and use **Back to course catalog** to restore the filters. Clear the filters and choose **Semester (latest first)**. Confirm Fall 2027 appears above Spring 2027. Search for an absent course and check the empty result message. Repeat at 375 CSS pixels. Visit `/CourseCatalog` while signed out and while signed in as `admin` to confirm the login challenge and access denial.

## M4 manual registration check

Start a fresh [disposable rehearsal](DEMO.md) and use the existing demo accounts from the [setup guide](../README.md).

1. Open the local sign-in page and sign in as `student1`. In **Course catalog**, filter to Spring 2027 and select both CSC 150 and CSC 250. Confirm the selection count, then choose **Request selected courses**. CSC 150 should show Pending and CSC 250 should report missing CSC 150. The semester filter should remain selected after the redirect. [Local sign-in](https://localhost:7183/Account/Login)
2. Sign in as `student4`, open Spring 2027 CSC 410 and submit from details. The result should name CSC 350 as the sole missing prerequisite.
3. Sign in as `student3` and submit Spring 2027 CSC 410 from details. Confirm the success message and reopen details to see **Request pending administrator review**. Close the browser and press Enter in the rehearsal shell.

## M6 evidence - December 11, 2026

- Audited restore completed for both projects using SDK 10.0.405. EF CLI 10.0.16 restored. NuGet reported zero known vulnerable direct or transitive packages for either project from the configured sources. Debug and Release built with zero warnings and errors. All 85 tests passed in each configuration with no failures or skips. Debug took 68 seconds and Release took 57 seconds on the final test runs. EF reported no pending model changes.
- Newtonsoft.Json 13.0.4 signature verification returned exit code 0 with the author timestamp warning below. Revocation status remains unknown because the endpoint was unreachable. Verification returned no invalid-signature error. TLS and signature checks retained their defaults.

  > NU3028: The author primary signature's timestamp found a chain building issue: The revocation function was unable to check revocation because the revocation server could not be reached.
  > NU3028: The author primary signature's timestamp found a chain building issue: RevocationStatusUnknown: The revocation function was unable to check revocation for the certificate.

- The running image reported PostgreSQL 16.16 on Debian and the service was healthy on `127.0.0.1:5435`. PostgreSQL's support table lists 16.16 as the current minor release for 16. The upstream security review covers the server release, with no separate Debian image-layer scan. [Version policy](https://www.postgresql.org/support/versioning/) [Server advisories](https://www.postgresql.org/support/security/16/)
- Trusted Kestrel HTTPS worked without a certificate override, and HTTP redirected with 307. Chrome checked 12 page states at 1366, 768, 375 and 320 CSS pixels. These included the landing, sign-in, error view, both dashboards, access-denied, catalog and details, two student registration states, administrator queue and request detail. Checked page overflow, headings, named checkboxes and scroll regions, table headers, sign-in tab order and a visible focus outline. Catalog and registration tables scrolled inside the page at narrow widths. Sampled foreground and background contrast ranged from 6.52:1 to 11.22:1 for text and status treatments. The sampled control border and focus outline exceeded 4.5:1. The checks did not include screen reader or full WCAG assessment.
- Chrome exercised search and sort, detail back-link state, a mixed batch with a prerequisite failure, enrollment after approval, denial, canceling and confirming a drop, resubmission and withdrawal. The browser also submitted an empty catalog batch with page JavaScript disabled and received the server validation message.
- Rehearsal used cached dependencies, a local PostgreSQL image with pulls disabled and a trusted certificate. Chrome used an unreachable proxy with loopback bypass and failed a known external HTTPS probe. Its application workflow requested five local static assets, all HTTP 200, with no external page requests. The rehearsal shell and app inherited invalid HTTP(S) proxy settings for external destinations. Host networking remained active, and this test did not simulate a machine-wide network outage or block software that ignores proxy settings.
- The script created a unique review database, confirmed the connection through EF, applied three migrations and checked the five accounts, 18 offerings and other academic counts. The live database retained two expected rows at the end of the rehearsal. One was Dropped with approval metadata and the other was Withdrawn with no decision metadata. The PostgreSQL catalog showed the status check, all three registration foreign keys and the student/offering index. The test suite also verified duplicate prevention and constraint rejection.
- The rehearsal process stopped, its database was removed and the development diagnostic reconnected to `student_registration`. Fingerprints matched across all 15 public tables. The owner records remained Pending at ID 1/version 1377 and ID 2/version 1378. No temporary test or review databases remained. The unrelated containers retained their original IDs and states.
- HEAD and the local `origin/main` reference match `372782b`. Git ignores both local credential files, and a scan of modified and untracked release candidates found zero configured credential values. The Git whitespace check passed.

### Repeat the M6 browser checks

Run the [rehearsal script](DEMO.md#rehearse-in-a-disposable-database), follow the [presentation sequence](DEMO.md#presentation-sequence-1015-minutes), and check the same page states in the Chrome device toolbar at 1366, 768, 375 and 320 CSS pixels. Use Tab from the top of the login page and check the skip link, navigation, username and password focus. Scroll a registration table at 320 pixels. In the Chrome DevTools command menu, run **Disable JavaScript**, reload the catalog and submit an empty batch. Verify the server message, then re-enable JavaScript. Close the browser and press Enter in the rehearsal shell.

## M5 evidence - December 10, 2026

- Audited restore and the solution build passed with zero build warnings and errors. All 83 automated cases passed in 24 seconds on the final run, including all 60 M4 cases and 23 new cases. The suite reported zero failures and skips. The direct and transitive package audit reported no known vulnerable packages from its configured sources.
- R10 and R11 were verified through authenticated My Registrations requests, enrollment and Pending sections, ownership isolation, single and multiple drops and withdrawals, mixed outcomes and retained drop metadata. R12 was verified through the catalog POST used to add another course, resubmission of all three inactive statuses, eligibility rechecks and Pending and Approved duplicate rejection.
- R14 was verified through the Pending queue, status and semester filtering, and prerequisite completion information. R15 and R16 were verified through individual approval and denial, approval-time eligibility, deciding-user identity and the TimeProvider UTC timestamp.
- Additional automated coverage exercised invalid transitions, stale browser tokens, administrator and student update races, cross-role and anonymous requests, POST-only management actions and antiforgery enforcement on every management POST.
- Live Kestrel over trusted HTTPS returned HTTP 200, redirected HTTP with 307 and served all five linked local assets. In a disposable PostgreSQL database, a student submitted two Spring 2027 requests and received the missing-prerequisite message for a third. The administrator approved CSC 150, denied ENGL 101 and received feedback on a stale decision. The student saw enrollment, dropped CSC 150, resubmitted ENGL 101 and withdrew it. PostgreSQL retained exactly the two test rows with the expected status and decision fields.
- The disposable database applied the existing migrations. EF reported zero pending model changes. The known NuGet timestamp certificate revocation warning remains deferred.
- The development diagnostic connected to `student_registration`. Row counts and fingerprints matched across all 15 public tables before and after verification. The owner-created Spring 2027 requests for student1 (CSC 150) and student3 (CSC 410) retained their Pending statuses and original `xmin` values. No temporary test or rehearsal databases remained.

Use the [disposable rehearsal](DEMO.md#rehearse-in-a-disposable-database) for the manual browser checks.

## M4 evidence - December 10, 2026

- Restore succeeded. Both projects built with zero warnings and zero errors. All 60 automated cases passed in 13 seconds, including the original 45 cases and 15 new registration cases. There were zero failures and skips.
- PostgreSQL 16.16 remained healthy on port 5435. The application diagnostic connected to `student_registration`. EF applied `20261210183500_AddRegistrations` and reported no pending model changes. The migration added the table, foreign keys, status check and indexes.
- All 13 preexisting table fingerprints matched before and after the migration, including Identity user rows and password hashes. The five accounts, four profiles, eight courses, three semesters, 18 offerings, six prerequisites and nine completions were preserved.
- Live Kestrel on trusted HTTPS returned 200, HTTP redirected with 307 and all five linked local assets returned 200. Live submissions used a disposable database on this project's Compose service. The mixed CSC 150 and CSC 250 submission saved only CSC 150. CSC 410 was blocked when both prerequisites or only CSC 350 were missing, and succeeded when both were complete. Both saved rows were Pending, with empty decision fields. A duplicate was rejected and the catalog and details showed the Pending status.
- Development remained at zero registrations. No temporary test or live databases remained. Container IDs and states matched before and after live verification.
- The previously deferred NuGet timestamp revocation verification remains open.

## M3 evidence - December 10, 2026

- Solution restore and EF tool restore succeeded. Both projects built with zero warnings and zero errors. All 45 automated cases passed with zero skips, including all 16 existing cases and 29 new academic and catalog cases.
- The existing PostgreSQL 16.16 service was healthy on loopback port 5435. The application diagnostic connected to `student_registration`. EF applied `20261210173736_AddAcademicCatalog` and reported no pending model changes. Both migrations were recorded.
- Two Development seed runs produced identical totals of 4 profiles, 8 courses, 3 semesters, 18 offerings, 6 prerequisites and 9 completions. Existing user rows, password hashes, roles and memberships matched before and after. The suite left zero temporary registration test databases. Unrelated container IDs and states matched the initial check.
- Trusted local HTTPS served the app, HTTP redirected with status 307 and all five linked assets returned status 200. All five demo accounts could sign in, reach the correct dashboard and sign out. The student was denied the administrator dashboard and the administrator was denied the catalog.
- Chrome rendered 13 available listings across Spring and Fall 2027 at 1366, 375 and 320 CSS pixels without page overflow or wrapped column headings. Combined filtering and sorting returned CSC 350 followed by CSC 410. The detail page showed both prerequisites, and the back link restored the selections.
- Git ignored the local credential files. No configured credentials appeared in changed or untracked Git candidates. The Git whitespace check passed.
- The previously deferred NuGet timestamp revocation verification remains open.

## M2 evidence - December 10, 2026

- The audited restore and Debug solution build succeeded with zero warnings or errors. Verification used SDK 10.0.405 with ASP.NET Core 10.0.16. NuGet reported no vulnerable packages for either project. The previous Newtonsoft.Json timestamp revocation status remains outstanding.
- The database diagnostic connected to local PostgreSQL 16.16. EF applied `20261210161803_InitialIdentity`, reported no pending model changes and left seven Identity tables plus migration history in the development schema. The initial migration's preflight history query logged the absent history table before EF created it and applied the migration.
- Two Development seed runs succeeded. PostgreSQL showed four Student memberships, one Administrator membership and five users with password hashes. Production rejected the seed command.
- All 16 automated cases passed, including the original smoke test and 15 Identity cases. They exercised both roles, secure cookies, invalid and blank credentials, both anonymous challenges, both cross-role denials, local and external return URLs, logout, and missing antiforgery tokens on login and logout. No temporary test databases remained.
- Live Kestrel returned HTTP 307 to trusted HTTPS. All five demo accounts completed login, reached their role dashboard, received HTTP 403 from the other role's access-denied page, and were challenged again after logout. The five distinct linked static assets returned HTTP 200. The login page retained its visual styling at desktop size and at 375 CSS pixels without horizontal overflow.
- Git ignored both local credential files. A scan of Git candidates found zero matches for the configured database and demo passwords. The four unrelated Docker containers retained their IDs and stopped states.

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

## Independent M2 owner verification - December 10, 2026

- Student and administrator login verified through local HTTPS.
- Invalid credentials produced an appropriate generic error message.
- Student access to AdministratorDashboard was denied.
- Administrator access to StudentDashboard was denied.
- Visiting StudentDashboard after signing out redirected to login.
- Landing page, login page, both dashboards and access-denied pages were visually reviewed.
- Authentication source code and PostgreSQL test database isolation were reviewed.
- Both projects built successfully.
- Automated tests passed: 16 of 16, no failures or skips.
- Automated test duration: 6.0 seconds.
- All five development accounts remained present after testing.
- No temporary registration test databases remained.
- Both local credential files were confirmed excluded from Git.
- M2 was reviewed and accepted by the owner.
- The previously documented NuGet certificate revocation warning remains deferred.

## Independent M3 owner verification - December 10, 2026

- Student dashboard and course catalog navigation verified.
- Course offerings displayed correctly by semester.
- Course searching, semester filtering and sorting verified through manual browser testing.
- Course details and prerequisite information displayed correctly.
- Combined searching, filtering and sorting verified.
- Administrator access to the student course catalog was denied.
- Catalog, student dashboard and course details were visually reviewed.
- Academic entity models, database relationships, constraints, seed data, catalog service, controller and test database isolation were reviewed.
- Both projects built successfully.
- Automated tests passed: 45 of 45, no failures or skips.
- Automated test duration: 8.1 seconds.
- Database record counts verified: 4 students, 8 courses, 3 semesters, 18 course offerings, 6 prerequisite relationships and 9 course completions.
- All five existing Identity accounts remained present.
- No temporary registration test databases remained.
- Both local credential files were confirmed excluded from Git.
- M3 was reviewed and accepted by the owner.
- UTC-based course availability and indirect prerequisite cycle detection remain documented limitations.
- The previously documented NuGet certificate revocation warning remains deferred.

## Independent M4 owner verification - December 10, 2026

- Individual and multiple-course registration submissions verified through local HTTPS.
- Mixed submission successfully created a pending CSC 150 request while preventing CSC 250 registration due to an incomplete prerequisite.
- Student4 was correctly identified as missing CSC 350 when attempting to request CSC 410.
- Student3 successfully requested CSC 410 after completing both required prerequisites.
- Duplicate prevention, prerequisite feedback, pending status display and catalog filter preservation were reviewed.
- Registration entity, database constraints, registration service, controller, concurrency handling and automated test source code were reviewed.
- PostgreSQL integration test database isolation was reviewed.
- Both projects built successfully.
- Automated tests passed: 60 of 60, no failures or skips.
- Automated test duration: 13.8 seconds.
- Development database contained exactly two expected registrations: student1 for CSC 150 and student3 for CSC 410, both Pending for Spring 2027.
- Both pending registration records were retained for M5 verification.
- No temporary registration test databases remained.
- Both local credential files were confirmed excluded from Git.
- M4 was reviewed and accepted by the owner.
- The existing UTC availability policy, direct prerequisite enforcement and 20-offering submission limit remain documented design decisions.
- The previously documented NuGet certificate revocation warning remains deferred.

## Independent M5 owner verification - December 10, 2026

- Both projects built successfully.
- Automated tests passed: 83 of 83, no failures or skips.
- Automated test duration: 26.5 seconds.
- Successfully created, migrated and seeded an isolated disposable review database.
- Student registration management and administrator approval workflows were manually verified through trusted local HTTPS.
- Mixed registration submissions correctly accepted eligible courses and rejected courses with unmet prerequisites.
- Approved enrollment did not incorrectly satisfy course completion prerequisites.
- Administrator approval and denial were verified.
- Registration resubmission, batch withdrawal and batch dropping were verified.
- Registration status indicators and student and administrator interfaces were visually reviewed.
- Both original development registrations remained Pending with unchanged row versions of 1377 and 1378.
- The disposable review database was successfully removed.
- No temporary registration test or review databases remained.
- Application connectivity to the original development database was restored and verified.
- Both local credential files remained excluded from Git.
- Minor visual and usability improvements were identified for M6.
- M5 was reviewed and accepted by the owner.
- The previously documented NuGet certificate revocation warning remains deferred.

## Independent M6 owner verification - December 14, 2026

- Independent verification took place December 11–14, 2026.
- Both projects built successfully.
- The independently reported automated regression run passed 85 of 85 tests, with no failures or skips, in 28.8 seconds. The M6 implementation evidence above records passing Debug and Release runs separately.
- EF Core reported no pending model changes.
- M6 source changes, security findings, requirements traceability and release documentation were reviewed.
- The automated rehearsal script was independently executed successfully.
- All three database migrations applied successfully to the disposable rehearsal database, and fictional accounts and academic records were initialized.
- All Version 1.0 manual verification checklist items passed according to the owner.
- Student and administrator registration workflows were verified through trusted local HTTPS, including mixed registration results, prerequisite enforcement, approval, denial, dropping, resubmission and withdrawal.
- Updated styling, navigation, status indicators and registration feedback were visually reviewed.
- Responsive layouts were reviewed at 1366, 768, 375 and 320 CSS pixels. Horizontal scrolling within narrow-screen tables was verified.
- Keyboard navigation, visible focus and skip-link functionality were reviewed.
- The owner reported successful functional operation without external internet connectivity while the rehearsal application was running.
- The disposable rehearsal database was successfully removed and development database connectivity was restored.
- Development table fingerprints matched the original baseline. Both original registrations remained Pending with unchanged row versions of 1377 and 1378.
- No temporary registration test or review databases remained.
- Both local credential files remained excluded from Git.
- The previously documented Newtonsoft.Json timestamp certificate revocation warning remains unresolved.
- Full screen-reader testing, comprehensive production security testing and disconnected cold-start verification remain outside the completed verification scope.
- M6 and Version 1.0 were reviewed and accepted by the owner on December 14, 2026. The Git release checkpoint is a separate step.

## Independent M7 owner verification - December 16, 2026

- Automated tests passed: 91 of 91, with no failures or skips.
- EF Core reported no pending model changes.
- Catalog search, filtering, sorting and prerequisite indicators verified.
- JSON API responses reviewed for course browsing and mixed registration outcomes.
- Fetch-enhanced registration and dashboard calculations verified.
- Network failure recovery and JavaScript-disabled MVC fallback reviewed.
- Original development registration records remained unchanged.
- Temporary database cleanup verified following the initial M7 rehearsal.
- Local credential files remained excluded from Git.
- Version 1.0 tag remained unchanged.
- Newtonsoft.Json 13.0.4 signature verification returned exit code 0.
- NU3018 and NU3028 certificate revocation warnings remain unresolved because the revocation servers could not be reached.
- M7 was reviewed and accepted by the owner.

## Independent M8 owner verification - December 16, 2026

The owner approved M8 and Version 2.0 for local demonstration and independent technical review on December 16, 2026.

### Test and repository checks

- The owner's recorded run passed 91 of 91 tests in 34.6 seconds with no failures or skips. The [automated results](#automated-and-dependency-results) record the separate Debug and Release runs.
- EF Core reported no pending model changes. The configured NuGet sources reported no known vulnerable direct or transitive packages for either project. The previously recorded Newtonsoft.Json 13.0.4 certificate revocation warnings (NU3018 and NU3028) remain unresolved.
- `git diff --check` reported no whitespace issues. Git ignored `.env` and `.local/demo-accounts.json`. The annotated `v1.0.0` tag still resolved to `fb5a15627416622a8b0ccf71b8a84f2caaebb25c`.

### Spring 2027 browser rehearsal

The owner reviewed the student dashboard, catalog guidance and registration results in a disposable database using the fictional `student1` and `admin` accounts.

| Scenario | Observed result |
|---|---|
| Mixed course request | The catalog reported one success and one failure. CSC 150 became Pending. CSC 250 was blocked because CSC 150 had not been completed. |
| Simulated connection loss | DevTools showed one failed ENGL 101 submission. The catalog disabled further submissions and directed the student to check **My Registrations**. After connectivity returned, no ENGL 101 request appeared from that attempt. |
| JavaScript disabled | The student requested MATH 123 (Calculus I) and withdrew the pending request using the MVC forms. |
| Administrator decisions | The administrator approved CSC 150 and denied a later ENGL 101 request. The student's enrolled and past registration sections reflected both decisions. |
| Student follow-up | The student dropped CSC 150, resubmitted ENGL 101 and withdrew it. No enrolled courses or pending requests remained. Past registrations showed CSC 150 as Dropped and both ENGL 101 and MATH 123 as Withdrawn. |

### Rehearsal cleanup

Before the rehearsal, development registrations 1 and 2 were Pending with `xmin` values 1377 and 1378, respectively. The rehearsal script removed the disposable database, reconnected to `student_registration` and confirmed that the development table fingerprints and registration versions matched the baseline.

## GitHub Actions CI verification - December 16, 2026

- The first GitHub Actions workflow succeeded on an independent Ubuntu runner for both Debug and Release.
- Both configurations built with zero warnings and errors.
- Each configuration passed all 91 automated tests with zero failures or skips.
- CI uses isolated PostgreSQL containers and generated temporary credentials.
- The workflow runs on pushes and pull requests involving main and supports manual execution.
- [Successful initial CI run](https://github.com/landonwdahmen/student-course-registration/actions/runs/49960780058)

