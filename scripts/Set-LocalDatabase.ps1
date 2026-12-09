# Run in the PowerShell session used for Compose and dotnet.
$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '..\.env'
if (-not (Test-Path -LiteralPath $path)) {
    $bytes = New-Object byte[] 32
    $random = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $random.GetBytes($bytes) } finally { $random.Dispose() }
    $password = [Convert]::ToBase64String($bytes)
    "POSTGRES_PASSWORD=$password" | Out-File -FilePath $path -Encoding ascii -NoClobber
}

$line = (Get-Content -LiteralPath $path -Raw).Trim()
if ($line -cnotmatch '^POSTGRES_PASSWORD=([a-zA-Z0-9+/=_-]{24,})$') {
    throw 'Expected one POSTGRES_PASSWORD entry in .env with at least 24 base64-safe characters.'
}
$env:POSTGRES_PASSWORD = $Matches[1]
$env:ConnectionStrings__Registration = "Host=127.0.0.1;Port=5435;Database=student_registration;Username=registration;Password=$env:POSTGRES_PASSWORD"
