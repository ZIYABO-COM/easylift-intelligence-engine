# P04 Step 5 (EL-W04-05): the order performance endpoint checked directly against the running API (no browser).
# Disposable test environment only (easylift_intel_test). Passwords are asked at run time; nothing secret is stored.
#   A  no sign-in                                                      -> 401
#   B  Sales.RentalOrders.View only: the order opens ...               -> 200 (GET /rental-orders/{id})
#   C  ... but the preview is refused, naming the Intelligence permission -> 403, no result in the body
#   D  Intelligence permission only (no Sales.RentalOrders.View)       -> 404 not_found (same as a missing order)
#   E  narrow user, October order TP4-RO-50 (S09 shape)                -> 200 covered_alternate; no amounts; no invoice link
#   E5 narrow user (no Finance.Invoices.View): no invoice evidence at all in the answer (EL-W04-06 correction)
#   F  narrow user, October order TP4-RO-51 (S10b shape)               -> 200 verified_gap
#   F2 narrow user: the other order's invoice of the same customer is NOT listed (unlinkedInvoiceIds empty)
#   G4 admin (Finance.Invoices.View): the same invoice IS listed for TP4-RO-51
#   G  admin TP4-RO-50                                                 -> 200, invoice link present; amounts null (switch off)
#   H  admin, January 2027 order TP4-RO-01 (assessed today)            -> 200 period_open (the month has not ended)
#   I  admin unknown order -> 404 ; J bad body -> 400 ; K old stamp -> 409 ; L returned stamp -> 200 ; M no-store header
#   N  quotation preview regression (admin, TST-QT-0006)               -> 200
#   O  private clone host lines present (map + catalog + page)
# The 200 bodies are saved as docs/P04/evidence/api_*.json for the schema check (see the Step 5 instructions).
param(
  [string]$ApiBase = "http://localhost:5160/api",
  [string]$ClonePath = "C:\Users\nabee\Downloads\IE-Project\easylift-intelligence"
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$evDir = Join-Path $root "docs\P04\evidence"
New-Item -ItemType Directory -Force $evDir | Out-Null
$outFile = Join-Path $evDir "step5_api_checks.md"
$ro50 = "53000000-0000-4000-8000-000000000050"
$ro51 = "53000000-0000-4000-8000-000000000051"
$ro01 = "43000000-0000-4000-8000-000000000001"
$inv50 = "57000000-0000-4000-8000-000000000050"
$body = '{"kind":"order_performance_request","schemaVersion":"1.0"}'

$adminPw = Read-Host "Password of admin@easylift.local"
$testPw  = Read-Host "Password of the TST test users"

function Login($email, $pw) {
  $r = Invoke-RestMethod -Method Post -Uri "$ApiBase/auth/login" -ContentType "application/json" `
    -Body (@{ email = $email; password = $pw } | ConvertTo-Json)
  if (-not $r.data.token) { throw "STOP: login failed for $email" }
  $r.data.token
}
function Send($method, $url, $token, $json) {
  $headers = @{}
  if ($token) { $headers.Authorization = "Bearer $token" }
  try {
    if ($json) { $r = Invoke-WebRequest -Method $method -Uri $url -Headers $headers -ContentType "application/json" -Body $json -UseBasicParsing }
    else { $r = Invoke-WebRequest -Method $method -Uri $url -Headers $headers -UseBasicParsing }
    [pscustomobject]@{ Status = [int]$r.StatusCode; Body = $r.Content; Cache = "$($r.Headers['Cache-Control'])" }
  } catch {
    $status = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
    $text = "$($_.ErrorDetails.Message)"
    if (-not $text -and $_.Exception.Response) {
      try {
        $stream = $_.Exception.Response.GetResponseStream()
        if ($stream.CanSeek) { $stream.Position = 0 }
        $text = (New-Object System.IO.StreamReader($stream)).ReadToEnd()
      } catch { $text = "" }
    }
    [pscustomobject]@{ Status = $status; Body = $text; Cache = "" }
  }
}
function Preview($id, $token, $json) { Send "POST" "$ApiBase/intelligence/v1/rental-orders/$id/performance:preview" $token $json }
function Save($name, $resp) { if ($resp.Status -eq 200) { [IO.File]::WriteAllText((Join-Path $evDir $name), $resp.Body, (New-Object Text.UTF8Encoding $false)) } }
function FirstState($resp) { if ($resp.Body -match '"state"\s*:\s*"([a-z_]+)"') { $Matches[1] } else { "(none)" } }

$results = New-Object System.Collections.Generic.List[object]
function Check($id, $what, $expected, $actual, $note) {
  $results.Add([pscustomobject]@{ Id = $id; Check = $what; Expected = "$expected"; Actual = "$actual"
                                  Result = $(if ("$expected" -eq "$actual") { "Pass" } else { "FAIL" }); Note = "$note" })
}

$a = Preview $ro50 $null $body
Check "A" "No sign-in -> preview" 401 $a.Status ""

$orderOnly = Login "tst.orderonly@easylift.local" $testPw
$b = Send "GET" "$ApiBase/rental-orders/$ro50" $orderOnly $null
Check "B" "Order-only user -> GET rental order" 200 $b.Status "the order itself opens for this user"
$c = Preview $ro50 $orderOnly $body
$reqPerm = if ($c.Body -match '"requiredPermission"\s*:\s*"([^"]+)"') { $Matches[1] } else { "(none)" }
Check "C" "Order-only user (no Intelligence permission) -> preview" 403 $c.Status "requiredPermission: $reqPerm"
Check "C2" "403 names the Intelligence permission" "Intelligence.OrderPerformance.View" $reqPerm ""
Check "C3" "403 body contains no result" "False" "$($c.Body -match '"obligations"')" ""

$perfOnly = Login "tst.perfonly@easylift.local" $testPw
$d = Preview $ro50 $perfOnly $body
Check "D" "Intelligence-only user (no Sales.RentalOrders.View) -> preview" 404 $d.Status ""

$narrow = Login "tst.orderperf@easylift.local" $testPw
$e = Preview $ro50 $narrow $body
Save "api_RO50_narrow.json" $e
Check "E" "Narrow user, TP4-RO-50 -> preview" 200 $e.Status ""
Check "E2" "TP4-RO-50 state" "covered_alternate" (FirstState $e) ""
Check "E3" "Narrow: collections and costs withheld" "True" "$(($e.Body -match '"collections"\s*:\s*null') -and ($e.Body -match '"costs"\s*:\s*null'))" ""
Check "E4" "Narrow: no invoice link (no Finance.Invoices.View)" "False" "$($e.Body -match "/invoices/$inv50")" ""
Check "E5" "Narrow: no invoice evidence entry in the answer" "False" "$($e.Body -match '"kind"\s*:\s*"invoice"')" "EL-W04-06 correction"
$f = Preview $ro51 $narrow $body
Save "api_RO51_narrow.json" $f
Check "F" "Narrow user, TP4-RO-51 state" "verified_gap" (FirstState $f) "HTTP $($f.Status)"
Check "F2" "Narrow: invoices of other orders of the customer not listed" "True" "$($f.Body -match '"unlinkedInvoiceIds"\s*:\s*\[\s*\]')" "EL-W04-06 correction"

$admin = Login "admin@easylift.local" $adminPw
$g = Preview $ro50 $admin $body
Save "api_RO50_admin.json" $g
Check "G" "Admin, TP4-RO-50 -> preview" 200 $g.Status ""
Check "G2" "Admin: invoice link present" "True" "$($g.Body -match "/invoices/$inv50")" ""
Check "G3" "Admin: amounts null while the approval switch is off (default)" "True" "$($g.Body -match '"collections"\s*:\s*null')" ""
$g4 = Preview $ro51 $admin $body
Save "api_RO51_admin.json" $g4
Check "G4" "Admin (invoice view): unlinked invoice of the customer listed for TP4-RO-51" "True" "$($g4.Body -match '"unlinkedInvoiceIds"\s*:\s*\[\s*"E')" "HTTP $($g4.Status)"
$h = Preview $ro01 $admin $body
Save "api_RO01_admin.json" $h
Check "H" "Admin, TP4-RO-01 (January 2027, assessed today) state" "period_open" (FirstState $h) "HTTP $($h.Status)"

$i = Preview "43000000-0000-4000-8000-0000000000ff" $admin $body
Check "I" "Admin, unknown order -> preview" 404 $i.Status ""
$j = Preview $ro50 $admin '{"kind":"order_performance_request","schemaVersion":"1.0","customerName":"x"}'
Check "J" "Admin, unknown field -> preview" 400 $j.Status ""
$k = Preview $ro50 $admin '{"kind":"order_performance_request","schemaVersion":"1.0","expectedStamp":"2000-01-01T00:00:00Z"}'
Check "K" "Admin, old stamp -> preview" 409 $k.Status ""
$stamp = if ($g.Body -match '"stamp"\s*:\s*"([^"]+)"') { $Matches[1] } else { "" }
$l = Preview $ro50 $admin ('{"kind":"order_performance_request","schemaVersion":"1.0","expectedStamp":"' + $stamp + '"}')
Check "L" "Admin, returned stamp -> preview" 200 $l.Status "stamp $stamp"
Check "M" "200 answer is not cached" "no-store" $g.Cache ""

$qBody = '{"kind":"quotation_assessment_request","schemaVersion":"1.0","expectedRevision":0,"scenario":{"startDate":"2027-01-01","endDateExclusive":"2027-01-20"}}'
$n = Send "POST" "$ApiBase/intelligence/v1/quotations/40000000-0000-4000-8000-000000000006/assessments:preview" $admin $qBody
Check "N" "Quotation preview regression (admin, TST-QT-0006)" 200 $n.Status ""

$map = Join-Path $ClonePath "EasyLift-Server\EasyLift.Application\Common\Permissions\EndpointPermissionMap.cs"
$cat = Join-Path $ClonePath "EasyLift-Server\EasyLift.Application\Common\Permissions\PermissionCatalog.cs"
$page = Join-Path $ClonePath "EasyLift-Client\src\pages\orders\RentalOrderDetailPage.tsx"
$mapOk = (Select-String -Path $map -Pattern 'IntelligenceRentalOrders\.Preview.*Intelligence\.OrderPerformance\.View' | Measure-Object).Count
$catOk = (Select-String -Path $cat -Pattern 'Intelligence\.OrderPerformance\.View' | Measure-Object).Count
$pageOk = (Select-String -Path $page -Pattern 'OrderPerformancePanel' | Measure-Object).Count
Check "O" "Clone host lines (map / catalog / page)" "1/1/2" "$mapOk/$catOk/$pageOk" ""

$md = @("# P04 Step 5 - Order performance endpoint (direct API)", "",
        "Run: $((Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm:ss')) UTC, API $ApiBase, disposable database easylift_intel_test", "",
        "| Id | Check | Expected | Actual | Result | Note |", "|---|---|---|---|---|---|")
foreach ($r in $results) { $md += "| $($r.Id) | $($r.Check) | $($r.Expected) | $($r.Actual) | $($r.Result) | $($r.Note.Replace('|','/')) |" }
[IO.File]::WriteAllText($outFile, ($md -join "`n") + "`n", (New-Object Text.UTF8Encoding $false))
$results | Format-Table Id, Expected, Actual, Result -AutoSize
"Report: $outFile"
if ($results.Result -contains "FAIL") { exit 1 }
