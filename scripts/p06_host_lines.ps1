# P06 Step 4 (EL-W06-04): adds the P06 host lines to the PRIVATE CLONE only (same pattern as P01 / P04 / P05, see
# docs/P06/P06_Change_Manifest.md). Run AFTER p05_host_lines.ps1 (its lines are the anchors). Idempotent.
#   1 EndpointPermissionMap.cs : IntelligencePortfolioQueue.Query -> Intelligence.PortfolioQueue.View (never "*")
#   2 PermissionCatalog.cs     : screen "Review queue (portfolio)" > Intelligence.PortfolioQueue.View (no role gets it)
#   3 route file (the file that has the /rental-orders/:id route): import + route /intelligence/review-queue
#   4 src/layouts/AppLayout.tsx : one navigation entry "Review queue" (copied from the Rental Orders entry)
# 3 and 4 copy the shape of the existing rental-order lines. If that shape is not a single line, the script changes
# nothing in that file and prints MANUAL with the lines around it (paste that output back for an exact fix).
# Never run against the original ERP folder. Keeps each file's line endings and byte-order mark.
param(
  [string]$Clone = "C:\Users\nabee\Downloads\IE-Project\easylift-intelligence"
)
$ErrorActionPreference = "Stop"
if ($Clone -match "EasyLift-ERPUAE") { throw "STOP: this script must never touch the original ERP folder." }
if (-not (Test-Path (Join-Path $Clone "EasyLift-Server\EasyLift.sln"))) { throw "STOP: private clone not found at $Clone" }

function Edit-File($path, [scriptblock]$change) {
  if (-not (Test-Path $path)) { throw "STOP: file not found: $path" }
  $bytes = [IO.File]::ReadAllBytes($path)
  $bom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
  $text = [Text.Encoding]::UTF8.GetString($bytes)
  if ($bom) { $text = $text.Substring(1) }
  $nl = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }
  $lines = New-Object System.Collections.Generic.List[string]
  $lines.AddRange([string[]]($text -split "`r?`n"))
  $result = & $change $lines
  if ($result -and $result -notlike "MANUAL*") {
    [IO.File]::WriteAllText($path, ($lines -join $nl), (New-Object Text.UTF8Encoding $bom))
    "CHANGED  $path ($result)"
  } elseif ($result) {
    "$result"
  } else {
    "ALREADY  $path"
  }
}

function Find($lines, $needle) {
  for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i].Contains($needle)) { return $i } }
  return -1
}

function Around($lines, [int]$i) {
  $from = [Math]::Max(0, $i - 3); $to = [Math]::Min($lines.Count - 1, $i + 3)
  ($from..$to | ForEach-Object { "    {0,4}: {1}" -f ($_ + 1), $lines[$_] }) -join "`n"
}

# 1. EndpointPermissionMap
$map = Join-Path $Clone "EasyLift-Server\EasyLift.Application\Common\Permissions\EndpointPermissionMap.cs"
Edit-File $map {
  param($lines)
  if ((Find $lines '["IntelligencePortfolioQueue.Query"]') -ge 0) { return $null }
  $i = Find $lines '["IntelligenceOrderExtension.Preview"]'
  if ($i -lt 0) { throw "STOP: P05 anchor IntelligenceOrderExtension.Preview not found in EndpointPermissionMap.cs (run p05_host_lines.ps1 first)" }
  $indent = ($lines[$i] -replace '^(\s*).*$', '$1')
  $lines.Insert($i + 1, $indent + '["IntelligencePortfolioQueue.Query"] = "Intelligence.PortfolioQueue.View",   // P06 review queue')
  "1 line added"
}

# 2. PermissionCatalog
$catalog = Join-Path $Clone "EasyLift-Server\EasyLift.Application\Common\Permissions\PermissionCatalog.cs"
Edit-File $catalog {
  param($lines)
  if ((Find $lines '"Intelligence.PortfolioQueue.View"') -ge 0) { return $null }
  $i = Find $lines 'new("Intelligence.OrderExtension.View", "View", "view"),'
  if ($i -lt 0 -or -not $lines[$i + 1].Trim().StartsWith("}),")) { throw "STOP: P05 anchor (Intelligence.OrderExtension screen) not found in PermissionCatalog.cs (run p05_host_lines.ps1 first)" }
  $indent = ($lines[$i + 1] -replace '^(\s*).*$', '$1')
  $block = @(
    ($indent + '// P06: read-only review queue (quotations and rental orders). See docs/P06/P06_Change_Manifest.md'),
    ($indent + 'new("Intelligence.PortfolioQueue", "Review queue (portfolio)", null, true, new List<PermissionInfo>'),
    ($indent + '{'),
    ($indent + '    new("Intelligence.PortfolioQueue.View", "View", "view"),'),
    ($indent + '}),')
  )
  if ($block.Count -ne 5) { throw "STOP: catalog block must be 5 lines (got $($block.Count))" }
  for ($k = 0; $k -lt $block.Count; $k++) { $lines.Insert($i + 2 + $k, [string]$block[$k]) }
  "5 lines added"
}

# 3. Route: the client file that declares the rental order detail route
$src = Join-Path $Clone "EasyLift-Client\src"
$routeHit = Get-ChildItem $src -Recurse -Include *.tsx, *.ts -File |
  Where-Object { $_.FullName -notmatch '\\features\\intelligence\\' } |
  Select-String -Pattern 'rental-orders/:id' -SimpleMatch |
  Where-Object { $_.Line -match 'RentalOrderDetailPage' } | Select-Object -First 1
if (-not $routeHit) {
  "MANUAL   route: no single line with both 'rental-orders/:id' and 'RentalOrderDetailPage' found under $src"
  Get-ChildItem $src -Recurse -Include *.tsx, *.ts -File | Select-String -Pattern 'rental-orders/:id' -SimpleMatch |
    ForEach-Object { "    $($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
} else {
  $routeFile = $routeHit.Path
  Edit-File $routeFile {
    param($lines)
    if ((Find $lines 'PortfolioQueuePage') -ge 0) { return $null }
    $r = Find $lines 'rental-orders/:id'
    while ($r -ge 0 -and $lines[$r] -notmatch 'RentalOrderDetailPage') { $r = $r + 1; if ($r -ge $lines.Count) { $r = -1 } }
    $imp = -1
    for ($k = 0; $k -lt $lines.Count; $k++) { if ($lines[$k] -match 'RentalOrderDetailPage' -and $lines[$k] -match "import") { $imp = $k; break } }
    if ($r -lt 0 -or $imp -lt 0 -or $lines[$imp] -notmatch "(['""])([^'""]+)\1") {
      return "MANUAL   route file $routeFile (route or import line not single-line):`n" + (Around $lines ([Math]::Max($r, 0)))
    }
    $quote = $Matches[1]; $oldPath = $Matches[2]
    if ($oldPath.StartsWith("@/")) {
      $newPath = "@/features/intelligence/PortfolioQueuePage"
    } else {
      $fromDir = Split-Path $routeFile
      $target = Join-Path $src "features\intelligence\PortfolioQueuePage"
      $fromUri = New-Object Uri(($fromDir.TrimEnd('\') + '\'))
      $rel = [Uri]::UnescapeDataString($fromUri.MakeRelativeUri((New-Object Uri($target))).ToString()).Replace('\', '/')
      $newPath = if ($rel.StartsWith(".")) { $rel } else { "./$rel" }
    }
    $newRoute = $lines[$r].Replace('rental-orders/:id', 'intelligence/review-queue').Replace('RentalOrderDetailPage', 'PortfolioQueuePage').Replace('Sales.RentalOrders.View', 'Intelligence.PortfolioQueue.View')
    # path first, then the name (the old path itself contains the name RentalOrderDetailPage)
    $newImport = $lines[$imp].Replace("$quote$oldPath$quote", "$quote$newPath$quote").Replace('RentalOrderDetailPage', 'PortfolioQueuePage')
    $lines.Insert($r + 1, $newRoute)
    $lines.Insert($imp + 1, $newImport)
    "2 lines added: route /intelligence/review-queue + import"
  }
}

# 4. Navigation entry in AppLayout.tsx
$layout = Join-Path $src "layouts\AppLayout.tsx"
Edit-File $layout {
  param($lines)
  if ((Find $lines '/intelligence/review-queue') -ge 0) { return $null }
  $n = -1
  for ($k = 0; $k -lt $lines.Count; $k++) { if ($lines[$k] -match "['""]/rental-orders['""]") { $n = $k; break } }
  if ($n -lt 0) { return "MANUAL   AppLayout.tsx: no line with the path '/rental-orders' found" }
  $line = $lines[$n]
  $t = $line.TrimEnd()
  $singleObject = ($line.Contains("{") -and ($t.EndsWith("},") -or $t.EndsWith("}")))
  $singleJsx = ($line -match '<\w' -and $line -match '</\w+>\s*$|/>\s*$')
  if (-not ($singleObject -or $singleJsx)) { return "MANUAL   AppLayout.tsx (navigation entry is not a single line):`n" + (Around $lines $n) }
  $new = $line -replace "(['""])/rental-orders\1", '$1/intelligence/review-queue$1'
  $new = $new -replace '(?i)rental orders', 'Review queue'
  $new = $new.Replace('Sales.RentalOrders.View', 'Intelligence.PortfolioQueue.View')
  if ($new -eq $line -or $new -notmatch 'Review queue') { return "MANUAL   AppLayout.tsx (label not recognised):`n" + (Around $lines $n) }
  $lines.Insert($n + 1, $new)
  "1 line added: navigation 'Review queue'"
}

""
"Check (each line must appear once; MANUAL lines above need a manual fix):"
Select-String -Path $map -Pattern 'IntelligencePortfolioQueue.Query' | ForEach-Object { "  map:     " + $_.Line.Trim() }
Select-String -Path $catalog -Pattern 'Intelligence.PortfolioQueue' | ForEach-Object { "  catalog: " + $_.Line.Trim() }
Get-ChildItem $src -Recurse -Include *.tsx, *.ts -File | Where-Object { $_.FullName -notmatch '\\features\\intelligence\\' } |
  Select-String -Pattern 'PortfolioQueuePage|/intelligence/review-queue' | ForEach-Object { "  client:  $(Split-Path $_.Path -Leaf): " + $_.Line.Trim() }
