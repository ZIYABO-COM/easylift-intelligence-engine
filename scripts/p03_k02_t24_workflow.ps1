# P03 EL-W03-02 (EL-K02): EL-T24 native quotation workflow regression with intelligence OFF, ON and UNAVAILABLE.
# Uses only the isolated fixture quotations from 18_test_fixture_workflow_quotes.sql (disposable database).
#   -Mode off          API started with Intelligence__Enabled=false      (quotation TST-QT-0101) - this run is the BASELINE
#   -Mode on           API with Intelligence__Enabled=true, evaluator up (quotation TST-QT-0102)
#   -Mode unavailable  API with Intelligence__Enabled=true, evaluator STOPPED (quotation TST-QT-0103)
# Steps (same in every mode): the ERP's own actions and role checks on quotation detail, sales review, sales approval,
# final approval, conversion to a rental order and rental order detail. Users without the ERP permission try each
# action first. In modes on / unavailable every result must equal the baseline (off) run.
# Passwords are asked at run time; nothing secret is stored or written to the report.
param(
  [Parameter(Mandatory = $true)][ValidateSet("off", "on", "unavailable")][string]$Mode,
  [string]$ApiBase = "http://localhost:5160/api"
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$evDir = Join-Path $root "docs\P03\evidence"
New-Item -ItemType Directory -Force -Path $evDir | Out-Null
$outMd = Join-Path $evDir "k02_t24_workflow_$Mode.md"
$outJson = Join-Path $evDir "k02_t24_workflow_$Mode.json"
$baselineJson = Join-Path $evDir "k02_t24_workflow_off.json"
$quoteByMode = @{ off = "40000000-0000-4000-8000-000000000101"; on = "40000000-0000-4000-8000-000000000102"; unavailable = "40000000-0000-4000-8000-000000000103" }
$numberByMode = @{ off = "TST-QT-0101"; on = "TST-QT-0102"; unavailable = "TST-QT-0103" }
$q = $quoteByMode[$Mode]
$previewQuote = "40000000-0000-4000-8000-000000000001"
$previewBody = '{"kind":"quotation_assessment_request","schemaVersion":"1.0","expectedRevision":0,"scenario":{"startDate":"2027-01-10","endDateExclusive":"2027-01-20"}}'

if ($Mode -ne "off" -and -not (Test-Path $baselineJson)) { throw "STOP: run -Mode off first (the baseline is missing: $baselineJson)" }

$adminPw = Read-Host "Password of admin@easylift.local"
$testPw  = Read-Host "Password of the TST test users (tst.viewer / tst.quoteonly)"

function Login($email, $pw) {
  $r = Invoke-RestMethod -Method Post -Uri "$ApiBase/auth/login" -ContentType "application/json" `
    -Body (@{ email = $email; password = $pw } | ConvertTo-Json)
  if (-not $r.data.token) { throw "STOP: login failed for $email" }
  @{ Authorization = "Bearer $($r.data.token)" }
}
function Send($method, $url, $headers, $json) {
  try {
    if ($null -ne $json) { $r = Invoke-WebRequest -Method $method -Uri $url -Headers $headers -ContentType "application/json" -Body $json -UseBasicParsing -TimeoutSec 30 }
    else { $r = Invoke-WebRequest -Method $method -Uri $url -Headers $headers -UseBasicParsing -TimeoutSec 30 }
    [pscustomobject]@{ Status = [int]$r.StatusCode; Body = $r.Content }
  } catch {
    $status = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
    [pscustomobject]@{ Status = $status; Body = "" }
  }
}
function StatusField($body) {
  if ($body -match '"status"\s*:\s*"?([A-Za-z0-9]+)"?') { $Matches[1] } else { "(none)" }
}

$admin = Login "admin@easylift.local" $adminPw
$viewer = Login "tst.viewer@easylift.local" $testPw        # role: Intelligence preview only
$quoteOnly = Login "tst.quoteonly@easylift.local" $testPw  # role: Sales.Quotations.View only

$steps = New-Object System.Collections.Generic.List[object]
function Step($id, $what, $expectedOff, $actual) {
  $steps.Add([pscustomobject]@{ Id = $id; Step = $what; ExpectedOff = "$expectedOff"; Actual = "$actual" })
}

# W0 - which intelligence state is this run in (the only step that differs by design)
$w0 = (Send "POST" "$ApiBase/intelligence/v1/quotations/$previewQuote/assessments:preview" $admin $previewBody).Status
$expectedW0 = @{ off = 404; on = 200; unavailable = 503 }[$Mode]

$qUrl = "$ApiBase/quotations/$q"
$w1 = Send "GET" $qUrl $admin $null
Step "W1" "Admin opens the quotation (detail)" "200" $w1.Status
Step "W1s" "Quotation status before the workflow" "0 or Draft" (StatusField $w1.Body)
Step "W2" "Intelligence-only user submits for sales review" "403" (Send "POST" "$qUrl/submit-for-sales-review" $viewer "").Status
Step "W3" "Admin submits for sales review" "200" (Send "POST" "$qUrl/submit-for-sales-review" $admin "").Status
Step "W4" "Quote-only user sales-approves" "403" (Send "POST" "$qUrl/sales-approve" $quoteOnly '{"remarks":"TST"}').Status
Step "W5" "Admin sales-approves" "200" (Send "POST" "$qUrl/sales-approve" $admin '{"remarks":"TST P03 EL-T24"}').Status
Step "W6" "Quote-only user final-approves" "403" (Send "POST" "$qUrl/admin-final-approve" $quoteOnly '{"remarks":"TST"}').Status
Step "W7" "Admin final-approves" "200" (Send "POST" "$qUrl/admin-final-approve" $admin '{"remarks":"TST P03 EL-T24"}').Status
$convertBody = '{"rateBasis":0,"rentalStartDate":"2027-03-01T00:00:00Z","rentalEndDate":"2027-03-10T00:00:00Z","plannedReturnDate":null,"operationsOwnerId":null,"installationRequired":false}'
Step "W8" "Intelligence-only user converts to a rental order" "403" (Send "POST" "$qUrl/convert-to-rental-order" $viewer $convertBody).Status
$w9 = Send "POST" "$qUrl/convert-to-rental-order" $admin $convertBody
Step "W9" "Admin converts to a rental order" "200" $w9.Status
$orderId = if ($w9.Body -match '"data"\s*:\s*"([0-9a-fA-F-]{36})"') { $Matches[1] } else { $null }
Step "W10" "Admin converts the same quotation again (must be refused)" "400" (Send "POST" "$qUrl/convert-to-rental-order" $admin $convertBody).Status
if ($orderId) {
  Step "W11" "Admin opens the new rental order (detail)" "200" (Send "GET" "$ApiBase/rental-orders/$orderId" $admin $null).Status
  Step "W12" "Quote-only user opens the new rental order (ERP map: RentalOrders.GetById = any signed-in user)" "200" (Send "GET" "$ApiBase/rental-orders/$orderId" $quoteOnly $null).Status
} else {
  Step "W11" "Admin opens the new rental order (detail)" "200" "no order id"
  Step "W12" "Quote-only user opens the new rental order (ERP map: RentalOrders.GetById = any signed-in user)" "200" "no order id"
}
$w13 = Send "GET" $qUrl $admin $null
Step "W13" "Quotation status after conversion" "6 or Converted" (StatusField $w13.Body)

# Results: off = against the expected ERP behaviour; on / unavailable = against the off baseline
$baseline = @{}
if ($Mode -ne "off") { (Get-Content -Raw $baselineJson | ConvertFrom-Json) | ForEach-Object { $baseline[$_.Id] = $_.Actual } }
$rows = foreach ($s in $steps) {
  if ($Mode -eq "off") {
    $ok = if ($s.ExpectedOff -match " or ") { ($s.ExpectedOff -split " or ") -contains $s.Actual } else { $s.ExpectedOff -eq $s.Actual }
    $exp = $s.ExpectedOff
  } else {
    $exp = $baseline[$s.Id]; $ok = ("$exp" -eq "$($s.Actual)")
  }
  [pscustomobject]@{ Id = $s.Id; Step = $s.Step; Expected = $exp; Actual = $s.Actual; Result = $(if ($ok) { "Pass" } else { "FAIL" }) }
}
$w0Row = [pscustomobject]@{ Id = "W0"; Step = "Intelligence preview state (differs by design)"; Expected = $expectedW0; Actual = $w0; Result = $(if ("$expectedW0" -eq "$w0") { "Pass" } else { "FAIL" }) }
$all = @($w0Row) + @($rows)

($steps | Select-Object Id, Actual | ConvertTo-Json) | Set-Content -Encoding UTF8 $outJson
$basis = if ($Mode -eq "off") { "expected ERP behaviour (this run is the baseline)" } else { "the baseline run (mode off, k02_t24_workflow_off.json)" }
$md = @("# P03 EL-K02 - EL-T24 native workflow regression - mode ``$Mode``", "",
        "- **Run:** $((Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm:ss')) UTC, API $ApiBase, disposable database easylift_intel_test",
        "- **Isolated fixture:** $($numberByMode[$Mode]) (``18_test_fixture_workflow_quotes.sql``); rental order created: $(if ($orderId) { 'yes' } else { 'no' })",
        "- **Compared with:** $basis",
        "- **Summary:** $(@($all | Where-Object Result -eq 'Pass').Count) passed, $(@($all | Where-Object Result -ne 'Pass').Count) failed", "",
        "| Id | Step | Expected | Actual | Result |", "|---|---|---|---|---|")
foreach ($r in $all) { $md += "| $($r.Id) | $($r.Step) | $($r.Expected) | $($r.Actual) | $($r.Result) |" }
[IO.File]::WriteAllText($outMd, ($md -join "`n") + "`n", (New-Object Text.UTF8Encoding $false))
$all | Format-Table Id, Expected, Actual, Result -AutoSize
"Report: $outMd"
if ($all.Result -contains "FAIL") { exit 1 }
