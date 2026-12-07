# P03 EL-W03-02 (EL-K02): EL-T25 logs and traces for success, denial and downstream failure.
# Before running: restart the API and the evaluator with their console output ALSO written to a log file
# (see the step instructions; -Append so a restart does not erase earlier lines).
# The script sends: success (200), permission denial (403), out-of-scope (404), bad request (400) and, after you stop
# the evaluator when asked, a downstream failure (503). It then reads ONLY the log lines written during this run and checks:
#   - every Intelligence response carries a correlation ID
#   - the API log carries the correlation ID and error type of the failure, and (where present) of the other outcomes
#   - the logs do NOT contain: passwords, the service token, user bearer tokens, the request body, amounts,
#     the customer name or user e-mail addresses
# The log files stay on this PC (they are NOT evidence files). The report contains only counts, never the log lines.
param(
  [string]$ApiLog = (Join-Path $env:TEMP "el_api_log.txt"),
  [string]$EvaluatorLog = (Join-Path $env:TEMP "el_evaluator_log.txt"),
  [string]$ApiBase = "http://localhost:5160/api"
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$evDir = Join-Path $root "docs\P03\evidence"
New-Item -ItemType Directory -Force -Path $evDir | Out-Null
$outFile = Join-Path $evDir "k02_t25_logs.md"
foreach ($f in @($ApiLog, $EvaluatorLog)) { if (-not (Test-Path $f)) { throw "STOP: log file not found: $f (start the service with Tee-Object first)" } }

$q = "40000000-0000-4000-8000-000000000001"
$preview = "$ApiBase/intelligence/v1/quotations/$q/assessments:preview"
$body = '{"kind":"quotation_assessment_request","schemaVersion":"1.0","expectedRevision":0,"scenario":{"startDate":"2027-01-10","endDateExclusive":"2027-01-20"}}'

$adminPw = Read-Host "Password of admin@easylift.local"
$testPw = Read-Host "Password of the TST test users"
$svcToken = Read-Host "Evaluator service token"

$apiStart = @(Get-Content $ApiLog).Count
$evStart = @(Get-Content $EvaluatorLog).Count

function Login($email, $pw) {
  $r = Invoke-RestMethod -Method Post -Uri "$ApiBase/auth/login" -ContentType "application/json" -Body (@{ email = $email; password = $pw } | ConvertTo-Json)
  if (-not $r.data.token) { throw "STOP: login failed for $email" }
  $r.data.token
}
function Send($url, $token, $json) {
  $h = @{ Authorization = "Bearer $token" }
  try {
    $r = Invoke-WebRequest -Method Post -Uri $url -Headers $h -ContentType "application/json" -Body $json -UseBasicParsing -TimeoutSec 30
    [pscustomobject]@{ Status = [int]$r.StatusCode; Body = $r.Content }
  } catch {
    $status = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
    $text = "$($_.ErrorDetails.Message)"
    if (-not $text -and $_.Exception.Response) {
      try { $s = $_.Exception.Response.GetResponseStream(); if ($s.CanSeek) { $s.Position = 0 }; $text = (New-Object IO.StreamReader($s)).ReadToEnd() } catch { $text = "" }
    }
    [pscustomobject]@{ Status = $status; Body = $text }
  }
}
function Cid($text) { if ($text -match '"correlationId"\s*:\s*"([0-9a-fA-F-]{36})"') { $Matches[1] } else { $null } }

$adminTok = Login "admin@easylift.local" $adminPw
$quoteOnlyTok = Login "tst.quoteonly@easylift.local" $testPw
$viewerTok = Login "tst.viewer@easylift.local" $testPw
$custName = $null
try {
  $qd = Invoke-WebRequest -Uri "$ApiBase/quotations/$q" -Headers @{ Authorization = "Bearer $adminTok" } -UseBasicParsing
  if ($qd.Content -match '"customerName"\s*:\s*"([^"]+)"') { $custName = $Matches[1] }
} catch { }

$success = Send $preview $adminTok $body
$denied = Send $preview $quoteOnlyTok $body
$outOfScope = Send $preview $viewerTok $body
$bad = Send $preview $adminTok '{"kind":"quotation_assessment_request","schemaVersion":"2.0","expectedRevision":0}'

Write-Host ""
Write-Host "NOW: stop the evaluator (Terminal 1: Ctrl+C), then come back here and press Enter." -ForegroundColor Yellow
[void](Read-Host "Press Enter when the evaluator is stopped")
$failure = Send $preview $adminTok $body
Write-Host "NOW: start the evaluator again (Terminal 1: Up arrow, Enter), then press Enter here." -ForegroundColor Yellow
[void](Read-Host "Press Enter when the evaluator is running again")
Start-Sleep -Seconds 2

$apiLines = @(Get-Content $ApiLog | Select-Object -Skip $apiStart)
$evLines = @(Get-Content $EvaluatorLog | Select-Object -Skip $evStart)
$all = $apiLines + $evLines

$results = New-Object System.Collections.Generic.List[object]
function Check($id, $what, $expected, $actual, $note) {
  $results.Add([pscustomobject]@{ Id = $id; Check = $what; Expected = "$expected"; Actual = "$actual"
                                  Result = $(if ("$expected" -eq "$actual") { "Pass" } else { "FAIL" }); Note = "$note" })
}
function Hits($lines, $text) { if (-not $text) { return 0 }; @($lines | Where-Object { $_.IndexOf($text, [StringComparison]::OrdinalIgnoreCase) -ge 0 }).Count }

Check "R1" "Statuses: success / denial / out of scope / bad request / evaluator down" "200/403/404/400/503" "$($success.Status)/$($denied.Status)/$($outOfScope.Status)/$($bad.Status)/$($failure.Status)" ""
$cS = Cid $success.Body; $c4 = Cid $outOfScope.Body; $cB = Cid $bad.Body; $cF = Cid $failure.Body
Check "C1" "Intelligence responses carry a correlation ID (200 / 404 / 400 / 503)" "True" "$([bool]($cS -and $c4 -and $cB -and $cF))" ""
Check "C2" "403 comes from the ERP permission check before Intelligence code (no correlation ID by design)" "False" "$([bool](Cid $denied.Body))" "ERP middleware response"
Check "L1" "API log has the correlation ID of the failure (503)" "True" "$((Hits $apiLines $cF) -gt 0)" ""
Check "L2" "API log line for the failure names the error type" "True" "$(@($apiLines | Where-Object { $_ -match [regex]::Escape("$cF") -and $_ -match 'unavailable: [A-Za-z]+' }).Count -gt 0)" ""
Check "L3" "API log has the correlation ID of the success (200)" "True" "$((Hits $apiLines $cS) -gt 0)" "EL-T25: correlation for success"
Check "L4" "API log has the correlation ID of the out-of-scope (404) / bad request (400)" "True" "$(((Hits $apiLines $c4) -gt 0) -and ((Hits $apiLines $cB) -gt 0))" "EL-T25: correlation for denial"
Check "L5" "Evaluator access log records the evaluate calls (path + status only)" "True" "$((@($evLines | Where-Object { $_ -match 'quotation-assessments:evaluate' }).Count) -gt 0)" ""

$forbidden = [ordered]@{
  "admin password" = $adminPw; "test users' password" = $testPw; "service token" = $svcToken
  "admin bearer token" = $adminTok; "quote-only bearer token" = $quoteOnlyTok; "viewer bearer token" = $viewerTok
  "request body" = "quotation_assessment_request"; "amount 18000" = "18000"; "amount 18,000" = "18,000"
  "amount 6000.00" = "6000.00"; "amount 6,000.00" = "6,000.00"; "customer name" = $custName; "user e-mail domain" = "@easylift.local"
}
$n = 0
foreach ($k in $forbidden.Keys) {
  $n++
  $a = Hits $apiLines $forbidden[$k]; $e = Hits $evLines $forbidden[$k]
  $note = if (-not $forbidden[$k]) { "pattern not available (skipped)" } else { "API log $a, evaluator log $e" }
  Check ("S" + $n) "Logs do not contain: $k" 0 ($a + $e) $note
}

$md = @("# P03 EL-K02 - EL-T25 logs and traces (success, denial, downstream failure)", "",
        "- **Run:** $((Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm:ss')) UTC, API $ApiBase, disposable database easylift_intel_test; local engineering environment",
        "- **Log lines read (written during this run only):** API $($apiLines.Count), evaluator $($evLines.Count). The log files stay on the test PC; this report holds counts only.", "",
        "| Id | Check | Expected | Actual | Result | Note |", "|---|---|---|---|---|---|")
foreach ($r in $results) { $md += "| $($r.Id) | $($r.Check) | $($r.Expected) | $($r.Actual) | $($r.Result) | $($r.Note) |" }
[IO.File]::WriteAllText($outFile, ($md -join "`n") + "`n", (New-Object Text.UTF8Encoding $false))
$results | Format-Table Id, Expected, Actual, Result -AutoSize
"Report: $outFile"
if ($results.Result -contains "FAIL") { exit 1 }
