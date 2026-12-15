# P06 Step 5 regression (EL-W06-05): EL-T17 unchanged business records + repeated / concurrent queue queries and the
# dependency-failure modes. Same method as p05_step6_regression.ps1. Works ONLY against easylift_intel_test.
#   -Mode on              feature on, evaluator up: repeated + concurrent queries give the same list; P01 / P02, P04 and
#                         P05 previews inside the measured period
#   -Mode evaluator-down  feature on, evaluator stopped: every queue query is 503 (never an empty list)
#   -Mode feature-off     API started with dev_start_api.ps1 -Off: every queue query is 404
# In every mode: the existing ERP rental order API keeps working and the business records are unchanged (EL-T17:
# row count + md5 of every row of 10 tables, and the database-wide write counters, before / after;
# integration/db/postgres/p05_state_snapshot.sql, read-only session).
# Secrets come only from environment variables (dev_test_env.ps1):
#   EL_TEST_ADMIN_EMAIL, EL_TEST_ADMIN_PASSWORD   test admin of the disposable database
#   EL_PG_ADMIN_PW                                postgres password, used ONLY for the snapshot in a READ-ONLY session
param(
  [Parameter(Mandatory = $true)][ValidateSet("on", "evaluator-down", "feature-off")][string]$Mode,
  [string]$ApiBase = "http://localhost:5160/api",
  [int]$Repeat = 10,
  [int]$Parallel = 5,
  [string]$Psql = "C:\Program Files\PostgreSQL\18\bin\psql.exe"
)
$ErrorActionPreference = "Stop"
foreach ($v in "EL_TEST_ADMIN_EMAIL", "EL_TEST_ADMIN_PASSWORD", "EL_PG_ADMIN_PW") {
  if (-not [Environment]::GetEnvironmentVariable($v)) { throw "STOP: set `$env:$v first (dot-source scripts\dev_test_env.ps1)" }
}
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$snapshotSql = Join-Path $root "integration\db\postgres\p05_state_snapshot.sql"
$evDir = Join-Path $root "docs\P06\evidence"
New-Item -ItemType Directory -Force $evDir | Out-Null
$outFile = Join-Path $evDir "step5_regression_$Mode.md"
$ro2 = "62000000-0000-4000-8000-000000000002"
$results = New-Object System.Collections.Generic.List[object]
function Check($id, $what, $expected, $actual) {
  $ok = "$expected" -eq "$actual"
  $results.Add([pscustomobject]@{ Id = $id; Check = $what; Expected = "$expected"; Actual = "$actual"; Result = $(if ($ok) { "Pass" } else { "FAIL" }) })
}

function Snapshot {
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

$login = Invoke-RestMethod -Method Post -Uri "$ApiBase/auth/login" -ContentType "application/json" `
  -Body (@{ email = $env:EL_TEST_ADMIN_EMAIL; password = $env:EL_TEST_ADMIN_PASSWORD } | ConvertTo-Json)
$token = $login.data.token
if (-not $token) { throw "STOP: login failed" }

Add-Type -AssemblyName System.Net.Http
$http = New-Object System.Net.Http.HttpClient
$http.Timeout = [TimeSpan]::FromSeconds(90)
$http.DefaultRequestHeaders.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", $token)
$queueBody = '{"kind":"portfolio_queue_request","schemaVersion":"1.0","filters":{"anchorTypes":[],"reviewerFunctions":[]},"pageSize":20,"pageToken":null}'

function StartPost($url, $body) {
  $content = New-Object System.Net.Http.StringContent($body, [Text.Encoding]::UTF8, "application/json")
  $http.PostAsync($url, $content)
}
function StartQueue { StartPost "$ApiBase/intelligence/v1/portfolio-queue:query" $queueBody }
function ReadResponse($task) {
  $r = $task.Result
  [pscustomobject]@{ Status = [int]$r.StatusCode; Json = $r.Content.ReadAsStringAsync().Result }
}
# The decision content of a page: positions, anchors, findings, counts, completeness (no IDs, times or token).
function Decision($json) {
  $o = $json | ConvertFrom-Json
  $g = foreach ($x in $o.groups) { "$($x.position):$($x.anchor.number):$($x.decisionDate):" + (($x.findings | ForEach-Object { "$($_.code)/$($_.nextCheck)" }) -join "+") }
  ($g -join ",") + ";" + ($o.counts | ConvertTo-Json -Compress) + ";" + ($o.completeness | ConvertTo-Json -Compress)
}
function ErpGet($id) { [int]$http.GetAsync("$ApiBase/rental-orders/$id").Result.StatusCode }

$expectedStatus = @{ "on" = 200; "evaluator-down" = 503; "feature-off" = 404 }[$Mode]

Start-Sleep -Seconds 12
$before = Snapshot
Check "R0" "Existing ERP rental order API (GET /rental-orders/{id}) before" 200 (ErpGet $ro2)

$seq = @()
for ($i = 1; $i -le $Repeat; $i++) { $seq += ReadResponse (StartQueue) }
Check "R1" "$Repeat repeated queue queries: every status" $expectedStatus (($seq | ForEach-Object { $_.Status } | Sort-Object -Unique) -join ",")
if ($Mode -eq "on") {
  $decisions = @($seq | ForEach-Object { Decision $_.Json } | Sort-Object -Unique)
  Check "R2" "Repeated queries: number of different lists" 1 $decisions.Count
  Check "R3" "The list contains TP6-RO-02 (verified gap) and not TP6-RO-01" "True/False" "$($decisions[0] -match ':TP6-RO-02:')/$($decisions[0] -match ':TP6-RO-01:')"
}
if ($Mode -eq "evaluator-down") {
  $codes = @($seq | ForEach-Object { ($_.Json | ConvertFrom-Json).code } | Sort-Object -Unique)
  Check "R2d" "Evaluator down: problem code (never an empty list)" "temporarily_unavailable" ($codes -join ",")
}

$tasks = @(); for ($i = 1; $i -le $Parallel; $i++) { $tasks += StartQueue }
[System.Threading.Tasks.Task]::WaitAll([System.Threading.Tasks.Task[]]$tasks)
$par = $tasks | ForEach-Object { ReadResponse $_ }
Check "R4" "$Parallel concurrent queue queries: every status" $expectedStatus (($par | ForEach-Object { $_.Status } | Sort-Object -Unique) -join ",")

if ($Mode -eq "on") {
  $allDecisions = @($seq + $par | ForEach-Object { Decision $_.Json } | Sort-Object -Unique)
  Check "R5" "Concurrent + repeated queries: number of different lists" 1 $allDecisions.Count
  $p04 = ReadResponse (StartPost "$ApiBase/intelligence/v1/rental-orders/53000000-0000-4000-8000-000000000050/performance:preview" '{"kind":"order_performance_request","schemaVersion":"1.0"}')
  Check "R6" "P04 order performance preview TP4-RO-50 (same period)" 200 $p04.Status
  $q = ReadResponse (StartPost "$ApiBase/intelligence/v1/quotations/40000000-0000-4000-8000-000000000006/assessments:preview" '{"kind":"quotation_assessment_request","schemaVersion":"1.0","expectedRevision":0,"scenario":{"startDate":"2027-01-01","endDateExclusive":"2027-01-20"}}')
  Check "R7" "P01 / P02 quotation preview TST-QT-0006 (same period)" 200 $q.Status
  $e = ReadResponse (StartPost "$ApiBase/intelligence/v1/rental-orders/f5400000-0000-4000-8000-000000000001/extension:preview" '{"kind":"order_extension_request","schemaVersion":"1.0","expectedStamp":null,"proposedLastDay":"2027-02-15"}')
  Check "R8" "P05 extension preview TP5-RO-01 (same period)" 200 $e.Status
}

Start-Sleep -Seconds 12
Check "R9" "Existing ERP rental order API (GET /rental-orders/{id}) after" 200 (ErpGet $ro2)
$after = Snapshot
Check "T17n" "EL-T17 snapshot lines before / after" "11/11" "$($before.Count)/$($after.Count)"
foreach ($k in $before.Keys) { Check "T17" "EL-T17 unchanged: $k (rows|checksum)" $before[$k] $after[$k] }

$failed = @($results | Where-Object { $_.Result -ne "Pass" }).Count
$md = @("# P06 Step 5 regression - mode ``$Mode``", "",
  "- **Run:** $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')",
  "- **API:** $ApiBase (disposable database ``easylift_intel_test``); EL-T17 snapshot as ``postgres`` in a read-only session (``default_transaction_read_only=on``, ``ON_ERROR_STOP``), 10 tables + write counters",
  "- **Requests:** $Repeat repeated + $Parallel concurrent queue queries (admin, page 1)$(if ($Mode -eq 'on') { ', P01 / P02, P04 and P05 previews' })",
  "- **Summary:** $($results.Count - $failed) passed, $failed failed", "",
  "| ID | Check | Expected | Actual | Result |", "|---|---|---|---|---|")
$md += $results | ForEach-Object { "| $($_.Id) | $($_.Check) | ``$($_.Expected)`` | ``$($_.Actual)`` | $($_.Result) |" }
[IO.File]::WriteAllText($outFile, ($md -join "`n") + "`n", (New-Object Text.UTF8Encoding $false))
$results | Where-Object { $_.Result -ne "Pass" } | Format-Table Id, Check, Expected, Actual -AutoSize | Out-String -Width 200
"Report: $outFile"
"SUMMARY: $($results.Count - $failed) passed, $failed failed"
