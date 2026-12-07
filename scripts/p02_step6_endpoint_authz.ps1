# P02 Step 6 (Step 5 review sec. 5A): endpoint authorization of the native preview, checked directly against the API
# (no browser). Disposable test environment only. Passwords are asked at run time; nothing secret is stored here.
#   A  no sign-in                                                -> 401
#   B  Sales.Quotations.View only (no Intelligence permission)    -> the quotation itself opens (200) ...
#   C  ... but the preview is refused                             -> 403, requiredPermission Intelligence.QuotationPreview.View
#   D  Intelligence permission only (no Sales.Quotations.View)    -> 404 not_found (same as a missing quotation, P01 rule)
#   E  admin                                                      -> 200
# Also prints the EndpointPermissionMap line of the private ERP clone (configuration evidence).
param(
  [string]$ApiBase = "http://localhost:5160/api",
  [string]$ClonePath = "C:\Users\nabee\Downloads\IE-Project\easylift-intelligence"
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$outFile = Join-Path $root "docs\P02\evidence\step6_endpoint_authz.md"
$q = "40000000-0000-4000-8000-000000000006"
$body = '{"kind":"quotation_assessment_request","schemaVersion":"1.0","expectedRevision":0,"scenario":{"startDate":"2027-01-01","endDateExclusive":"2027-01-20"}}'

$adminPw = Read-Host "Password of admin@easylift.local"
$testPw  = Read-Host "Password of the TST test users (tst.viewer / tst.quoteonly)"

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
    [pscustomobject]@{ Status = [int]$r.StatusCode; Body = $r.Content }
  } catch {
    $status = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
    $text = "$($_.ErrorDetails.Message)"
    if (-not $text -and $_.Exception.Response) {
      # Windows PowerShell 5.1 often leaves ErrorDetails empty: read the error body from the response stream
      try {
        $stream = $_.Exception.Response.GetResponseStream()
        if ($stream.CanSeek) { $stream.Position = 0 }
        $text = (New-Object System.IO.StreamReader($stream)).ReadToEnd()
      } catch { $text = "" }
    }
    [pscustomobject]@{ Status = $status; Body = $text }
  }
}
$preview = "$ApiBase/intelligence/v1/quotations/$q/assessments:preview"
$results = New-Object System.Collections.Generic.List[object]
function Check($id, $what, $expected, $actual, $note) {
  $results.Add([pscustomobject]@{ Id = $id; Check = $what; Expected = "$expected"; Actual = "$actual"
                                  Result = $(if ("$expected" -eq "$actual") { "Pass" } else { "FAIL" }); Note = $note })
}

$a = Send "POST" $preview $null $body
Check "A" "No sign-in -> preview" 401 $a.Status ""

$quoteOnly = Login "tst.quoteonly@easylift.local" $testPw
$b = Send "GET" "$ApiBase/quotations/$q" $quoteOnly $null
Check "B" "Quote-only user -> GET quotation" 200 $b.Status "quotation view works for this user"
$c = Send "POST" $preview $quoteOnly $body
$reqPerm = if ($c.Body -match '"requiredPermission"\s*:\s*"([^"]+)"') { $Matches[1] } else { "(none)" }
Check "C" "Quote-only user (no Intelligence permission) -> preview" 403 $c.Status "requiredPermission: $reqPerm"
$cBody = if ($c.Body) { ($c.Body -replace '\s+', ' ') } else { "(empty body)" }
if ($cBody.Length -gt 200) { $cBody = $cBody.Substring(0, 200) + "..." }
Check "C2" "403 names the Intelligence permission" "Intelligence.QuotationPreview.View" $reqPerm ("403 body: " + ($cBody -replace '\|', '/'))
$plansLeaked = $c.Body -match '"plans"'
Check "C3" "403 body contains no assessment" "False" "$plansLeaked" ""

$viewer = Login "tst.viewer@easylift.local" $testPw
$d = Send "POST" $preview $viewer $body
Check "D" "Intelligence-only user (no Sales.Quotations.View) -> preview" 404 $d.Status ""

$admin = Login "admin@easylift.local" $adminPw
$e = Send "POST" $preview $admin $body
Check "E" "Admin -> preview" 200 $e.Status ""

$mapFile = Join-Path $ClonePath "EasyLift-Server\EasyLift.Application\Common\Permissions\EndpointPermissionMap.cs"
$mapLines = if (Test-Path $mapFile) { (Select-String -Path $mapFile -Pattern "IntelligenceQuotations" | ForEach-Object { $_.Line.Trim() }) -join " / " } else { "(file not found)" }
Check "M" "Private clone EndpointPermissionMap maps the preview to the Intelligence permission" "True" `
  "$($mapLines -match 'IntelligenceQuotations\.Preview.*Intelligence\.QuotationPreview\.View')" $mapLines

$md = @("# P02 Step 6 - Endpoint authorization (direct API)", "",
        "Run: $((Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm:ss')) UTC, API $ApiBase, quotation TST-QT-0006, disposable database easylift_intel_test", "",
        "| Id | Check | Expected | Actual | Result | Note |", "|---|---|---|---|---|---|")
foreach ($r in $results) { $md += "| $($r.Id) | $($r.Check) | $($r.Expected) | $($r.Actual) | $($r.Result) | $($r.Note.Replace('|','/')) |" }
[IO.File]::WriteAllText($outFile, ($md -join "`n") + "`n", (New-Object Text.UTF8Encoding $false))
$results | Format-Table Id, Expected, Actual, Result -AutoSize
"Report: $outFile"
if ($results.Result -contains "FAIL") { exit 1 }
