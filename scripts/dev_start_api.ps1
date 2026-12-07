# LOCAL TEST HELPER - starts the EasyLift API from the PRIVATE CLONE against the disposable database, in THIS terminal.
#   powershell -ExecutionPolicy Bypass -File scripts\dev_start_api.ps1            (Intelligence on)
#   powershell -ExecutionPolicy Bypass -File scripts\dev_start_api.ps1 -Off       (Intelligence off)
#   add -RequestLog to also log every finished HTTP request (method, path, status, time) - EL-T25 denial trace check
# Asks for the secrets each time (nothing is stored). Console output is also appended to %TEMP%\el_api_log.txt.
param([switch]$Off, [switch]$RequestLog, [string]$Clone = "C:\Users\nabee\Downloads\IE-Project\easylift-intelligence")
$pg = Read-Host "postgres password"
$rd = Read-Host "Reader password (easylift_intel_reader)"
$jwt = Read-Host "JWT signing key"
$tok = Read-Host "Evaluator service token"
if (-not $pg -or -not $rd -or -not $jwt -or -not $tok) { Write-Host "STOP: a value was empty" -ForegroundColor Red; exit 1 }
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:DatabaseSettings__Provider = "PostgreSQL"
$env:PostgresConnectionString = "Host=localhost;Port=5432;Database=easylift_intel_test;Username=postgres;Password=$pg"
$env:ConnectionStrings__IntelligenceReader = "Host=localhost;Port=5432;Database=easylift_intel_test;Username=easylift_intel_reader;Password=$rd"
$env:JwtSigningKey = $jwt
$env:Intelligence__Enabled = $(if ($Off) { "false" } else { "true" })
$env:Intelligence__EvaluatorBaseUrl = "http://localhost:8090"
$env:Intelligence__EvaluatorToken = $tok
# Configuration only (no code change): the ASP.NET Core request log category. Default in appsettings is Warning.
[Environment]::SetEnvironmentVariable("Logging__LogLevel__Microsoft.AspNetCore.Hosting.Diagnostics", $(if ($RequestLog) { "Information" } else { $null }), "Process")
if ($RequestLog) { Write-Host "HTTP request log ON (Microsoft.AspNetCore.Hosting.Diagnostics = Information)" -ForegroundColor Yellow }
Write-Host ("Intelligence enabled: " + $env:Intelligence__Enabled + "  (JWT key " + $jwt.Length + " characters, token " + $tok.Length + " characters)") -ForegroundColor Green
Set-Location (Join-Path $Clone "EasyLift-Server\EasyLift.API")
dotnet run --launch-profile http -- --KeyVaultUri= 2>&1 | ForEach-Object { "$_" } | Tee-Object -Append (Join-Path $env:TEMP "el_api_log.txt")
