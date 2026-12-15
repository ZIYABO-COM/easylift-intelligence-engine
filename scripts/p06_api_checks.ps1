# P06 Step 5 (EL-W06-05): the review queue endpoint checked directly against the running API (no browser).
# Disposable test environment only (easylift_intel_test, grants 30 + fixtures 31). Passwords are asked at run time.
# Valid for a run until 31 Dec 2026 (Valid Until of the TP6 open quotations).
#   A   no sign-in -> 401 ; B tst.orderperf (no queue permission) -> 403 naming Intelligence.PortfolioQueue.View
#   C   tst.queueonly -> 200 no_sources_in_scope (Q03), never an empty queue
#   D*  tst.queuebroad, all pages: TP6-RO-02 verified gap (Finance) before TP6-QT-01 (dates_unverified, Sales, valid_until);
#       TP6-RO-01 omitted; selection negatives absent (S01 - S03); latest revision only; counts = assessed set; partial
#       (bound reached); no customer / amount / unit / invoice text; links server-built; no-store; paging continuous
#   E*  tst.queuenarrow: no order source (not queried, not counted); TP6-QT-01 group identical to broad (EL-T31 / S14)
#   F*  filters: reviewer function Finance; anchor type Quotation (a filter, not missing access) (Q15 / Q16)
#   G*  paging at 7: consecutive positions, no repeat, identical counts on every page (S13)
#   H*  tokens: another caller (S09), other filters (S10), modified / random token (S12) -> 400, nothing returned
#   I*  400 for unknown field / page size 21 ; J repeated queries identical (S06)
#   K*  regression: P04 TP4-RO-50, P01 / P02 TST-QT-0006, P05 TP5-RO-01 -> 200
#   L   private clone host lines present (map + catalog + client route / navigation)
# The 200 bodies are saved as docs/P06/evidence/api_*.json for the schema check (scripts/p06_check_evidence.py).
param(
  [string]$ApiBase = "http://localhost:5160/api",
  [string]$ClonePath = "C:\Users\nabee\Downloads\IE-Project\easylift-intelligence"
)
$ErrorActionPreference = "Stop"
Set-StrictMode -Off
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$evDir = Join-Path $root "docs\P06\evidence"
New-Item -ItemType Directory -Force $evDir | Out-Null
$outFile = Join-Path $evDir "step5_api_checks.md"
function QId([int]$n) { "61000000-0000-4000-8000-{0:D12}" -f $n }
function OId([int]$n) { "62000000-0000-4000-8000-{0:D12}" -f $n }
# $token is untyped on purpose: a [string] parameter turns $null into "" (an empty token, which the API rightly rejects).
function Body([string[]]$types = @(), [string[]]$functions = @(), [int]$size = 20, $token = $null) {
  if ([string]::IsNullOrEmpty($token)) { $token = $null }
  @{ kind = "portfolio_queue_request"; schemaVersion = "1.0"; pageSize = $size; pageToken = $token
     filters = @{ anchorTypes = @($types); reviewerFunctions = @($functions) } } | ConvertTo-Json -Depth 5 -Compress
}

$adminPw = Read-Host "Password of admin@easylift.local"
$testPw  = Read-Host "Password of the TST test users"

# The ERP rate-limits sign-in: on 429 wait and try again (up to 4 times), so the 6 sign-ins of this script never stop it.
function Login($email, $pw) {
  for ($try = 1; $try -le 5; $try++) {
    try {
      $r = Invoke-RestMethod -Method Post -Uri "$ApiBase/auth/login" -ContentType "application/json" `
        -Body (@{ email = $email; password = $pw } | ConvertTo-Json)
      if (-not $r.data.token) { throw "STOP: login failed for $email" }
      return $r.data.token
    } catch {
      $code = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
      if ($code -ne 429 -or $try -eq 5) { throw }
      Write-Host "  sign-in rate limit (429) for $email - waiting 65 s (try $try of 5)" -ForegroundColor Yellow
      Start-Sleep -Seconds 65
    }
  }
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
function Queue($token, $json) { Send "POST" "$ApiBase/intelligence/v1/portfolio-queue:query" $token $json }
function Save($name, $resp) { if ($resp.Status -eq 200) { [IO.File]::WriteAllText((Join-Path $evDir $name), $resp.Body, (New-Object Text.UTF8Encoding $false)) } }
function J($resp) { if ($resp.Status -eq 200) { $resp.Body | ConvertFrom-Json } else { $null } }
function Strip($text) { ($text -replace '"correlationId"\s*:\s*"[^"]+"', '' -replace '"assessedAt"\s*:\s*"[^"]+"', '' -replace '"nextPageToken"\s*:\s*"[^"]+"', '') }
# All pages of one caller and filter set: returns the pages and the groups in order.
function AllPages($token, [string[]]$types = @(), [string[]]$functions = @(), [int]$size = 20, [string]$savePrefix = $null) {
  $pages = @(); $groups = @(); $next = $null; $n = 0
  do {
    $n++
    $r = Queue $token (Body $types $functions $size $next)
    if ($savePrefix) { Save "api_${savePrefix}_p$n.json" $r }
    $x = J $r
    if (-not $x) { break }
    $pages += $x; $groups += @($x.groups)
    $next = $x.page.nextPageToken
  } while ($next -and $n -lt 10)
  [pscustomobject]@{ Pages = $pages; Groups = $groups; Last = $r }
}
function GroupOf($all, $number) { @($all.Groups | Where-Object { $_.anchor.number -eq $number }) }
function Codes($g) { (@($g.findings) | ForEach-Object { "$($_.code)/$($_.nextCheck)/$($_.reviewerFunction)" }) -join "," }

$results = New-Object System.Collections.Generic.List[object]
function Check($id, $what, $expected, $actual, $note) {
  $results.Add([pscustomobject]@{ Id = $id; Check = $what; Expected = "$expected"; Actual = "$actual"
                                  Result = $(if ("$expected" -eq "$actual") { "Pass" } else { "FAIL" }); Note = "$note" })
}

# A / B / C - authentication, permission, no source
$a = Queue $null (Body)
Check "A" "No sign-in -> queue" 401 $a.Status ""
$orderPerf = Login "tst.orderperf@easylift.local" $testPw
$b = Queue $orderPerf (Body)
$reqPerm = if ($b.Body -match '"requiredPermission"\s*:\s*"([^"]+)"') { $Matches[1] } elseif ($b.Body -match 'Intelligence\.PortfolioQueue\.View') { "Intelligence.PortfolioQueue.View" } else { "(none)" }
Check "B" "User without the queue permission -> 403" 403 $b.Status ""
Check "B2" "403 names the queue permission; no list in the body" "Intelligence.PortfolioQueue.View/False" "$reqPerm/$($b.Body -match '"groups"')" ""
$queueOnly = Login "tst.queueonly@easylift.local" $testPw
$c = Queue $queueOnly (Body)
Save "api_Q03_queueonly.json" $c
$x = J $c
Check "C" "Queue permission only -> no_sources_in_scope, nothing listed (Q03)" "no_sources_in_scope/0" "$($x.completeness.state)/$(@($x.groups).Count)" "HTTP $($c.Status)"

# D - broad caller, every page
$broad = Login "tst.queuebroad@easylift.local" $testPw
$all = AllPages $broad @() @() 20 "broad"
$p1 = $all.Pages | Select-Object -First 1
Check "D0" "Broad caller, first page -> 200" 200 $(if ($all.Pages.Count) { 200 } else { $all.Last.Status }) "$(if (-not $all.Pages.Count) { $all.Last.Body })"
$ro2 = @(GroupOf $all "TP6-RO-02")
$qt1 = @(GroupOf $all "TP6-QT-01")
Check "D1" "TP6-RO-02 (O2): one finding verified_gap / check_billing_record / Finance" "verified_gap/check_billing_record/finance" "$(Codes ($ro2 | Select-Object -First 1))" ""
Check "D1b" "TP6-RO-02 link built by the server; decision basis" "/rental-orders/$(OId 2)/earliest_actionable_period" "$($ro2[0].anchor.link)/$($ro2[0].decisionDateBasis)" ""
Check "D2" "TP6-RO-01 (O1, alternate coverage, next check none) is not listed" 0 $(@(GroupOf $all "TP6-RO-01").Count) ""
Check "D3" "TP6-QT-01 (real undated path): dates_unverified / confirm_requirements / Sales" "dates_unverified/confirm_requirements/sales" "$(Codes ($qt1 | Select-Object -First 1))" ""
Check "D3b" "TP6-QT-01 decision date = Valid Until (labelled), rev 0, Sent" "2026-12-31/valid_until/0/Sent" "$($qt1[0].decisionDate)/$($qt1[0].decisionDateBasis)/$($qt1[0].anchor.revision)/$($qt1[0].anchor.status)" ""
Check "D4" "Order of EL-S12: TP6-RO-02 before TP6-QT-01" "True" "$($ro2.Count -eq 1 -and $qt1.Count -eq 1 -and $ro2[0].position -lt $qt1[0].position)" "positions $($ro2[0].position) / $($qt1[0].position)"
$qt3 = @(GroupOf $all "TP6-QT-03-R1")
$qt5 = @(GroupOf $all "TP6-QT-05-R1")
Check "D5" "Latest revision only: TP6-QT-03 rev 1 and TP6-QT-05 rev 1, once each" "1:/quotations/$(QId 4)|1:/quotations/$(QId 6)" "$($qt3.Count):$($qt3[0].anchor.link)|$($qt5.Count):$($qt5[0].anchor.link)" "S01"
$neg = @($all.Groups | Where-Object { $_.anchor.number -in @("TP6-QT-02", "TP6-QT-07", "TP6-QT-08", "TP6-QT-09", "TP6-RO-03", "TP6-RO-04") -or $_.anchor.link -in @("/quotations/$(QId 3)", "/quotations/$(QId 5)") }).Count
Check "D6" "Selection negatives absent (Converted, Revised, older revision, Sales type, deleted, expired, Draft / deleted order)" 0 $neg "S01 - S03"
Check "D7" "Counts basis and completeness (25 TP6-QB quotations exceed the bound)" "assessed_candidate_set/partial/True" "$($p1.counts.basis)/$($p1.completeness.state)/$($p1.completeness.boundReached)" "found >= assessed $($p1.completeness.candidatesAssessed)"
Check "D8" "Limitations" "True" "$(('rules_unconfirmed','bound_reached','quotation_dates_not_stored' | Where-Object { $p1.limitations -contains $_ }).Count -eq 3)" "$($p1.limitations -join ',')"
$positions = @($all.Groups | ForEach-Object { $_.position })
Check "D9" "Paging at 20: positions 1..N without gap or repeat; N = counts.groups" "True" "$((($positions -join ',') -eq ((1..[Math]::Max(1, $positions.Count)) -join ',')) -and $positions.Count -eq $p1.counts.groups)" "$($positions.Count) groups on $($all.Pages.Count) page(s)"
$broadText = ($all.Pages | ConvertTo-Json -Depth 20)
Check "D10" "No customer, amount, unit, invoice or free text in the answer" "False" "$($broadText -match 'TSTP06|TST customer|35000|36000|36750|TP6-INV|TP6-U0|TP6 queue')" "S04 / P06-B1"
Check "D11" "200 answer is not cached" "no-store" (Queue $broad (Body)).Cache ""

# E - narrow caller
$narrow = Login "tst.queuenarrow@easylift.local" $testPw
$nall = AllPages $narrow @() @() 20 "narrow"
$n1 = $nall.Pages | Select-Object -First 1
Check "E0" "Narrow caller, first page -> 200" 200 $(if ($nall.Pages.Count) { 200 } else { $nall.Last.Status }) "$(if (-not $nall.Pages.Count) { $nall.Last.Body })"
$nqt1 = @(GroupOf $nall "TP6-QT-01")
Check "E1" "Narrow: no rental order in groups" 0 @($nall.Groups | Where-Object { $_.anchor.type -eq "rental_order" }).Count ""
Check "E2" "Narrow: order source not in scope, limitation shown" "rental_order/True" "$($n1.completeness.sourcesNotInScope -join ',')/$($n1.limitations -contains 'source_not_in_scope')" ""
Check "E3" "Narrow: no trace of TP6-RO-* / order ids / order findings" "False" "$((($nall.Pages | ConvertTo-Json -Depth 20)) -match 'TP6-RO|62000000-|verified_gap')" "EL-T31"
Check "E4" "Narrow TP6-QT-01 group = broad (findings, decision date, link)" "True" "$((Codes $nqt1[0]) -eq (Codes $qt1[0]) -and $nqt1[0].decisionDate -eq $qt1[0].decisionDate -and $nqt1[0].anchor.link -eq $qt1[0].anchor.link)" "differential Q01 / Q02"

# F - filters
$fin = AllPages $broad @() @("finance") 20 "finance"
Check "F1" "Filter Finance: only Finance findings; TP6-RO-02 listed; no quotation" "True/1/0" "$(@($fin.Groups.findings | Where-Object { $_.reviewerFunction -ne 'finance' }).Count -eq 0)/$(@(GroupOf $fin 'TP6-RO-02').Count)/$(@($fin.Groups | Where-Object { $_.anchor.type -eq 'quotation' }).Count)" "Q15"
Check "F2" "Filter Finance: counts follow the filter" "True" "$($fin.Pages[0].counts.findings -eq $fin.Pages[0].counts.byReviewerFunction.finance)" ""
$qonly = Queue $broad (Body @("quotation"))
$x = J $qonly
Check "F3" "Filter Quotation (broad): no orders; a filter, not missing access" "0/0/False" "$(@($x.groups | Where-Object { $_.anchor.type -eq 'rental_order' }).Count)/$(@($x.completeness.sourcesNotInScope).Count)/$($x.limitations -contains 'source_not_in_scope')" "Q16"

# G - paging at 7 (quotation filter, one active source)
$g7 = AllPages $broad @("quotation") @() 7 $null
$pos7 = @($g7.Groups | ForEach-Object { $_.position })
$counts7 = @($g7.Pages | ForEach-Object { $_.counts | ConvertTo-Json -Compress } | Sort-Object -Unique)
Check "G1" "Paging at 7: consecutive, no repeat, page sizes" "True" "$(($pos7 -join ',') -eq ((1..$pos7.Count) -join ',') -and @($g7.Groups.anchor.link | Sort-Object -Unique).Count -eq $pos7.Count)" "sizes $(($g7.Pages | ForEach-Object { @($_.groups).Count }) -join '/')"
Check "G2" "Paging at 7: counts and completeness identical on every page" "1" $counts7.Count "S13"

# H - token binding
$h = J (Queue $broad (Body @() @() 7))
$tok = $h.page.nextPageToken
Check "H0" "Broad page 1 at 7 has a next page token" "True" "$([bool]$tok)" ""
$broad2 = Login "tst.queuebroad2@easylift.local" $testPw
$h1 = Queue $broad2 (Body @() @() 7 $tok)
Check "H1" "Token of another caller with the same permissions -> 400, nothing returned (S09)" "400/False" "$($h1.Status)/$($h1.Body -match '"groups"')" ""
$h2 = Queue $broad (Body @() @("finance") 7 $tok)
Check "H2" "Same caller, other filters -> 400 (S10)" 400 $h2.Status ""
$h3 = Queue $narrow (Body @() @() 7 $tok)
Check "H3" "Narrow caller with the broad caller's token -> 400 (S09 / S11)" 400 $h3.Status ""
if (-not $tok -or $tok.Length -lt 12) { $tok = "AAAAAAAAAAAAAAAA" }
$mod = if ($tok.Substring(10, 1) -eq "A") { "B" } else { "A" }
$h4 = Queue $broad (Body @() @() 7 ($tok.Substring(0, 10) + $mod + $tok.Substring(11)))
Check "H4" "Modified token -> 400 (S12)" 400 $h4.Status ""
$h5 = Queue $broad (Body @() @() 7 "Zm9vYmFyYmF6")
Check "H5" "Random token -> 400; token not echoed (S12)" "400/False" "$($h5.Status)/$($h5.Body.Contains($tok))" ""
$h6 = Queue $broad (Body @() @() 7 $tok)
Check "H6" "Own valid token -> 200, page 2 starts at position 8" "200/8" "$($h6.Status)/$(@((J $h6).groups)[0].position)" ""

# I - 400 ; J - repeated
$i1 = Queue $broad '{"kind":"portfolio_queue_request","schemaVersion":"1.0","sort":"amount"}'
Check "I1" "Unknown field (sort) -> 400" 400 $i1.Status ""
$i2 = Queue $broad (Body @() @() 21)
Check "I2" "pageSize 21 -> 400" 400 $i2.Status ""
$j1 = Queue $broad (Body); $j2 = Queue $broad (Body)
Check "J" "Repeated queries give the same page (apart from IDs, times, token)" "True" "$((Strip $j1.Body) -eq (Strip $j2.Body))" "S06"

# K - regression of P01 - P05
$admin = Login "admin@easylift.local" $adminPw
$k1 = Send "POST" "$ApiBase/intelligence/v1/rental-orders/53000000-0000-4000-8000-000000000050/performance:preview" $admin '{"kind":"order_performance_request","schemaVersion":"1.0"}'
Check "K1" "P04 regression: order performance TP4-RO-50" 200 $k1.Status ""
$k2 = Send "POST" "$ApiBase/intelligence/v1/quotations/40000000-0000-4000-8000-000000000006/assessments:preview" $admin '{"kind":"quotation_assessment_request","schemaVersion":"1.0","expectedRevision":0,"scenario":{"startDate":"2027-01-01","endDateExclusive":"2027-01-20"}}'
Check "K2" "P01 / P02 regression: quotation preview TST-QT-0006" 200 $k2.Status ""
$k3 = Send "POST" "$ApiBase/intelligence/v1/rental-orders/f5400000-0000-4000-8000-000000000001/extension:preview" $admin '{"kind":"order_extension_request","schemaVersion":"1.0","expectedStamp":null,"proposedLastDay":"2027-02-15"}'
Check "K3" "P05 regression: extension preview TP5-RO-01" 200 $k3.Status ""
$k4 = Send "GET" "$ApiBase/rental-orders/$(OId 2)" $broad $null
Check "K4" "Native rental order page API still answers (TP6-RO-02)" 200 $k4.Status ""

# L - host lines
$map = Join-Path $ClonePath "EasyLift-Server\EasyLift.Application\Common\Permissions\EndpointPermissionMap.cs"
$cat = Join-Path $ClonePath "EasyLift-Server\EasyLift.Application\Common\Permissions\PermissionCatalog.cs"
$mapOk = (Select-String -Path $map -Pattern 'IntelligencePortfolioQueue\.Query.*Intelligence\.PortfolioQueue\.View' | Measure-Object).Count
$catOk = (Select-String -Path $cat -Pattern '"Intelligence\.PortfolioQueue\.View"' | Measure-Object).Count
$client = (Get-ChildItem (Join-Path $ClonePath "EasyLift-Client\src") -Recurse -Include *.tsx, *.ts -File |
  Where-Object { $_.FullName -notmatch '\\features\\intelligence\\' } | Select-String -Pattern 'PortfolioQueuePage|/intelligence/review-queue' | Measure-Object).Count
Check "L" "Clone host lines (map / catalog / client route + import + navigation)" "1/1/3" "$mapOk/$catOk/$client" ""

$md = @("# P06 Step 5 - Review queue endpoint (direct API)", "",
        "Run: $((Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm:ss')) UTC, API $ApiBase, disposable database easylift_intel_test", "",
        "| Id | Check | Expected | Actual | Result | Note |", "|---|---|---|---|---|---|")
$md += $results | ForEach-Object { "| $($_.Id) | $($_.Check) | ``$($_.Expected)`` | ``$($_.Actual)`` | $($_.Result) | $($_.Note) |" }
$failed = @($results | Where-Object { $_.Result -ne "Pass" }).Count
$md += @("", "**Summary:** $($results.Count - $failed) passed, $failed failed")
[IO.File]::WriteAllText($outFile, ($md -join "`n") + "`n", (New-Object Text.UTF8Encoding $false))
$results | Where-Object { $_.Result -ne "Pass" } | Format-Table Id, Check, Expected, Actual -AutoSize | Out-String -Width 220
"Report: $outFile"
"SUMMARY: $($results.Count - $failed) passed, $failed failed"
