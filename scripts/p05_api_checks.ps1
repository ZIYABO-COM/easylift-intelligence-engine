# P05 Step 5 (EL-W05-05): the order extension endpoint checked directly against the running API (no browser).
# Disposable test environment only (easylift_intel_test, fixtures 28 + 29). Passwords are asked at run time.
# Valid for a run between 11 Dec 2026 and 31 Jan 2027 (oracle dates, EL-S11_oracle_cases.json).
#   A   no sign-in                                                   -> 401
#   B   tst.orderonly (Sales.RentalOrders.View only)                 -> 403 naming Intelligence.OrderExtension.View
#   C   tst.extonly (extension permission, no order view)            -> 404 (same as a missing order)
#   D*  tst.extnarrow, EL-S11 (TP5-RO-01): conflict 10-15 Feb (6 days), identity withheld, no links, no history
#   E*  tst.extbroad, EL-S11: shortened to 9 Feb, replacement TP5-U01R, history shown, unit link present
#   F*  tst.extbroad, oracle cases C02 - C15 (outcome and first line state / reason); F-C10c-e only used evidence (G-P05-08)
#   G   tst.extnarrow, C09 supplier unit without sub-rental view      -> conditional (supplier_cover_unconfirmed)
#   H*  R01 / R02 not assessable, R03 400, R04 409, current stamp 200, unknown order 404, no-store header
#   I*  R10: three previews, same answer, order stamp unchanged (EL-T17)
#   J   admin, EL-S11: identity withheld while the switch is off (default)
#   K*  regression: P04 order performance (TP4-RO-50) and P01 quotation (TST-QT-0006) previews -> 200
#   L   private clone host lines present (map + catalog + page)
#   R06 only with -IdentitySwitchOn (API restarted with Intelligence__OrderExtension__OtherOrderIdentityApproved=true):
#       tst.extbroad sees TP5-RO-02 + link, never the customer
# The 200 bodies are saved as docs/P05/evidence/api_*.json for the schema check (see the Step 5 instructions).
param(
  [string]$ApiBase = "http://localhost:5160/api",
  [string]$ClonePath = "C:\Users\nabee\Downloads\IE-Project\easylift-intelligence",
  [switch]$IdentitySwitchOn
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$evDir = Join-Path $root "docs\P05\evidence"
New-Item -ItemType Directory -Force $evDir | Out-Null
$outFile = Join-Path $evDir $(if ($IdentitySwitchOn) { "step5_api_checks_identity_on.md" } else { "step5_api_checks.md" })
function OrderId([int]$n) { "f5400000-0000-4000-8000-{0:D12}" -f $n }
function Body([string]$day, [string]$stamp) {
  $s = if ($stamp) { '"' + $stamp + '"' } else { 'null' }
  '{"kind":"order_extension_request","schemaVersion":"1.0","expectedStamp":' + $s + ',"proposedLastDay":"' + $day + '"}'
}
$ro01 = OrderId 1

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
function Preview($id, $token, $json) { Send "POST" "$ApiBase/intelligence/v1/rental-orders/$id/extension:preview" $token $json }
function Save($name, $resp) { if ($resp.Status -eq 200) { [IO.File]::WriteAllText((Join-Path $evDir $name), $resp.Body, (New-Object Text.UTF8Encoding $false)) } }
function J($resp) { if ($resp.Status -eq 200) { $resp.Body | ConvertFrom-Json } else { $null } }
# P $obj "lines.0.conflicts.0.days" -> the value ($null for a JSON null), or "(none)" when the object or a step is
# missing (never stops the script, so a failed call shows as FAIL instead of an error).
function P($obj, [string]$path) {
  $cur = $obj
  foreach ($part in $path.Split('.')) {
    if ($null -eq $cur) { return "(none)" }
    if ($part -match '^\d+$') { $arr = @($cur); if ([int]$part -ge $arr.Count) { return "(none)" }; $cur = $arr[[int]$part] }
    else { $cur = $cur.PSObject.Properties[$part].Value }
  }
  return $cur
}
function Strip($text) { ($text -replace '"correlationId"\s*:\s*"[^"]+"', '' -replace '"assessedAt"\s*:\s*"[^"]+"', '' -replace '"observedAt"\s*:\s*"[^"]+"', '') }

$results = New-Object System.Collections.Generic.List[object]
function Check($id, $what, $expected, $actual, $note) {
  $results.Add([pscustomobject]@{ Id = $id; Check = $what; Expected = "$expected"; Actual = "$actual"
                                  Result = $(if ("$expected" -eq "$actual") { "Pass" } else { "FAIL" }); Note = "$note" })
}

if ($IdentitySwitchOn) {
  $broad = Login "tst.extbroad@easylift.local" $testPw
  $r6 = Preview $ro01 $broad (Body "2027-02-15" $null)
  Save "api_C01_broad_identity_on.json" $r6
  $x = J $r6
  $ref = if ($x) { (P $x "lines.0.conflicts.0.reference") } else { $null }
  Check "R06" "Identity switch ON: conflicting order number shown" "TP5-RO-02" "$((P $ref "orderNumber"))" "HTTP $($r6.Status)"
  Check "R06b" "Identity switch ON: link to that order" ("/rental-orders/" + (OrderId 2)) "$((P $ref "href"))" ""
  Check "R06c" "Identity switch ON: customer never shown" "False" "$($r6.Body -match 'TSTP05')" ""
  Check "R06d" "Identity switch ON: no identity-withheld limitation" "False" "$((P $x "limitations") -contains 'other_order_identity_withheld')" ""
} else {
  $a = Preview $ro01 $null (Body "2027-02-15" $null)
  Check "A" "No sign-in -> preview" 401 $a.Status ""

  $orderOnly = Login "tst.orderonly@easylift.local" $testPw
  $b = Preview $ro01 $orderOnly (Body "2027-02-15" $null)
  $reqPerm = if ($b.Body -match '"requiredPermission"\s*:\s*"([^"]+)"') { $Matches[1] } else { "(none)" }
  Check "B" "Order-only user (no extension permission) -> preview" 403 $b.Status ""
  Check "B2" "403 names the extension permission" "Intelligence.OrderExtension.View" $reqPerm ""
  Check "B3" "403 body contains no result" "False" "$($b.Body -match '"lines"')" ""

  $extOnly = Login "tst.extonly@easylift.local" $testPw
  $c = Preview $ro01 $extOnly (Body "2027-02-15" $null)
  Check "C" "Extension-only user (no Sales.RentalOrders.View) -> preview" 404 $c.Status ""

  $narrow = Login "tst.extnarrow@easylift.local" $testPw
  $d = Preview $ro01 $narrow (Body "2027-02-15" $null)
  Save "api_C01_narrow.json" $d
  $x = J $d
  Check "D" "Narrow, EL-S11 -> outcome" "conflict_confirmed" "$((P $x "outcome"))" "HTTP $($d.Status)"
  Check "D2" "Narrow, EL-S11 -> conflict 10-15 Feb, 6 days" "2027-02-10/2027-02-16/6" "$((P $x "lines.0.conflicts.0.overlap.startDate"))/$((P $x "lines.0.conflicts.0.overlap.endDateExclusive"))/$((P $x "lines.0.conflicts.0.days"))" ""
  Check "D3" "Narrow: other order identity withheld (level A)" "True" "$(($null -eq (P $x "lines.0.conflicts.0.reference")) -and ((P $x "limitations") -contains 'other_order_identity_withheld'))" ""
  Check "D4" "Narrow: other order number / customer not in the answer" "False" "$($d.Body -match 'TP5-RO-02|TSTP05|f5400000-0000-4000-8000-000000000002')" ""
  Check "D5" "Narrow: no equipment link, history not in scope" "True" "$(($null -eq (P $x "lines.0.unit.href")) -and ((P $x "history.availability") -eq 'not_in_scope'))" ""
  Check "D6" "Narrow: scenario labelled not saved" "proposed_extension_not_saved" "$((P $x "order.scenario"))" ""

  $broad = Login "tst.extbroad@easylift.local" $testPw
  $e = Preview $ro01 $broad (Body "2027-02-15" $null)
  Save "api_C01_broad.json" $e
  $x = J $e
  Check "E" "Broad, EL-S11 -> outcome" "conflict_confirmed" "$((P $x "outcome"))" "HTTP $($e.Status)"
  Check "E2" "Broad: shortened extension to 9 Feb (9 days)" "2027-02-09/9" "$((P $x "alternatives.shortenedExtension.proposedLastDay"))/$((P $x "alternatives.shortenedExtension.additionalDays"))" ""
  Check "E3" "Broad: replacement candidate" "TP5-U01R" "$((P $x "alternatives.replacements.0.candidates.0.code"))" ""
  Check "E4" "Broad: history from P04 shown" "shown" "$((P $x "history.availability"))" "counts: $((P $x "history.billingCounts") | ConvertTo-Json -Compress)"
  Check "E5" "Broad: equipment link present" "True" "$((P $x "lines.0.unit.href") -like '/equipment/*')" ""
  Check "E6" "Broad: identity still withheld (switch off)" "True" "$($null -eq (P $x "lines.0.conflicts.0.reference"))" ""
  $stamp = "$((P $x "order.stamp"))"

  $cases = @(
    @{ Id = "C02"; N = 3;  Outcome = "conditional";        Reason = "provisional_hold_overlaps" },
    @{ Id = "C03"; N = 5;  Outcome = "no_conflict_found";  Reason = "" },
    @{ Id = "C04"; N = 7;  Outcome = "conflict_confirmed"; Reason = "confirmed_commitment_overlaps" },
    @{ Id = "C05"; N = 9;  Outcome = "no_conflict_found";  Reason = "" },
    @{ Id = "C06"; N = 11; Outcome = "conditional";        Reason = "release_not_evidenced" },
    @{ Id = "C07"; N = 13; Outcome = "conditional";        Reason = "release_not_evidenced" },
    @{ Id = "C08"; N = 15; Outcome = "conditional";        Reason = "supplier_cover_unconfirmed" },
    @{ Id = "C09"; N = 16; Outcome = "no_conflict_found";  Reason = "" },
    @{ Id = "C10"; N = 17; Outcome = "conflict_confirmed"; Reason = "confirmed_commitment_overlaps" },
    @{ Id = "C11"; N = 20; Outcome = "not_assessable";     Reason = "order_is_draft" },
    @{ Id = "C12"; N = 21; Outcome = "not_assessable";     Reason = "order_ended" },
    @{ Id = "C13"; N = 22; Outcome = "not_assessable";     Reason = "line_not_assessable" },
    @{ Id = "C14"; N = 23; Outcome = "no_conflict_found";  Reason = "" },
    @{ Id = "C15"; N = 25; Outcome = "no_conflict_found";  Reason = "" }
  )
  foreach ($k in $cases) {
    $r = Preview (OrderId $k.N) $broad (Body "2027-02-15" $null)
    Save "api_$($k.Id)_broad.json" $r
    $x = J $r
    $reason = if ($x) { ((P $x "outcomeReasons") -join ",") } else { "" }
    Check "F-$($k.Id)" "Broad, oracle $($k.Id) -> outcome / reason" "$($k.Outcome)/$($k.Reason)" "$((P $x "outcome"))/$reason" "HTTP $($r.Status)"
  }
  $c04 = J (Preview (OrderId 7) $broad (Body "2027-02-15" $null))
  Check "F-C04b" "C04: one conflict day (15 Feb), shortened to 14 Feb" "1/2027-02-14" "$((P $c04 "lines.0.conflicts.0.days"))/$((P $c04 "alternatives.shortenedExtension.proposedLastDay"))" ""
  $c10 = J (Preview (OrderId 17) $broad (Body "2027-02-15" $null))
  Check "F-C10b" "C10: no eligible replacement (other unit booked 12-20 Feb)" "True" "$((P $c10 "alternatives.replacements.0.noneFound"))" ""
  # EL-W05-05 review section 6 (G-P05-08): unused evaluator input (ineligible candidate + its booking) is not published.
  Check "F-C10c" "C10 broad: only evidence used by the result (order, line, unit, 1 booking)" "order,order_line,unit,other_order_line" "$((@(P $c10 "evidence") | ForEach-Object { $_.kind }) -join ',')" "G-P05-08"
  Check "F-C10d" "C10 broad: ineligible unit TP5-U10R not in the answer" "False" "$((ConvertTo-Json $c10 -Depth 20) -match 'TP5-U10R')" "G-P05-08"

  $c10n = J (Preview (OrderId 17) $narrow (Body "2027-02-15" $null))
  Check "F-C10e" "C10 narrow: only evidence used by the result" "order,order_line,unit,other_order_line" "$((@(P $c10n "evidence") | ForEach-Object { $_.kind }) -join ',')" "G-P05-08"
  $g = Preview (OrderId 16) $narrow (Body "2027-02-15" $null)
  $x = J $g
  Check "G" "Narrow (no sub-rental view), C09 supplier unit" "conditional/supplier_cover_unconfirmed" "$((P $x "outcome"))/$((P $x "outcomeReasons") -join ',')" "HTTP $($g.Status)"

  $h1 = J (Preview $ro01 $broad (Body "2027-01-31" $null))
  Check "H1" "R01: proposed day = current last day" "not_assessable/proposed_not_after_current_end" "$($h1.outcome)/$($h1.outcomeReasons -join ',')" ""
  $h2 = J (Preview $ro01 $broad (Body "2028-02-02" $null))
  Check "H2" "R02: more than 366 extra days" "not_assessable/extension_too_long" "$($h2.outcome)/$($h2.outcomeReasons -join ',')" ""
  $h3 = Preview $ro01 $broad (Body "15/02/2027" $null)
  Check "H3" "R03: malformed date -> 400" 400 $h3.Status ""
  $h3b = Preview $ro01 $broad '{"kind":"order_extension_request","schemaVersion":"1.0","proposedLastDay":"2027-02-15","unitRate":1}'
  Check "H3b" "R03: unknown field -> 400" 400 $h3b.Status ""
  $h4 = Preview $ro01 $broad (Body "2027-02-15" "2000-01-01T00:00:00Z")
  Check "H4" "R04: old stamp -> 409" 409 $h4.Status ""
  $h5 = Preview $ro01 $broad (Body "2027-02-15" $stamp)
  Check "H5" "Current stamp -> 200" 200 $h5.Status "stamp $stamp"
  $h6 = Preview "f5400000-0000-4000-8000-0000000000ff" $broad (Body "2027-02-15" $null)
  Check "H6" "Unknown order -> 404" 404 $h6.Status ""
  Check "H7" "200 answer is not cached" "no-store" $e.Cache ""

  $i1 = Preview $ro01 $broad (Body "2027-02-15" $null)
  $i2 = Preview $ro01 $broad (Body "2027-02-09" $null)
  $i3 = Preview $ro01 $broad (Body "2027-02-15" $null)
  Check "I" "R10: same day -> same answer (apart from IDs and times)" "True" "$((Strip $i1.Body) -eq (Strip $i3.Body))" ""
  $x2 = J $i2
  Check "I2" "R10: the offered shorter day (9 Feb) has no conflict" "no_conflict_found" "$((P $x2 "outcome"))" ""
  Check "I3" "R10 / EL-T17: order stamp unchanged after the previews" $stamp "$((J $i3).order.stamp)" "the order was not changed"

  $admin = Login "admin@easylift.local" $adminPw
  $jr = Preview $ro01 $admin (Body "2027-02-15" $null)
  Save "api_C01_admin.json" $jr
  Check "J" "Admin, EL-S11: identity withheld while the switch is off" "True" "$($null -eq (P (J $jr) "lines.0.conflicts.0.reference"))" "HTTP $($jr.Status)"

  $k1 = Send "POST" "$ApiBase/intelligence/v1/rental-orders/53000000-0000-4000-8000-000000000050/performance:preview" $admin '{"kind":"order_performance_request","schemaVersion":"1.0"}'
  Check "K1" "P04 regression: order performance TP4-RO-50" 200 $k1.Status ""
  $qBody = '{"kind":"quotation_assessment_request","schemaVersion":"1.0","expectedRevision":0,"scenario":{"startDate":"2027-01-01","endDateExclusive":"2027-01-20"}}'
  $k2 = Send "POST" "$ApiBase/intelligence/v1/quotations/40000000-0000-4000-8000-000000000006/assessments:preview" $admin $qBody
  Check "K2" "P01/P02 regression: quotation preview TST-QT-0006" 200 $k2.Status ""

  $map = Join-Path $ClonePath "EasyLift-Server\EasyLift.Application\Common\Permissions\EndpointPermissionMap.cs"
  $cat = Join-Path $ClonePath "EasyLift-Server\EasyLift.Application\Common\Permissions\PermissionCatalog.cs"
  $page = Join-Path $ClonePath "EasyLift-Client\src\pages\orders\RentalOrderDetailPage.tsx"
  $mapOk = (Select-String -Path $map -Pattern 'IntelligenceOrderExtension\.Preview.*Intelligence\.OrderExtension\.View' | Measure-Object).Count
  $catOk = (Select-String -Path $cat -Pattern 'Intelligence\.OrderExtension\.View' | Measure-Object).Count
  $pageOk = (Select-String -Path $page -Pattern 'OrderExtensionPanel' | Measure-Object).Count
  Check "L" "Clone host lines (map / catalog / page)" "1/1/2" "$mapOk/$catOk/$pageOk" ""
}

$md = @("# P05 Step 5 - Order extension endpoint (direct API)" + $(if ($IdentitySwitchOn) { " - identity switch ON" } else { "" }), "",
        "Run: $((Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm:ss')) UTC, API $ApiBase, disposable database easylift_intel_test", "",
        "| Id | Check | Expected | Actual | Result | Note |", "|---|---|---|---|---|---|")
foreach ($r in $results) { $md += "| $($r.Id) | $($r.Check) | $($r.Expected) | $($r.Actual) | $($r.Result) | $($r.Note.Replace('|','/')) |" }
[IO.File]::WriteAllText($outFile, ($md -join "`n") + "`n", (New-Object Text.UTF8Encoding $false))
$results | Format-Table Id, Expected, Actual, Result -AutoSize
"Report: $outFile"
if ($results.Result -contains "FAIL") { exit 1 }
