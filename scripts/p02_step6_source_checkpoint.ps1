# P02 Step 6: source checkpoint of the PRIVATE ERP clone (read-only; never pushes).
# Compares the clone's committed HEAD with the ERP reference commit and splits the changed files into:
#   - intelligence-owned: the file also exists in this public repo under integration\dotnet or integration\react
#   - host (ERP) files:   everything else -> must match docs\P01\Change_Manifest.md
# Writes docs\P02\evidence\step6_source_checkpoint.md (file names only, no file contents).
param(
  [string]$Clone = "C:\Users\nabee\Downloads\IE-Project\easylift-intelligence",
  [string]$ErpReference = "273a07b0d07cfd2f168c6cbc664336137bf72612"
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$outFile = Join-Path $root "docs\P02\evidence\step6_source_checkpoint.md"

$head = (git -C $Clone rev-parse HEAD).Trim()
$dirty = @(git -C $Clone status --porcelain)
# The clone may not contain the ERP history (it can start from a snapshot of the ERP reference).
# In that case the baseline is the clone's first (root) commit; its message is shown so it can be checked.
$baseline = $ErpReference
$baselineNote = "ERP reference commit present in the clone"
$ErrorActionPreference = "Continue"   # Windows PowerShell 5.1 turns redirected git messages into errors
git -C $Clone cat-file -e "$ErpReference^{commit}" 2>$null
$refFound = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = "Stop"
if (-not $refFound) {
  $roots = @(git -C $Clone rev-list --max-parents=0 HEAD)
  if ($roots.Count -ne 1) { throw "STOP: ERP reference not in the clone and the clone has $($roots.Count) root commits" }
  $baseline = $roots[0].Trim()
  $baselineNote = "ERP reference commit NOT in the clone history; baseline = clone root commit ``$baseline`` (" + ((git -C $Clone log -1 --format="%s" $baseline) -join " ") + ")"
}
$changed = @(git -C $Clone diff --name-only $baseline HEAD)
if ($LASTEXITCODE -ne 0) { throw "STOP: git diff failed in the clone" }

$owned = New-Object System.Collections.Generic.List[string]
$hostFiles = New-Object System.Collections.Generic.List[string]
foreach ($c in $changed) {
  $p = $c.Replace("/", "\")
  $pub = $null
  if ($p.StartsWith("EasyLift-Server\")) { $pub = Join-Path $root ("integration\dotnet\" + $p.Substring(16)) }
  elseif ($p.StartsWith("EasyLift-Client\")) { $pub = Join-Path $root ("integration\react\" + $p.Substring(16)) }
  if ($pub -and (Test-Path $pub)) { $owned.Add($c) } else { $hostFiles.Add($c) }
}

$md = New-Object System.Collections.Generic.List[string]
$md.Add("# P02 Step 6 - Source checkpoint (private clone, local only)")
$md.Add("")
$md.Add("- **Run:** $((Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm:ss')) UTC")
$md.Add("- **Clone HEAD (local commit, never pushed):** ``$head``")
$md.Add("- **ERP reference:** ``$ErpReference``")
$md.Add("- **Baseline used:** $baselineNote")
$md.Add("- **Uncommitted changes in the clone:** $($dirty.Count)")
$md.Add("- **Files changed since the ERP reference:** $($changed.Count) (baseline to HEAD) = $($owned.Count) intelligence-owned (same file in ``integration/``) + $($hostFiles.Count) host files")
$md.Add("")
$md.Add("## Host (ERP) files changed - must match docs/P01/Change_Manifest.md")
$md.Add("")
if ($hostFiles.Count -eq 0) { $md.Add("(none)") } else { foreach ($h in $hostFiles) { $md.Add("- ``$h``") } }
[System.IO.File]::WriteAllLines($outFile, $md, (New-Object System.Text.UTF8Encoding($false)))

"Clone HEAD: $head"
"Baseline: $baselineNote"
"Uncommitted changes in the clone: $($dirty.Count)"
"Changed since ERP reference: $($changed.Count) (intelligence-owned $($owned.Count), host $($hostFiles.Count))"
foreach ($h in $hostFiles) { "HOST: $h" }
"Report: $outFile"
