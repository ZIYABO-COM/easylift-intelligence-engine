# LOCAL TEST HELPER - starts the EasyLift API from the PRIVATE CLONE against the disposable database, in THIS terminal.
#   powershell -ExecutionPolicy Bypass -File scripts\dev_start_api.ps1            (Intelligence on)
#   powershell -ExecutionPolicy Bypass -File scripts\dev_start_api.ps1 -Off       (Intelligence off)
# Asks for the secrets each time (nothing is stored). Console output is also appended to %TEMP%\el_api_log.txt.
param([switch]$Off, [string]$Clone = "C:\Users\nabee\Downloads\IE-Project\easylift-intelligence")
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
Write-Host ("Intelligence enabled: " + $env:Intelligence__Enabled + "  (JWT key " + $jwt.Length + " characters, token " + $tok.Length + " characters)") -ForegroundColor Green
Set-Location (Join-Path $Clone "EasyLift-Server\EasyLift.API")
dotnet run --launch-profile http -- --KeyVaultUri= 2>&1 | ForEach-Object { "$_" } | Tee-Object -Append (Join-Path $env:TEMP "el_api_log.txt")
