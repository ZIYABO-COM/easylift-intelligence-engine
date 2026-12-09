# P04 Step 5 (EL-W04-05): adds the three P04 host lines to the PRIVATE CLONE only (same pattern as P01, see
# docs/P04/P04_Change_Manifest.md). Idempotent: a line that is already there is not added again.
#   1 EndpointPermissionMap.cs : IntelligenceRentalOrders.Preview -> Intelligence.OrderPerformance.View (never "*")
#   2 PermissionCatalog.cs     : screen "Order performance (rental order billing check)" > Intelligence.OrderPerformance.View
#   3 RentalOrderDetailPage.tsx: import + <OrderPerformancePanel orderId={order.id} /> above the linked sub-rentals panel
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
  if ($result) {
    [IO.File]::WriteAllText($path, ($lines -join $nl), (New-Object Text.UTF8Encoding $bom))
    "CHANGED  $path ($result)"
  } else {
    "ALREADY  $path"
  }
}

function Find($lines, $needle) {
  for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i].Contains($needle)) { return $i } }
  return -1
}

# 1. EndpointPermissionMap
$map = Join-Path $Clone "EasyLift-Server\EasyLift.Application\Common\Permissions\EndpointPermissionMap.cs"
Edit-File $map {
  param($lines)
  if ((Find $lines '["IntelligenceRentalOrders.Preview"]') -ge 0) { return $null }
  $i = Find $lines '["IntelligenceQuotations.Preview"]'
  if ($i -lt 0) { throw "STOP: P01 anchor line IntelligenceQuotations.Preview not found in EndpointPermissionMap.cs" }
  $indent = ($lines[$i] -replace '^(\s*).*$', '$1')
  $lines.Insert($i + 1, $indent + '["IntelligenceRentalOrders.Preview"] = "Intelligence.OrderPerformance.View",   // P04 order performance')
  "1 line added"
}

# 2. PermissionCatalog
$catalog = Join-Path $Clone "EasyLift-Server\EasyLift.Application\Common\Permissions\PermissionCatalog.cs"
Edit-File $catalog {
  param($lines)
  if ((Find $lines '"Intelligence.OrderPerformance.View"') -ge 0) { return $null }
  $i = Find $lines 'new("Intelligence.QuotationPreview.View", "View", "view"),'
  if ($i -lt 0 -or -not $lines[$i + 1].Trim().StartsWith("}),")) { throw "STOP: P01 anchor (Intelligence.QuotationPreview screen) not found in PermissionCatalog.cs" }
  $indent = ($lines[$i + 1] -replace '^(\s*).*$', '$1')
  # Each element in its own brackets: in PowerShell the comma binds tighter than +, so "$a + 'x', $a + 'y'" would
  # build ONE string (this was the Step 5 bug that commented the block out).
  $block = @(
    ($indent + '// P04: read-only order performance check on the rental order page. See docs/P04/P04_Change_Manifest.md'),
    ($indent + 'new("Intelligence.OrderPerformance", "Order performance (rental order billing check)", null, true, new List<PermissionInfo>'),
    ($indent + '{'),
    ($indent + '    new("Intelligence.OrderPerformance.View", "View", "view"),'),
    ($indent + '}),')
  )
  if ($block.Count -ne 5) { throw "STOP: catalog block must be 5 lines (got $($block.Count))" }
  for ($k = 0; $k -lt $block.Count; $k++) { $lines.Insert($i + 2 + $k, [string]$block[$k]) }
  "5 lines added"
}

# 3. RentalOrderDetailPage
$page = Join-Path $Clone "EasyLift-Client\src\pages\orders\RentalOrderDetailPage.tsx"
Edit-File $page {
  param($lines)
  if ((Find $lines 'OrderPerformancePanel') -ge 0) { return $null }
  $imp = Find $lines "import { LinkedSubRentalOrdersPanel } from '../../components/LinkedSubRentalOrdersPanel';"
  $use = Find $lines '<LinkedSubRentalOrdersPanel rentalOrderId={order.id} />'
  if ($imp -lt 0 -or $use -lt 0) { throw "STOP: anchors (LinkedSubRentalOrdersPanel import / usage) not found in RentalOrderDetailPage.tsx" }
  $indent = ($lines[$use] -replace '^(\s*).*$', '$1')
  $lines.Insert($use, $indent + '<OrderPerformancePanel orderId={order.id} />')
  $lines.Insert($imp + 1, "import { OrderPerformancePanel } from '../../features/intelligence/OrderPerformancePanel';")
  "2 lines added"
}

""
"Check (each line must appear once):"
Select-String -Path $map -Pattern 'IntelligenceRentalOrders.Preview' | ForEach-Object { "  map:     " + $_.Line.Trim() }
Select-String -Path $catalog -Pattern 'Intelligence.OrderPerformance' | ForEach-Object { "  catalog: " + $_.Line.Trim() }
Select-String -Path $page -Pattern 'OrderPerformancePanel' | ForEach-Object { "  page:    " + $_.Line.Trim() }
