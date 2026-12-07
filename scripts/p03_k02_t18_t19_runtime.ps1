# P03 EL-W03-02 (EL-K02): EL-T18 private evaluator identity / network path and EL-T19 input bounds, checked at runtime
# against the LOCAL disposable environment (API :5160, evaluator :8090). Passwords and the service token are asked
# at run time; nothing secret is stored or written to the report.
#   Evaluator (called directly, as an attacker would):
#     V1 health                                  -> 200
#     V2 evaluate without a token                 -> 401
#     V3 evaluate with a wrong token              -> 401
#     V4 the real token sent as "Authorization: Bearer" (wrong header) -> 401
#     V5 evaluate with the right token             -> 200 (proves V2-V4 failed only because of identity)
#     V6 the evaluator listens on loopback only    -> True
#     V7 the evaluator from this PC's network address (not loopback) -> no connection (0)
#     V8 no public API documentation (/docs, /openapi.json) -> 404
#   API (signed in as admin):
#     A1 body larger than 4 KB -> 400    A2 unsupported schemaVersion -> 400    A3 window > 366 days -> 400
param(
  [string]$ApiBase = "http://localhost:5160/api",
  [string]$EvaluatorBase = "http://127.0.0.1:8090",
  [int]$EvaluatorPort = 8090
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$evDir = Join-Path $root "docs\P03\evidence"
New-Item -ItemType Directory -Force -Path $evDir | Out-Null
$outFile = Join-Path $evDir "k02_t18_t19_runtime.md"
$q = "40000000-0000-4000-8000-000000000001"
$evalInput = Get-Content -Raw (Join-Path $root "contracts\v1\examples\03_internal_input.json")

$adminPw = Read-Host "Password of admin@easylift.local"
$svcToken = Read-Host "Evaluator service token (the one the evaluator was started with)"

function Send($method, $url, $headers, $json) {
  if (-not $headers) { $headers = @{} }
  try {
    if ($json) { $r = Invoke-WebRequest -Method $method -Uri $url -Headers $headers -ContentType "application/json" -Body $json -UseBasicParsing -TimeoutSec 5 }
    else { $r = Invoke-WebRequest -Method $method -Uri $url -Headers $headers -UseBasicParsing -TimeoutSec 5 }
    [pscustomobject]@{ Status = [int]$r.StatusCode; Body = $r.Content }
  } catch {
    $status = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
    [pscustomobject]@{ Status = $status; Body = "" }
  }
}
$results = New-Object System.Collections.Generic.List[object]
function Check($id, $what, $expected, $actual, $note) {
  $results.Add([pscustomobject]@{ Id = $id; Check = $what; Expected = "$expected"; Actual = "$actual"
                                  Result = $(if ("$expected" -eq "$actual") { "Pass" } else { "FAIL" }); Note = "$note" })
}

# ---- Evaluator, called directly ----
$evaluate = "$EvaluatorBase/internal/v1/quotation-assessments:evaluate"
Check "V1" "Evaluator health" 200 (Send "GET" "$EvaluatorBase/health" $null $null).Status ""
Check "V2" "Evaluate without a token" 401 (Send "POST" $evaluate $null $evalInput).Status ""
Check "V3" "Evaluate with a wrong token" 401 (Send "POST" $evaluate @{ "X-Service-Token" = "wrong-token" } $evalInput).Status ""
Check "V4" "Real token sent as Authorization: Bearer (wrong header)" 401 (Send "POST" $evaluate @{ Authorization = "Bearer $svcToken" } $evalInput).Status ""
Check "V5" "Evaluate with the right token" 200 (Send "POST" $evaluate @{ "X-Service-Token" = $svcToken } $evalInput).Status "contract example 03_internal_input.json"

# Two independent sources: Get-NetTCPConnection and netstat. Each listener is recorded with its process ID.
$psListen = @(Get-NetTCPConnection -LocalPort $EvaluatorPort -State Listen -ErrorAction SilentlyContinue |
  ForEach-Object { "$($_.LocalAddress) (pid $($_.OwningProcess))" } | Sort-Object -Unique)
$nsListen = @(netstat -ano -p TCP | ForEach-Object { $_.Trim() } | Where-Object { $_ -match "^TCP\s+(\S+):$EvaluatorPort\s+\S+\s+LISTENING\s+(\d+)$" } |
  ForEach-Object { if ($_ -match "^TCP\s+(\S+):$EvaluatorPort\s+\S+\s+LISTENING\s+(\d+)$") { "$($Matches[1]) (pid $($Matches[2]))" } } | Sort-Object -Unique)
$notLoopback = @(($psListen + $nsListen) | Where-Object { $_ -notmatch "^(127\.0\.0\.1|::1|\[::1\]) " })
$loopbackOnly = ($nsListen.Count -gt 0) -and ($notLoopback.Count -eq 0)
Check "V6" "Evaluator listens on loopback only (Get-NetTCPConnection and netstat)" "True" "$loopbackOnly" `
  ("Get-NetTCPConnection: " + ($psListen -join ", ") + "; netstat: " + ($nsListen -join ", "))

$lanIp = Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
  Where-Object { $_.IPAddress -notlike "127.*" -and $_.IPAddress -notlike "169.254.*" } | Select-Object -First 1 -ExpandProperty IPAddress
if ($lanIp) {
  Check "V7" "Evaluator from this PC's network address (not loopback)" 0 (Send "GET" "http://${lanIp}:$EvaluatorPort/health" $null $null).Status "network address used: (private, not recorded)"
} else {
  Check "V7" "Evaluator from this PC's network address (not loopback)" 0 "not run" "no non-loopback IPv4 address found"
}
$docs = (Send "GET" "$EvaluatorBase/docs" $null $null).Status
$openapi = (Send "GET" "$EvaluatorBase/openapi.json" $null $null).Status
Check "V8" "No public API documentation (/docs, /openapi.json)" "404/404" "$docs/$openapi" ""

# ---- API input bounds (admin) ----
$login = Invoke-RestMethod -Method Post -Uri "$ApiBase/auth/login" -ContentType "application/json" `
  -Body (@{ email = "admin@easylift.local"; password = $adminPw } | ConvertTo-Json)
if (-not $login.data.token) { throw "STOP: admin login failed" }
$auth = @{ Authorization = "Bearer $($login.data.token)" }
$preview = "$ApiBase/intelligence/v1/quotations/$q/assessments:preview"
$big = '{"kind":"quotation_assessment_request","schemaVersion":"1.0","expectedRevision":0,"pad":"' + ("x" * 5000) + '"}'
Check "A1" "Preview body larger than 4 KB" 400 (Send "POST" $preview $auth $big).Status "5,000+ byte body"
Check "A2" "Unsupported schemaVersion 2.0" 400 (Send "POST" $preview $auth '{"kind":"quotation_assessment_request","schemaVersion":"2.0","expectedRevision":0}').Status ""
Check "A3" "Scenario window longer than 366 days" 400 (Send "POST" $preview $auth '{"kind":"quotation_assessment_request","schemaVersion":"1.0","expectedRevision":0,"scenario":{"startDate":"2027-01-01","endDateExclusive":"2028-01-03"}}').Status "1 Jan 2027 - 3 Jan 2028"

$md = @("# P03 EL-K02 - EL-T18 private identity / network path and EL-T19 input bounds (runtime)", "",
        "Run: $((Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm:ss')) UTC, API $ApiBase, evaluator $EvaluatorBase, disposable database easylift_intel_test. Local engineering environment only (not staging).", "",
        "| Id | Check | Expected | Actual | Result | Note |", "|---|---|---|---|---|---|")
foreach ($r in $results) { $md += "| $($r.Id) | $($r.Check) | $($r.Expected) | $($r.Actual) | $($r.Result) | $($r.Note.Replace('|','/')) |" }
$md += ""
$md += "No-read / no-call proof for rejected requests and the content of the private call: ``ReleaseK02Tests`` (.NET)."
[IO.File]::WriteAllText($outFile, ($md -join "`n") + "`n", (New-Object Text.UTF8Encoding $false))
$results | Format-Table Id, Expected, Actual, Result -AutoSize
"Report: $outFile"
if ($results.Result -contains "FAIL") { exit 1 }
