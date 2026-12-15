# Run from a dedicated PowerShell window after the Debug build.
$ErrorActionPreference = 'Stop'
$repo = Join-Path $PSScriptRoot '..'
$web = Join-Path $repo 'src/StudentCourseRegistration.Web'
$reviewDb = 'registration_review_' + [guid]::NewGuid().ToString('N')
$created = $false
$developmentConnection = $env:ConnectionStrings__Registration
$before = $null

function Invoke-RegistrationSql([string] $Database, [string] $Sql) {
    $Sql | docker compose -p student-registration exec -T postgres psql -X -qAt -v ON_ERROR_STOP=1 -U registration -d $Database
    if ($LASTEXITCODE -ne 0) { throw "PostgreSQL check failed for $Database." }
}

# Compare the contents of every public table and the registration row versions.
# Only fingerprints are returned to the script. No record values are printed.
$snapshotSql = @'
SELECT format(
  'SELECT %L, count(*), md5(coalesce(string_agg(to_jsonb(t)::text, E''\n'' ORDER BY to_jsonb(t)::text COLLATE "C"), '''')) FROM %I.%I AS t;',
  table_name, table_schema, table_name)
FROM information_schema.tables
WHERE table_schema = 'public' AND table_type = 'BASE TABLE'
ORDER BY table_name;
\gexec
SELECT md5(coalesce(string_agg("Id"::text || ':' || xmin::text, ',' ORDER BY "Id"), ''))
FROM "Registrations";
'@

Push-Location $repo
try {
    & (Join-Path $PSScriptRoot 'Set-LocalDatabase.ps1')
    $developmentConnection = $env:ConnectionStrings__Registration
    if ($reviewDb -cnotmatch '^registration_review_[0-9a-f]{32}$' -or
        $developmentConnection -cnotmatch '^Host=127\.0\.0\.1;Port=5435;Database=student_registration;') {
        throw 'Could not establish a safe development and rehearsal database pair.'
    }
    $reviewConnection = $developmentConnection.Replace('Database=student_registration;', "Database=$reviewDb;")

    dotnet dev-certs https --check --trust
    if ($LASTEXITCODE -ne 0) { throw 'A trusted local HTTPS certificate is required.' }
    $webAssembly = Join-Path $web 'bin/Debug/net10.0/StudentCourseRegistration.Web.dll'
    if (-not (Test-Path -LiteralPath $webAssembly)) { throw 'Build the Debug solution before rehearsing.' }
    if (Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Where-Object LocalPort -In 5183,7183) {
        throw 'Ports 5183 and 7183 must be free. Stop the local app before starting rehearsal.'
    }
    docker compose -p student-registration up -d --wait --pull never postgres
    if ($LASTEXITCODE -ne 0) { throw 'Could not start the local PostgreSQL service.' }
    $before = (Invoke-RegistrationSql student_registration $snapshotSql) -join "`n"
    if (-not $before) { throw 'Could not fingerprint the development database.' }

    Invoke-RegistrationSql postgres "CREATE DATABASE $reviewDb TEMPLATE template0;"
    $created = $true
    $env:ConnectionStrings__Registration = $reviewConnection

    $check = dotnet run --project $web --no-build -- --check-db
    if ($LASTEXITCODE -ne 0 -or $check -notcontains "Connected to PostgreSQL database '$reviewDb'.") {
        throw 'The app did not confirm the disposable database connection.'
    }
    Write-Host ($check | Select-Object -Last 1)
    dotnet ef database update --project $web --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Disposable database migration failed.' }
    & (Join-Path $PSScriptRoot 'Initialize-DemoAccounts.ps1')

    $seedSql = @'
SELECT concat_ws('|', (SELECT count(*) FROM "__EFMigrationsHistory"),
    (SELECT count(*) FROM "AspNetUsers"), (SELECT count(*) FROM "AspNetUserRoles"),
    (SELECT count(*) FROM "Students"), (SELECT count(*) FROM "Courses"),
    (SELECT count(*) FROM "Semesters"), (SELECT count(*) FROM "CourseOfferings"),
    (SELECT count(*) FROM "CoursePrerequisites"), (SELECT count(*) FROM "CourseCompletions"),
    (SELECT count(*) FROM "Registrations"));
'@
    if ((Invoke-RegistrationSql $reviewDb $seedSql) -cne '3|5|5|4|8|3|18|6|9|0') {
        throw 'The rehearsal database has unexpected migration, account or academic counts.'
    }
    $dotnet = (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
    $launchArguments = ('"{0}"' -f $webAssembly), '--environment', 'Development',
        '--urls', 'https://localhost:7183;http://localhost:5183'
    $application = Start-Process -FilePath $dotnet -ArgumentList $launchArguments -WorkingDirectory $web -WindowStyle Hidden -PassThru
    try {
        $deadline = [DateTime]::UtcNow.AddSeconds(20)
        do {
            if ($application.HasExited) { throw 'The rehearsal application exited before it was ready.' }
            try {
                $page = Invoke-WebRequest 'https://localhost:7183/' -UseBasicParsing -TimeoutSec 2
            }
            catch {
                Start-Sleep -Milliseconds 300
            }
        } until ($page.StatusCode -eq 200 -or [DateTime]::UtcNow -ge $deadline)
        if ($page.StatusCode -ne 200) { throw 'The rehearsal application did not respond over trusted HTTPS.' }
        Write-Host 'Rehearsal is ready at https://localhost:7183.'
        $null = Read-Host 'Press Enter to stop the rehearsal'
    }
    finally {
        $application.Refresh()
        if (-not $application.HasExited) {
            Stop-Process -InputObject $application
            $application.WaitForExit()
        }
    }
}
finally {
    try {
        $env:ConnectionStrings__Registration = $developmentConnection
        if ($created -and $reviewDb -cmatch '^registration_review_[0-9a-f]{32}$') {
            Invoke-RegistrationSql postgres "DROP DATABASE $reviewDb;"
            Write-Host "Removed disposable database $reviewDb."
        }
        if ($before) {
            $after = (Invoke-RegistrationSql student_registration $snapshotSql) -join "`n"
            if ($after -cne $before) { throw 'Development data or registration versions changed during rehearsal.' }
            dotnet run --project $web --no-build -- --check-db
            if ($LASTEXITCODE -ne 0) { throw 'Could not reconnect to the development database.' }
            Write-Host 'Development table fingerprints and registration versions match.'
        }
    }
    finally {
        Pop-Location
    }
}
