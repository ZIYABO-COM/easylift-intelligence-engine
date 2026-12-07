# P01 Step 6 regression (EL-T02, EL-T17). Works ONLY against the disposable database easylift_intel_test.
#   -Mode on              feature on, evaluator up: repeated + concurrent previews, 409, no-dates case
#   -Mode evaluator-down  feature on, evaluator stopped: every preview must be 503
#   -Mode feature-off     server Intelligence:Enabled=false: every preview must be 404
# In every mode: the existing ERP quotation API keeps working, and the ERP state is unchanged (EL-T17).
# Secrets come only from environment variables:
#   EL_TEST_ADMIN_EMAIL, EL_TEST_ADMIN_PASSWORD   test admin of the disposable database
#   EL_PG_ADMIN_PW                                password of postgres on the disposable database, used ONLY for the
#                                                 EL-T17 state snapshot in a READ-ONLY session (P03 F-P03-06: since the
#                                                 G-P02-09 column grants the reader cannot read whole rows, and the
#                                                 snapshot had silently returned nothing)
param(
  [Parameter(Mandatory = $true)][ValidateSet("on", "evaluator-down", "feature-off")][string]$Mode,
  [string]$ApiBase = "http://localhost:5160/api",
  [int]$Repeat = 20,
  [int]$Parallel = 10,
  [string]$Psql = "C:\Program Files\PostgreSQL\18\bin\psql.exe",
  # P02 Step 6: the same runtime regression is repeated at P02 closure; the report can go to another evidence folder.
  [string]$EvidenceDir = "docs\P01\evidence",
  [string]$ReportPrefix = "step6_regression"
)
$ErrorActionPreference = "Stop"
foreach ($v in "EL_TEST_ADMIN_EMAIL", "EL_TEST_ADMIN_PASSWORD", "EL_PG_ADMIN_PW") {
  if (-not [Environment]::GetEnvironmentVariable($v)) { throw "STOP: set `$env:$v first" }
}
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$snapshotSql = Join-Path $root "integration\db\postgres\04_state_snapshot.sql"
$outFile = Join-Path $root (Join-Path $EvidenceDir "$($ReportPrefix)_$Mode.md")
$qt1 = "40000000-0000-4000-8000-000000000001"
$qt5 = "40000000-0000-4000-8000-000000000005"
$results = New-Object System.Collections.Generic.List[object]
function Check($id, $what, $expected, $actual) {
  $ok = "$expected" -eq "$actual"
  $results.Add([pscustomobject]@{ Id = $id; Check = $what; Expected = "$expected"; Actual = "$actual"; Result = $(if ($ok) { "Pass" } else { "FAIL" }) })
}

function Snapshot {
  # Read-only session (PGOPTIONS) and stop on the first error (ON_ERROR_STOP), so a failed snapshot can never pass silently.
  $env:PGPASSWORD = $env:EL_PG_ADMIN_PW
  $env:PGOPTIONS = "-c default_transaction_read_only=on"
  $lines = & $Psql -h localhost -p 5432 -U postgres -d easylift_intel_test -v ON_ERROR_STOP=1 -At -F "|" -f $snapshotSql
  $code = $LASTEXITCODE
  Remove-Item Env:PGPASSWORD; Remove-Item Env:PGOPTIONS
  if ($code -ne 0) { throw "STOP: snapshot query failed (psql exit code $code)" }
  $map = [ordered]@{}
  foreach ($l in $lines) { $p = $l.Split("|"); if ($p.Count -ge 3) { $map[$p[0]] = "$($p[1])|$($p[2])" } }
  if ($map.Count -ne 7) { throw "STOP: snapshot returned $($map.Count) of 7 lines" }
  $map
}

# 1. Sign in (before the first snapshot, so the login itself is not inside the measured period).
$login = Invoke-RestMethod -Method Post -Uri "$ApiBase/auth/login" -ContentType "application/json" `
  -Body (@{ email = $env:EL_TEST_ADMIN_EMAIL; password = $env:EL_TEST_ADMIN_PASSWORD } | ConvertTo-Json)
$token = $login.data.token
if (-not $token) { throw "STOP: login failed" }

Add-Type -AssemblyName System.Net.Http
$http = New-Object System.Net.Http.HttpClient
$http.Timeout = [TimeSpan]::FromSeconds(30)
$http.DefaultRequestHeaders.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", $token)

function Body($revision, $withDates) {
  $b = '{"kind":"quotation_assessment_request","schemaVersion":"1.0","expectedRevision":' + $revision
  if ($withDates) { $b += ',"scenario":{"startDate":"2027-01-10","endDateExclusive":"2027-01-20"}' }
  $b + '}'
}
function StartPreview($id, $body) {
  $content = New-Object System.Net.Http.StringContent($body, [Text.Encoding]::UTF8, "application/json")
  $http.PostAsync("$ApiBase/intelligence/v1/quotations/$id/assessments:preview", $content)
}
function ReadResponse($task) {
  $r = $task.Result
  [pscustomobject]@{ Status = [int]$r.StatusCode; Json = $r.Content.ReadAsStringAsync().Result }
}
function Decision($json) {
  $o = $json | ConvertFrom-Json
  $rows = foreach ($p in $o.plans) { foreach ($c in $p.coverage) { "$($c.requirementKey)/$($c.interval.startUtc)/$($c.interval.endUtcExclusive)/$($c.verifiedUnits)/$($c.conditionalUnits)" } }
  "$($o.assessmentState);" + (($o.plans | ForEach-Object { $_.state }) -join ",") + ";" + ($rows -join ";")
}
function ErpGet($id) { [int]$http.GetAsync("$ApiBase/quotations/$id").Result.StatusCode }

$expectedStatus = @{ "on" = 200; "evaluator-down" = 503; "feature-off" = 404 }[$Mode]

# 2. State before. Wait first: PostgreSQL reports write counters a few seconds late (the login above may write).
Start-Sleep -Seconds 12
$before = Snapshot
Check "R0" "Existing ERP quotation API (GET /quotations/{id}) before" 200 (ErpGet $qt1)

# 3. Repeated previews (one after another).
$seq = @()
for ($i = 1; $i -le $Repeat; $i++) { $seq += ReadResponse (StartPreview $qt1 (Body 0 $true)) }
Check "R1" "$Repeat repeated previews TST-QT-0001 (10-20 Jan 2027): every status" $expectedStatus (($seq | ForEach-Object { $_.Status } | Sort-Object -Unique) -join ",")
if ($Mode -eq "on") {
  $decisions = $seq | ForEach-Object { Decision $_.Json } | Sort-Object -Unique
  Check "R2" "Repeated previews: number of different decisions" 1 @($decisions).Count
  Check "R3" "Decision" "assessed;conditional" ((@($decisions)[0] -split ";")[0..1] -join ";")
}

# 4. Concurrent previews (all sent at the same time).
$tasks = @(); for ($i = 1; $i -le $Parallel; $i++) { $tasks += StartPreview $qt1 (Body 0 $true) }
[System.Threading.Tasks.Task]::WaitAll([System.Threading.Tasks.Task[]]$tasks)
$par = $tasks | ForEach-Object { ReadResponse $_ }
Check "R4" "$Parallel concurrent previews: every status" $expectedStatus (($par | ForEach-Object { $_.Status } | Sort-Object -Unique) -join ",")
if ($Mode -eq "on") {
  $all = @($seq + $par | ForEach-Object { Decision $_.Json } | Sort-Object -Unique)
  Check "R5" "Concurrent + repeated previews: number of different decisions" 1 $all.Count
  $noDates = ReadResponse (StartPreview $qt1 (Body 0 $false))
  Check "R6" "No dates (EL-T06): status / plan state" "200/insufficient_evidence" "$($noDates.Status)/$((($noDates.Json | ConvertFrom-Json).plans | Select-Object -First 1).state)"
  $stale = ReadResponse (StartPreview $qt1 (Body 5 $true))
  Check "R7" "Stale expected revision (EL-T05)" 409 $stale.Status
  $other = ReadResponse (StartPreview $qt5 (Body 0 $true))
  Check "R8" "TST-QT-0005 (no unit selected): status / plan state" "200/insufficient_evidence" "$($other.Status)/$((($other.Json | ConvertFrom-Json).plans | Select-Object -First 1).state)"
  $bad = ReadResponse (StartPreview $qt1 '{"kind":"not_a_request"}')
  Check "R10" "Invalid request body" 400 $bad.Status
  $unknown = ReadResponse (StartPreview "40000000-0000-4000-8000-0000000000ff" (Body 0 $true))
  Check "R11" "Unknown quotation" 404 $unknown.Status
  $badDates = ReadResponse (StartPreview $qt1 '{"kind":"quotation_assessment_request","schemaVersion":"1.0","expectedRevision":0,"scenario":{"startDate":"2027-01-20","endDateExclusive":"2027-01-10"}}')
  Check "R12" "Invalid dates (end before start)" 400 $badDates.Status
}

# 5. State after (wait so the database write counters of every API session are reported).
Start-Sleep -Seconds 12
Check "R9" "Existing ERP quotation API (GET /quotations/{id}) after" 200 (ErpGet $qt1)
$after = Snapshot
Check "T17n" "EL-T17 snapshot lines before / after" "7/7" "$($before.Count)/$($after.Count)"
foreach ($k in $before.Keys) { Check "T17" "EL-T17 unchanged: $k (rows|checksum)" $before[$k] $after[$k] }

# 6. Report.
$failed = @($results | Where-Object { $_.Result -ne "Pass" }).Count
$md = @("# P01 Step 6 regression - mode ``$Mode``", "",
  "- **Run:** $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')",
  "- **API:** $ApiBase (disposable database ``easylift_intel_test``); EL-T17 snapshot as ``postgres`` in a read-only session (``default_transaction_read_only=on``, ``ON_ERROR_STOP``)",
  "- **Requests:** $Repeat repeated + $Parallel concurrent previews of TST-QT-0001$(if ($Mode -eq 'on') { ', plus no-dates, stale-revision, TST-QT-0005, invalid-body, unknown-quotation and invalid-dates cases' })",
  "- **Summary:** $($results.Count - $failed) passed, $failed failed", "",
  "| ID | Check | Expected | Actual | Result |", "|---|---|---|---|---|")
$md += $results | ForEach-Object { "| $($_.Id) | $($_.Check) | ``$($_.Expected)`` | ``$($_.Actual)`` | $($_.Result) |" }
[IO.File]::WriteAllText($outFile, ($md -join "`n") + "`n", (New-Object Text.UTF8Encoding $false))
$results | Format-Table Id, Result, Check -AutoSize | Out-String -Width 200
"Report: $outFile"
"SUMMARY: $($results.Count - $failed) passed, $failed failed"
