# Demonstration

1. Before going offline, restore packages and tools, build and start the database using the README. Confirm the certificate, image and local assets are available.
2. Run the database check and explain what the returned database name proves. Show the isolated port and healthy service.
3. Apply the migrations and initialize the fictional accounts and academic data using the README. Launch the web app and show the sign-in page at desktop and narrow widths.
4. Sign in as `student1` and open the catalog. Compare Spring and Fall 2027, search for `software`, choose Fall 2027 and sort by course name descending. Open CSC 410 to show its description and two prerequisites, then use the back link to recover the selections. Sign in as `admin` to show the administrator dashboard and access denial on the catalog URL.
5. Run the integration suite and show the separate database setup in the test fixture.

## M5 rehearsal in a disposable database

Run these commands from the repository root in a dedicated PowerShell window. Start with the project's PostgreSQL service running on loopback port 5435 and the private demo password file already configured.

```powershell
Set-Location C:\Dev\Projects\student-course-registration
dotnet restore StudentCourseRegistration.slnx
dotnet build StudentCourseRegistration.slnx --no-restore
.\scripts\Set-LocalDatabase.ps1
docker compose -p student-registration ps postgres
dotnet test StudentCourseRegistration.slnx --no-build

$reviewDb = 'registration_review_' + [guid]::NewGuid().ToString('N')
$developmentConnection = $env:ConnectionStrings__Registration
$reviewConnection = $developmentConnection.Replace('Database=student_registration;', "Database=$reviewDb;")
if ($reviewConnection -eq $developmentConnection) { throw 'Could not select the disposable database.' }
docker compose -p student-registration exec -T postgres psql -v ON_ERROR_STOP=1 -U registration -d postgres -c "CREATE DATABASE $reviewDb TEMPLATE template0;"
if ($LASTEXITCODE -ne 0) { throw 'Could not create the disposable database.' }
$env:ConnectionStrings__Registration = $reviewConnection
dotnet ef database update --project src/StudentCourseRegistration.Web --no-build
if ($LASTEXITCODE -ne 0) { throw 'Disposable database migration failed.' }
.\scripts\Initialize-DemoAccounts.ps1
dotnet run --project src/StudentCourseRegistration.Web --no-build --launch-profile https
```

1. Open the local sign-in page. Use the private demo password for `student1`. In **Course catalog**, filter to Spring 2027 and select CSC 150, CSC 250 and ENGL 101. Submit the selections. CSC 150 and ENGL 101 should show Pending, and CSC 250 should report missing CSC 150. **My Registrations** should show two pending requests and no enrolled courses. [Local sign-in](https://localhost:7183/Account/Login)
2. Sign out and sign in as `admin`. Open **Registration requests** and filter to Spring 2027. Open CSC 150, approve it and confirm the prompt. Open ENGL 101, deny it and confirm the prompt. Use the Approved and Denied filters and check the decision time and administrator on each detail page.
3. Sign back in as `student1`. Confirm CSC 150 is under **Enrolled courses** and ENGL 101 is under **Past registrations**. Select CSC 150 and choose **Drop selected courses**. In the catalog, open Spring 2027 ENGL 101 and choose **Resubmit request**. Use **My Registrations** to withdraw the new Pending request.
4. To check a stale decision, submit another eligible offering, open the request details as `admin` in two tabs and decide it in one tab. Submit the old form in the other tab. The result should report that the registration changed and display the current status.

Stop Kestrel with Ctrl+C. In the same shell, remove the disposable database created above.

```powershell
if ($reviewDb -cmatch '^registration_review_[0-9a-f]{32}$') {
    $env:ConnectionStrings__Registration = $developmentConnection
    docker compose -p student-registration exec -T postgres psql -v ON_ERROR_STOP=1 -U registration -d postgres -c "DROP DATABASE $reviewDb;"
}
```
