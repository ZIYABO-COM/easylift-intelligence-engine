# P03 EL-K03 PREPARATION - EL-T21 workload and time-budget measurement tool.
# PREPARED FOR STAGING. A local run only checks that the TOOL works; local timings are NOT staging evidence
# and must never be reported against the release budgets.
# Measures, for one approved quotation and service window:
#   - Normal workload: N sequential previews -> p50 / p95 / max latency, status counts
#   - Upper-bound workload: C concurrent previews x R rounds -> p50 / p95 / max, status counts (429 counted separately)
#   - Cancellation: a request cancelled by the caller after X ms is cancelled on the client side and the API keeps serving
# Budgets (p95, hard deadline, concurrency) come ONLY from the approved values (decision D-03); pass them as parameters.
param(
  [Parameter(Mandatory = $true)][ValidateSet("local-tool-check", "staging")][string]$Environment,
  [string]$ApiBase = "http://localhost:5160/api",
  [string]$QuotationId = "40000000-0000-4000-8000-000000000001",
  [string]$StartDate = "2027-01-10",
  [string]$EndDateExclusive = "2027-01-20",
  [int]$Sequential = 30,
  [int]$Concurrent = 10,
  [int]$Rounds = 3,
  [int]$CancelAfterMs = 50,
  [double]$BudgetP95Ms = 0,          # approved p95 budget (D-03); 0 = not approved yet, no pass/fail against a budget
  [string]$Email = "admin@easylift.local"
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$outFile = Join-Path $root "docs\P03\evidence\k03_t21_measure_$Environment.md"
$pw = Read-Host "Password of $Email"
$login = Invoke-RestMethod -Method Post -Uri "$ApiBase/auth/login" -ContentType "application/json" -Body (@{ email = $Email; password = $pw } | ConvertTo-Json)
if (-not $login.data.token) { throw "STOP: login failed" }

Add-Type -AssemblyName System.Net.Http
$http = New-Object System.Net.Http.HttpClient
$http.Timeout = [TimeSpan]::FromSeconds(60)
$http.DefaultRequestHeaders.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", $login.data.token)
$url = "$ApiBase/intelligence/v1/quotations/$QuotationId/assessments:preview"
$body = '{"kind":"quotation_assessment_request","schemaVersion":"1.0","expectedRevision":0,"scenario":{"startDate":"' + $StartDate + '","endDateExclusive":"' + $EndDateExclusive + '"}}'
function NewContent { New-Object System.Net.Http.StringContent($body, [Text.Encoding]::UTF8, "application/json") }
function Pct($values, $p) {
  $s = @($values | Sort-Object); if ($s.Count -eq 0) { return 0 }
  $s[[Math]::Min($s.Count - 1, [Math]::Ceiling($p / 100 * $s.Count) - 1)]
}

# Warm-up (not measured): first connection, first JIT, first database connection
[void]$http.PostAsync($url, (NewContent)).Result

# 1. Normal workload: sequential
$seq = foreach ($i in 1..$Sequential) {
  $sw = [Diagnostics.Stopwatch]::StartNew(); $r = $http.PostAsync($url, (NewContent)).Result; $sw.Stop()
  [pscustomobject]@{ Ms = $sw.Elapsed.TotalMilliseconds; Status = [int]$r.StatusCode }
}
# 2. Upper-bound workload: concurrent rounds
$con = foreach ($round in 1..$Rounds) {
  $tasks = foreach ($i in 1..$Concurrent) { $http.PostAsync($url, (NewContent)) }
  $sw = [Diagnostics.Stopwatch]::StartNew()
  [void][Threading.Tasks.Task]::WaitAll([Threading.Tasks.Task[]]$tasks, 120000); $sw.Stop()
  foreach ($t in $tasks) { [pscustomobject]@{ Ms = $sw.Elapsed.TotalMilliseconds; Status = $(if ($t.IsCompleted -and -not $t.IsFaulted) { [int]$t.Result.StatusCode } else { 0 }) } }
}
# 3. Cancellation: the caller gives up after CancelAfterMs; then a fresh request must still succeed
$cts = New-Object Threading.CancellationTokenSource
$cts.CancelAfter($CancelAfterMs)
$cancelled = $false
$sw = [Diagnostics.Stopwatch]::StartNew()
try { [void]$http.PostAsync($url, (NewContent), $cts.Token).Result } catch { $cancelled = $true }
$sw.Stop()
$cancelText = if ($cancelled) { "cancelled by the caller after $CancelAfterMs ms" } else { "not exercised: the request finished in $([Math]::Round($sw.Elapsed.TotalMilliseconds,1)) ms, before $CancelAfterMs ms (choose -CancelAfterMs below the measured p50)" }
$after = [int]$http.PostAsync($url, (NewContent)).Result.StatusCode

function Counts($rows) { ($rows | Group-Object Status | Sort-Object Name | ForEach-Object { "$($_.Name) x$($_.Count)" }) -join ", " }
$seqMs = @($seq | Where-Object Status -eq 200 | ForEach-Object Ms)
$conMs = @($con | Where-Object Status -eq 200 | ForEach-Object Ms)
$p95 = [Math]::Round((Pct $seqMs 95), 1)
$budget = if ($BudgetP95Ms -gt 0) { if ($p95 -le $BudgetP95Ms) { "within approved p95 $BudgetP95Ms ms" } else { "OVER approved p95 $BudgetP95Ms ms" } } else { "no approved budget yet (D-03) - not assessed" }

$md = @("# P03 EL-K03 - EL-T21 workload measurement - $Environment", "",
  $(if ($Environment -eq "local-tool-check") { "> **Tool check only.** Local timings are NOT staging evidence and are not compared with release budgets." } else { "> Staging measurement against the approved budgets (D-03)." }), "",
  "- **Run:** $((Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm:ss')) UTC, API $ApiBase, quotation $QuotationId, window $StartDate - $EndDateExclusive (end exclusive)",
  "- **Workload:** $Sequential sequential; $Concurrent concurrent x $Rounds rounds; cancellation after $CancelAfterMs ms", "",
  "| Measure | Value |", "|---|---|",
  "| Sequential statuses | $(Counts $seq) |",
  "| Sequential latency p50 / p95 / max (ms) | $([Math]::Round((Pct $seqMs 50),1)) / $p95 / $([Math]::Round((Pct $seqMs 100),1)) |",
  "| Concurrent statuses (429 = rate limit) | $(Counts $con) |",
  "| Concurrent round time p50 / p95 / max (ms) | $([Math]::Round((Pct $conMs 50),1)) / $([Math]::Round((Pct $conMs 95),1)) / $([Math]::Round((Pct $conMs 100),1)) |",
  "| Caller cancellation | $cancelText |",
  "| Next request after the cancellation test | $after |",
  "| p95 against budget | $budget |")
[IO.File]::WriteAllText($outFile, ($md -join "`n") + "`n", (New-Object Text.UTF8Encoding $false))
Get-Content $outFile
