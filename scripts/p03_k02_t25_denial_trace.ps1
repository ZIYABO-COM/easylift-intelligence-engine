# P03 EL-K02 (Step 2 review item 5): is a 403 / 401 denial of the Intelligence preview traceable in the logs?
# A denial happens in the ERP's own EndpointPermissionFilter BEFORE any Intelligence code, so Intelligence cannot log it,
# and the ERP filter itself does not log ordinary denials. This script checks the configuration-only trace mechanism:
# the standard ASP.NET Core request log (category Microsoft.AspNetCore.Hosting.Diagnostics), which appsettings keeps at
# Warning by default. No ERP code or authorization change.
# Before running: start the API with  scripts\dev_start_api.ps1 -RequestLog  (its output goes to %TEMP%\el_api_log.txt).
# The log file stays on this PC; the report holds counts only.
param(
  [string]$ApiLog = (Join-Path $env:TEMP "el_api_log.txt"),
  [string]$ApiBase = "http://localhost:5160/api"
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$outFile = Join-Path $root "docs\P03\evidence\k02_t25_denial_trace.md"
if (-not (Test-Path $ApiLog)) { throw "STOP: $ApiLog not found - start the API with scripts\dev_start_api.ps1 -RequestLog" }

$q = "40000000-0000-4000-8000-000000000001"
$path = "/api/intelligence/v1/quotations/$q/assessments:preview"
$body = '{"kind":"quotation_assessment_request","schemaVersion":"1.0","expectedRevision":0,"scenario":{"startDate":"2027-01-10","endDateExclusive":"2027-01-20"}}'
$adminPw = Read-Host "Password of admin@easylift.local"
$testPw = Read-Host "Password of the TST test users"

function Login($email, $pw) {
  $r = Invoke-RestMethod -Method Post -Uri "$ApiBase/auth/login" -ContentType "application/json" -Body (@{ email = $email; password = $pw } | ConvertTo-Json)
  if (-not $r.data.token) { throw "STOP: login failed for $email" }
  $r.data.token
}
function Send($token) {
  $h = @{}; if ($token) { $h.Authorization = "Bearer $token" }
  try { [int](Invoke-WebRequest -Method Post -Uri "$ApiBase/intelligence/v1/quotations/$q/assessments:preview" -Headers $h -ContentType "application/json" -Body $body -UseBasicParsing -TimeoutSec 30).StatusCode }
  catch { if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 } }
}

$adminTok = Login "admin@easylift.local" $adminPw
$quoteOnlyTok = Login "tst.quoteonly@easylift.local" $testPw
Start-Sleep -Seconds 1
$start = @(Get-Content $ApiLog).Count

$s403 = Send $quoteOnlyTok     # quote-only user: ERP permission filter refuses (no Intelligence permission)
$s401 = Send $null             # not signed in
$s200 = Send $adminTok         # allowed, for contrast
Start-Sleep -Seconds 2
$lines = @(Get-Content $ApiLog | Select-Object -Skip $start)

$results = New-Object System.Collections.Generic.List[object]
function Check($id, $what, $expected, $actual, $note) {
  $results.Add([pscustomobject]@{ Id = $id; Check = $what; Expected = "$expected"; Actual = "$actual"
                                  Result = $(if ("$expected" -eq "$actual") { "Pass" } else { "FAIL" }); Note = "$note" })
}
function Finished($status) {
  @($lines | Where-Object { $_ -match "Request finished" -and $_.Contains($path) -and $_ -match " - $status " }).Count
}
function Hits($text) { @($lines | Where-Object { $_.IndexOf($text, [StringComparison]::OrdinalIgnoreCase) -ge 0 }).Count }

Check "D1" "Statuses: quote-only user / not signed in / admin" "403/401/200" "$s403/$s401/$s200" ""
Check "D2" "Request log has one 'Request finished' line for the 403 denial (method, path, status, duration)" 1 (Finished 403) "ASP.NET Core request log"
Check "D3" "Request log has one 'Request finished' line for the 401 denial" 1 (Finished 401) ""
Check "D4" "Request log has one 'Request finished' line for the allowed request (200)" 1 (Finished 200) "for contrast"
Check "D5" "Intelligence outcome line exists only for the request that reached Intelligence (200)" 1 (@($lines | Where-Object { $_ -match "Intelligence preview .* finished: status" }).Count) "403 / 401 never reach Intelligence code"
Check "S1" "Logs do not contain: admin password" 0 (Hits $adminPw) ""
Check "S2" "Logs do not contain: test users' password" 0 (Hits $testPw) ""
Check "S3" "Logs do not contain: admin bearer token" 0 (Hits $adminTok) ""
Check "S4" "Logs do not contain: quote-only bearer token" 0 (Hits $quoteOnlyTok) ""
Check "S5" "Logs do not contain: request body" 0 (Hits "quotation_assessment_request") ""

$md = @("# P03 EL-K02 - EL-T25 denial traceability (Step 2 review item 5)", "",
        "- **Run:** $((Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm:ss')) UTC, API $ApiBase, disposable database easylift_intel_test; local engineering environment",
        "- **Mechanism checked:** standard ASP.NET Core request log, category ``Microsoft.AspNetCore.Hosting.Diagnostics`` set to ``Information`` by configuration only (environment variable ``Logging__LogLevel__Microsoft.AspNetCore.Hosting.Diagnostics``). The ERP's ``appsettings.json`` keeps ``Microsoft.AspNetCore`` at ``Warning``, so this log is OFF by default. No ERP code or authorization change.",
        "- **Log lines read (written during this run only):** $($lines.Count). The log file stays on the test PC; this report holds counts only.", "",
        "| Id | Check | Expected | Actual | Result | Note |", "|---|---|---|---|---|---|")
foreach ($r in $results) { $md += "| $($r.Id) | $($r.Check) | $($r.Expected) | $($r.Actual) | $($r.Result) | $($r.Note) |" }
[IO.File]::WriteAllText($outFile, ($md -join "`n") + "`n", (New-Object Text.UTF8Encoding $false))
$results | Format-Table Id, Expected, Actual, Result -AutoSize
"Report: $outFile"
if ($results.Result -contains "FAIL") { exit 1 }
