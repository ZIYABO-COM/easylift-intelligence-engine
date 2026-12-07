# LOCAL TEST HELPER - starts the private evaluator on LOOPBACK ONLY (127.0.0.1:8090), in THIS terminal.
#   powershell -ExecutionPolicy Bypass -File scripts\dev_start_evaluator.ps1
# Asks for the service token (nothing is stored). Console output is also appended to %TEMP%\el_evaluator_log.txt.
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$tok = Read-Host "Evaluator service token"
if (-not $tok) { Write-Host "STOP: empty token" -ForegroundColor Red; exit 1 }
$env:EVALUATOR_SERVICE_TOKEN = $tok
Write-Host ("Token set (" + $tok.Length + " characters). Starting on 127.0.0.1:8090 ...") -ForegroundColor Green
Set-Location (Join-Path $root "evaluator")
& .\.venv\Scripts\uvicorn.exe easylift_evaluator.service:app --host 127.0.0.1 --port 8090 2>&1 | ForEach-Object { "$_" } | Tee-Object -Append (Join-Path $env:TEMP "el_evaluator_log.txt")
