# Copies every intelligence-owned file into the private EasyLift clone (same relative paths):
#   integration/dotnet -> <clone>/EasyLift-Server
#   integration/react  -> <clone>/EasyLift-Client
# The public repo is the source of truth; never edit these files only in the clone.
param(
  [string]$Root  = (Join-Path $PSScriptRoot ".."),
  [string]$Clone = "C:\Users\nabee\Downloads\IE-Project\easylift-intelligence"
)
$Root = (Resolve-Path $Root).Path
$pairs = @(
  @{ Source = Join-Path $Root "integration\dotnet"; Target = Join-Path $Clone "EasyLift-Server"; Marker = "EasyLift.sln" },
  @{ Source = Join-Path $Root "integration\react";  Target = Join-Path $Clone "EasyLift-Client"; Marker = "package.json" }
)
foreach ($p in $pairs) {
  if (-not (Test-Path $p.Source)) { continue }
  if (-not (Test-Path (Join-Path $p.Target $p.Marker))) { throw "STOP: clone folder not found: $($p.Target)" }
  $src = (Resolve-Path $p.Source).Path
  Get-ChildItem $src -Recurse -File | ForEach-Object {
    $rel = $_.FullName.Substring($src.Length + 1)
    $to = Join-Path $p.Target $rel
    New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
    Copy-Item $_.FullName $to -Force -ErrorAction Stop
    "synced $(Split-Path $p.Target -Leaf)\$rel"
  }
}
