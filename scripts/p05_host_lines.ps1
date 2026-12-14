# P05 Step 5 (EL-W05-05): adds the three P05 host lines to the PRIVATE CLONE only (same pattern as P01 / P04, see
# docs/P05/P05_Change_Manifest.md). Run AFTER p04_host_lines.ps1 (its lines are the anchors). Idempotent.
#   1 EndpointPermissionMap.cs : IntelligenceOrderExtension.Preview -> Intelligence.OrderExtension.View (never "*")
#   2 PermissionCatalog.cs     : screen "Order extension (extension check)" > Intelligence.OrderExtension.View
#   3 RentalOrderDetailPage.tsx: import + <OrderExtensionPanel orderId={order.id} /> below the order performance panel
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
  if ((Find $lines '["IntelligenceOrderExtension.Preview"]') -ge 0) { return $null }
  $i = Find $lines '["IntelligenceRentalOrders.Preview"]'
  if ($i -lt 0) { throw "STOP: P04 anchor IntelligenceRentalOrders.Preview not found in EndpointPermissionMap.cs (run p04_host_lines.ps1 first)" }
  $indent = ($lines[$i] -replace '^(\s*).*$', '$1')
  $lines.Insert($i + 1, $indent + '["IntelligenceOrderExtension.Preview"] = "Intelligence.OrderExtension.View",   // P05 order extension')
  "1 line added"
}

# 2. PermissionCatalog
$catalog = Join-Path $Clone "EasyLift-Server\EasyLift.Application\Common\Permissions\PermissionCatalog.cs"
Edit-File $catalog {
  param($lines)
  if ((Find $lines '"Intelligence.OrderExtension.View"') -ge 0) { return $null }
  $i = Find $lines 'new("Intelligence.OrderPerformance.View", "View", "view"),'
  if ($i -lt 0 -or -not $lines[$i + 1].Trim().StartsWith("}),")) { throw "STOP: P04 anchor (Intelligence.OrderPerformance screen) not found in PermissionCatalog.cs (run p04_host_lines.ps1 first)" }
  $indent = ($lines[$i + 1] -replace '^(\s*).*$', '$1')
  # Each element in its own brackets (PowerShell comma binds tighter than +; see the P04 Step 5 fix).
  $block = @(
    ($indent + '// P05: read-only extension check on the rental order page. See docs/P05/P05_Change_Manifest.md'),
    ($indent + 'new("Intelligence.OrderExtension", "Order extension (extension check)", null, true, new List<PermissionInfo>'),
    ($indent + '{'),
    ($indent + '    new("Intelligence.OrderExtension.View", "View", "view"),'),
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
  if ((Find $lines 'OrderExtensionPanel') -ge 0) { return $null }
  $imp = Find $lines "import { OrderPerformancePanel } from '../../features/intelligence/OrderPerformancePanel';"
  $use = Find $lines '<OrderPerformancePanel orderId={order.id} />'
  if ($imp -lt 0 -or $use -lt 0) { throw "STOP: P04 anchors (OrderPerformancePanel import / usage) not found in RentalOrderDetailPage.tsx (run p04_host_lines.ps1 first)" }
  $indent = ($lines[$use] -replace '^(\s*).*$', '$1')
  $lines.Insert($use + 1, $indent + '<OrderExtensionPanel orderId={order.id} />')
  $lines.Insert($imp + 1, "import { OrderExtensionPanel } from '../../features/intelligence/OrderExtensionPanel';")
  "2 lines added"
}

""
"Check (each line must appear once):"
Select-String -Path $map -Pattern 'IntelligenceOrderExtension.Preview' | ForEach-Object { "  map:     " + $_.Line.Trim() }
Select-String -Path $catalog -Pattern 'Intelligence.OrderExtension' | ForEach-Object { "  catalog: " + $_.Line.Trim() }
Select-String -Path $page -Pattern 'OrderExtensionPanel' | ForEach-Object { "  page:    " + $_.Line.Trim() }
