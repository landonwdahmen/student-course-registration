# Local demonstration

## Fictional demo accounts

On a fresh seed, four students start with different academic histories from before Spring 2027. The dates range from December 2025 to December 2026. A completed prerequisite counts once its completion date is on or before the current UTC date. CSC 410 requires both CSC 320 and CSC 350, so only `student3` starts with both. The application checks the signed-in student's eligible completions. This table describes the fictional dataset used in the demonstration. [Seed implementation](../src/StudentCourseRegistration.Web/Data/DemoAcademicSeeder.cs)

| Account | Seeded completed courses | Suggested check |
|---|---|---|
| `student1` | None | Request CSC 150 successfully and see CSC 250 blocked for missing CSC 150. |
| `student2` | CSC 150, CSC 250 | Compare CSC 300 in Spring or CSC 350 in Fall with CSC 410, which requires both CSC 320 and CSC 350. |
| `student3` | CSC 150, CSC 250, CSC 320, CSC 350 | See **Prerequisites met** for CSC 410 and submit it in the disposable database. |
| `student4` | CSC 150, CSC 250, CSC 320 | See CSC 410 blocked with just CSC 350 missing. |
| `admin` | Administrator account | Review and decide a pending request. |

## Rehearse in a disposable database

Complete the initial [setup](../README.md) while online. Build the Debug solution, keep the local PostgreSQL image and trusted HTTPS certificate available, and stop any running copy of the web app. Before starting Compose for the first time, confirm that port 5435 and the resource names in [compose.yaml](../compose.yaml) are free. Use a dedicated PowerShell window from the repository root.

```powershell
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

## Version 2.0 rehearsal

Start a fresh [disposable database rehearsal](#rehearse-in-a-disposable-database) before any state changes. Open Chromium DevTools **Network** and use the **Fetch/XHR** filter to see the JSON requests. Sign in as `student1` using the ignored account file.

1. Browse the catalog. Search for `software`, pick **Fall 2027**, select **Course name (Z–A)** and choose **Apply**. Expect a GET to `/api/course-offerings` and CSC 350 before CSC 410. Follow CSC 410 and use **Back to course catalog** to see the restored filters. Search for a nonexistent course to see the empty state.
2. Clear filters, choose **Spring 2027**, then select CSC 150 and CSC 250. Choose **Request selected courses**. Inspect the JSON POST and the two outcomes. Expect **1 succeeded, 1 failed.** CSC 150 should immediately show **Request pending**. CSC 250 should explain that CSC 150 has yet to be completed.
3. With a loaded catalog page, choose **Offline** in DevTools Network throttling. Apply a different search and check that the existing results remain visible. Select an unrequested offering and submit. Check for the unconfirmed-submission message and disabled request button. Restore **No throttling**, check My Registrations, and reload the catalog before another submission.
4. In Chromium DevTools press **Ctrl+Shift+P**, run **Disable JavaScript**, then reload with DevTools open. Filter to Spring 2027 and `ENGL 101`, choose **Apply**, then request ENGL 101. Observe the MVC form POST and redirected GET and the Pending feedback. Run **Enable JavaScript** when finished.
5. Visit the student dashboard and check two Pending requests if you used a fresh rehearsal and both writes succeeded. Sign in as `admin`, open the Pending queue via the administrator dashboard and approve CSC 150. Return as `student1` to see 4 approved credits for Spring 2027 and one Pending registration. Drop CSC 150 from **My Registrations** and confirm it appears in the past section.
6. Close the browser tabs and press Enter in the rehearsal shell. Expect the disposable database removal, reconnection to `student_registration` and matching development fingerprints and row versions.
