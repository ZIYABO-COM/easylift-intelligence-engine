# P05 Step 6 regression (EL-W05-06): EL-T17 unchanged business records + repeated / concurrent previews of the order
# extension check. Same method as p01_step6_regression.ps1 (P01 - P04). Works ONLY against easylift_intel_test.
#   -Mode on              feature on, evaluator up: repeated + concurrent previews, all oracle orders, 409 / 400 / 404,
#                         P04 order performance and P01 quotation previews inside the measured period
#   -Mode evaluator-down  feature on, evaluator stopped: every extension preview must be 503
#   -Mode feature-off     API started with dev_start_api.ps1 -Off: every extension preview must be 404
# In every mode: the existing ERP rental order API keeps working and the business records are unchanged (EL-T17:
# row count + md5 of every row of 10 tables, and the database-wide write counters, before / after).
# Secrets come only from environment variables (dev_test_env.ps1):
#   EL_TEST_ADMIN_EMAIL, EL_TEST_ADMIN_PASSWORD   test admin of the disposable database
#   EL_PG_ADMIN_PW                                postgres password, used ONLY for the snapshot in a READ-ONLY session
param(
  [Parameter(Mandatory = $true)][ValidateSet("on", "evaluator-down", "feature-off")][string]$Mode,
  [string]$ApiBase = "http://localhost:5160/api",
  [int]$Repeat = 20,
  [int]$Parallel = 10,
  [string]$Psql = "C:\Program Files\PostgreSQL\18\bin\psql.exe"
)
$ErrorActionPreference = "Stop"
foreach ($v in "EL_TEST_ADMIN_EMAIL", "EL_TEST_ADMIN_PASSWORD", "EL_PG_ADMIN_PW") {
  if (-not [Environment]::GetEnvironmentVariable($v)) { throw "STOP: set `$env:$v first (dot-source scripts\dev_test_env.ps1)" }
}
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$snapshotSql = Join-Path $root "integration\db\postgres\p05_state_snapshot.sql"
$evDir = Join-Path $root "docs\P05\evidence"
New-Item -ItemType Directory -Force $evDir | Out-Null
$outFile = Join-Path $evDir "step6_regression_$Mode.md"
function OrderId([int]$n) { "f5400000-0000-4000-8000-{0:D12}" -f $n }
$ro01 = OrderId 1
$results = New-Object System.Collections.Generic.List[object]
function Check($id, $what, $expected, $actual) {
  $ok = "$expected" -eq "$actual"
  $results.Add([pscustomobject]@{ Id = $id; Check = $what; Expected = "$expected"; Actual = "$actual"; Result = $(if ($ok) { "Pass" } else { "FAIL" }) })
}

function Snapshot {
  # Read-only session and stop on the first error, so a failed snapshot can never pass silently.
  $env:PGPASSWORD = $env:EL_PG_ADMIN_PW
  $env:PGOPTIONS = "-c default_transaction_read_only=on"
  $lines = & $Psql -h localhost -p 5432 -U postgres -d easylift_intel_test -v ON_ERROR_STOP=1 -At -F "|" -f $snapshotSql
  $code = $LASTEXITCODE
  Remove-Item Env:PGPASSWORD; Remove-Item Env:PGOPTIONS
  if ($code -ne 0) { throw "STOP: snapshot query failed (psql exit code $code)" }
  $map = [ordered]@{}
  foreach ($l in $lines) { $p = $l.Split("|"); if ($p.Count -ge 3) { $map[$p[0]] = "$($p[1])|$($p[2])" } }
  if ($map.Count -ne 11) { throw "STOP: snapshot returned $($map.Count) of 11 lines" }
  $map
}

# 1. Sign in before the first snapshot (the login is not inside the measured period).
$login = Invoke-RestMethod -Method Post -Uri "$ApiBase/auth/login" -ContentType "application/json" `
  -Body (@{ email = $env:EL_TEST_ADMIN_EMAIL; password = $env:EL_TEST_ADMIN_PASSWORD } | ConvertTo-Json)
$token = $login.data.token
if (-not $token) { throw "STOP: login failed" }

Add-Type -AssemblyName System.Net.Http
$http = New-Object System.Net.Http.HttpClient
$http.Timeout = [TimeSpan]::FromSeconds(30)
$http.DefaultRequestHeaders.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", $token)

function Body([string]$day, [string]$stamp) {
  $s = if ($stamp) { '"' + $stamp + '"' } else { 'null' }
  '{"kind":"order_extension_request","schemaVersion":"1.0","expectedStamp":' + $s + ',"proposedLastDay":"' + $day + '"}'
}
function StartPost($url, $body) {
  $content = New-Object System.Net.Http.StringContent($body, [Text.Encoding]::UTF8, "application/json")
  $http.PostAsync($url, $content)
}
function StartPreview($id, $body) { StartPost "$ApiBase/intelligence/v1/rental-orders/$id/extension:preview" $body }
function ReadResponse($task) {
  $r = $task.Result
  [pscustomobject]@{ Status = [int]$r.StatusCode; Json = $r.Content.ReadAsStringAsync().Result }
}
function Decision($json) {
  $o = $json | ConvertFrom-Json
  $lines = foreach ($l in $o.lines) { "$($l.state)/" + (($l.conflicts | ForEach-Object { "$($_.overlap.startDate)-$($_.overlap.endDateExclusive)" }) -join "+") }
  $cands = foreach ($r in $o.alternatives.replacements) { ($r.candidates | ForEach-Object { $_.code }) -join "+" }
  "$($o.outcome);" + ($lines -join ",") + ";" + "$($o.alternatives.shortenedExtension.proposedLastDay);" + ($cands -join ",") + ";" + (($o.evidence | ForEach-Object { $_.kind }) -join "+")
}
function ErpGet($id) { [int]$http.GetAsync("$ApiBase/rental-orders/$id").Result.StatusCode }

$expectedStatus = @{ "on" = 200; "evaluator-down" = 503; "feature-off" = 404 }[$Mode]

# 2. State before (wait: PostgreSQL reports write counters a few seconds late).
Start-Sleep -Seconds 12
$before = Snapshot
Check "R0" "Existing ERP rental order API (GET /rental-orders/{id}) before" 200 (ErpGet $ro01)

# 3. Repeated previews (one after another).
$seq = @()
for ($i = 1; $i -le $Repeat; $i++) { $seq += ReadResponse (StartPreview $ro01 (Body "2027-02-15" $null)) }
Check "R1" "$Repeat repeated previews TP5-RO-01 (15 Feb 2027): every status" $expectedStatus (($seq | ForEach-Object { $_.Status } | Sort-Object -Unique) -join ",")
if ($Mode -eq "on") {
  $decisions = @($seq | ForEach-Object { Decision $_.Json } | Sort-Object -Unique)
  Check "R2" "Repeated previews: number of different decisions" 1 $decisions.Count
  Check "R3" "Decision (EL-S11)" "conflict_confirmed;conflict_confirmed/2027-02-10-2027-02-16;2027-02-09;TP5-U01R;order+order_line+unit+other_order_line+unit" $decisions[0]
}

# 4. Concurrent previews (all sent at the same time).
$tasks = @(); for ($i = 1; $i -le $Parallel; $i++) { $tasks += StartPreview $ro01 (Body "2027-02-15" $null) }
[System.Threading.Tasks.Task]::WaitAll([System.Threading.Tasks.Task[]]$tasks)
$par = $tasks | ForEach-Object { ReadResponse $_ }
Check "R4" "$Parallel concurrent previews: every status" $expectedStatus (($par | ForEach-Object { $_.Status } | Sort-Object -Unique) -join ",")

if ($Mode -eq "on") {
  $all = @($seq + $par | ForEach-Object { Decision $_.Json } | Sort-Object -Unique)
  Check "R5" "Concurrent + repeated previews: number of different decisions" 1 $all.Count
  $statuses = foreach ($n in 1, 3, 5, 7, 9, 11, 13, 15, 16, 17, 20, 21, 22, 23, 25) { (ReadResponse (StartPreview (OrderId $n) (Body "2027-02-15" $null))).Status }
  Check "R6" "Every oracle order (C01 - C15) previewed once: every status" 200 (($statuses | Sort-Object -Unique) -join ",")
  Check "R7" "Shorter day 9 Feb on TP5-RO-01" "no_conflict_found" (((ReadResponse (StartPreview $ro01 (Body "2027-02-09" $null))).Json | ConvertFrom-Json).outcome)
  Check "R8" "Stale stamp" 409 (ReadResponse (StartPreview $ro01 (Body "2027-02-15" "2000-01-01T00:00:00Z"))).Status
  Check "R9" "Invalid request body" 400 (ReadResponse (StartPreview $ro01 '{"kind":"not_a_request"}')).Status
  Check "R10" "Unknown order" 404 (ReadResponse (StartPreview "f5400000-0000-4000-8000-0000000000ff" (Body "2027-02-15" $null))).Status
  $p04 = ReadResponse (StartPost "$ApiBase/intelligence/v1/rental-orders/53000000-0000-4000-8000-000000000050/performance:preview" '{"kind":"order_performance_request","schemaVersion":"1.0"}')
  Check "R11" "P04 order performance preview TP4-RO-50 (regression, same period)" 200 $p04.Status
  $q = ReadResponse (StartPost "$ApiBase/intelligence/v1/quotations/40000000-0000-4000-8000-000000000006/assessments:preview" '{"kind":"quotation_assessment_request","schemaVersion":"1.0","expectedRevision":0,"scenario":{"startDate":"2027-01-01","endDateExclusive":"2027-01-20"}}')
  Check "R12" "P01 / P02 quotation preview TST-QT-0006 (regression, same period)" 200 $q.Status
}

# 5. State after (wait so the write counters of every API session are reported).
Start-Sleep -Seconds 12
Check "R13" "Existing ERP rental order API (GET /rental-orders/{id}) after" 200 (ErpGet $ro01)
$after = Snapshot
Check "T17n" "EL-T17 snapshot lines before / after" "11/11" "$($before.Count)/$($after.Count)"
foreach ($k in $before.Keys) { Check "T17" "EL-T17 unchanged: $k (rows|checksum)" $before[$k] $after[$k] }

# 6. Report.
$failed = @($results | Where-Object { $_.Result -ne "Pass" }).Count
$md = @("# P05 Step 6 regression - mode ``$Mode``", "",
  "- **Run:** $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')",
  "- **API:** $ApiBase (disposable database ``easylift_intel_test``); EL-T17 snapshot as ``postgres`` in a read-only session (``default_transaction_read_only=on``, ``ON_ERROR_STOP``), 10 tables + write counters",
  "- **Requests:** $Repeat repeated + $Parallel concurrent extension previews of TP5-RO-01$(if ($Mode -eq 'on') { ', every oracle order, shorter day, stale / invalid / unknown cases, P04 and quotation previews' })",
  "- **Summary:** $($results.Count - $failed) passed, $failed failed", "",
  "| ID | Check | Expected | Actual | Result |", "|---|---|---|---|---|")
$md += $results | ForEach-Object { "| $($_.Id) | $($_.Check) | ``$($_.Expected)`` | ``$($_.Actual)`` | $($_.Result) |" }
[IO.File]::WriteAllText($outFile, ($md -join "`n") + "`n", (New-Object Text.UTF8Encoding $false))
$results | Format-Table Id, Result, Check -AutoSize | Out-String -Width 200
"Report: $outFile"
"SUMMARY: $($results.Count - $failed) passed, $failed failed"
