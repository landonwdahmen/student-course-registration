# Version 1.0 demonstration

## Rehearse in a disposable database

Complete the initial [setup](../README.md) while online. Build the Debug solution, keep the local PostgreSQL image and trusted HTTPS certificate available, and stop any running copy of the web app. Before starting Compose for the first time, confirm that port 5435 and the resource names in [compose.yaml](../compose.yaml) are free. Use a dedicated PowerShell window from the repository root.

```powershell
Set-Location C:\Dev\Projects\student-course-registration
dotnet build StudentCourseRegistration.slnx --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Debug build failed.' }
.\scripts\Start-RegistrationRehearsal.ps1
```

When packages are already restored and Debug is built, start directly with the script. It starts only `student-registration`'s `postgres` service with image pulls disabled, verifies the database name reported by the application, applies the three migrations, seeds the five fictional accounts and confirms the academic dataset. Wait for **Rehearsal is ready**, then use the ignored local account file from the README. [Local sign-in](https://localhost:7183/Account/Login)

Close the rehearsal browser and press Enter in the script window. The script stops its app process, restores the development connection, drops its own `registration_review_<32 hex digits>` database, compares development table fingerprints and registration row versions, and runs the development connection diagnostic. Leave the Compose service running. If the shell was forcibly closed, recover only the exact database name printed on that run after stopping that rehearsal's app.

```powershell
.\scripts\Set-LocalDatabase.ps1
$abandonedReviewDb = '<exact database name printed by that rehearsal>'
if ($abandonedReviewDb -cnotmatch '^registration_review_[0-9a-f]{32}$') { throw 'Invalid rehearsal name.' }
"DROP DATABASE $abandonedReviewDb;" | docker compose -p student-registration exec -T postgres psql -X -v ON_ERROR_STOP=1 -U registration -d postgres
if ($LASTEXITCODE -ne 0) { throw 'Rehearsal cleanup failed.' }
dotnet run --project src/StudentCourseRegistration.Web --no-build -- --check-db
```

The recovery command relies on the operator matching the exact printed name to the abandoned run. See [offline verification](TESTING.md#m6-evidence---december-11-2026) for the difference between cached prerequisites and the offline browser rehearsal.

## Presentation sequence (10–15 minutes)

1. Sign in as `student1`, open **Course catalog** and compare Spring and Fall 2027. Search for `software`, choose Fall 2027 and sort by course name descending. Open CSC 410 and inspect its two prerequisites. Return via **Back to course catalog** and confirm the filters are still selected.
2. Reset the filters, choose Spring 2027 and open CSC 250. Submit it individually to see the missing CSC 150 message. Submit CSC 150 individually from its details to see a Pending request.
3. From the Spring catalog select CSC 250 and ENGL 101. Submit the batch. ENGL 101 should succeed and CSC 250 should remain blocked. Open **My Registrations** and identify the Pending requests.
4. Sign out and sign in as `admin`. Filter the **Registration requests** queue to Spring 2027. Approve CSC 150 and deny ENGL 101. Open the Approved and Denied filters and show the UTC decision time and deciding account.
5. Sign back in as `student1`. Check enrollment and past registrations. Drop CSC 150 with the confirmation prompt. Open ENGL 101 in the Spring catalog, resubmit it and withdraw the new Pending request from **My Registrations**.
6. Show the [database lifecycle and constraints](DATABASE.md#registration-lifecycle) and trace one request from Razor POST through the controller and the registration service. Point out the unique student/offering index and the `xmin` stale-version check in context. [Architecture](ARCHITECTURE.md)

For a five-minute fallback, submit CSC 150, CSC 250 and ENGL 101 together, show the mixed result, approve CSC 150, deny ENGL 101, then show the student's enrollment and drop it.

For a stale form check, open the same pending request in two administrator tabs. Decide it in one tab, then submit the old form in the second. Expect a message asking you to review the current state.
