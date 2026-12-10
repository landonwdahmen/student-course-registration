# Run after applying the database migrations, in the shell configured by Set-LocalDatabase.ps1.
$ErrorActionPreference = 'Stop'
if (-not $env:ConnectionStrings__Registration) {
    throw 'Run Set-LocalDatabase.ps1 first.'
}

$repo = Join-Path $PSScriptRoot '..'
$directory = Join-Path $repo '.local'
$path = Join-Path $directory 'demo-accounts.json'
$names = 'student1', 'student2', 'student3', 'student4', 'admin'

if (-not (Test-Path -LiteralPath $path)) {
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    $generated = [ordered]@{}
    $random = [Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        foreach ($name in $names) {
            $bytes = New-Object byte[] 24
            $random.GetBytes($bytes)
            $generated[$name] = 'Aa1!' + [Convert]::ToBase64String($bytes)
        }
    }
    finally {
        $random.Dispose()
    }
    $generated | ConvertTo-Json | Out-File -FilePath $path -Encoding ascii -NoClobber
}

try {
    $passwords = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
}
catch {
    throw 'Could not read the private demo account configuration. Check .local/demo-accounts.json locally.'
}
$previous = @{}
try {
    foreach ($name in $names) {
        $key = "DemoPasswords__$name"
        $previous[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
        $password = $passwords.$name
        if ([string]::IsNullOrWhiteSpace($password)) {
            throw "Missing demo password for $name."
        }
        [Environment]::SetEnvironmentVariable($key, $password, 'Process')
    }
    dotnet run --project (Join-Path $repo 'src/StudentCourseRegistration.Web') --no-build --launch-profile https -- --seed-demo
    if ($LASTEXITCODE -ne 0) {
        throw 'Demo seeding failed.'
    }
}
finally {
    foreach ($key in $previous.Keys) {
        [Environment]::SetEnvironmentVariable($key, $previous[$key], 'Process')
    }
}
