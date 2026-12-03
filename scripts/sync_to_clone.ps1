# Copies every intelligence-owned .NET file from integration/dotnet into the private EasyLift clone
# (same relative paths). The public repo is the source of truth; never edit these files only in the clone.
param(
  [string]$Source = (Join-Path $PSScriptRoot "..\integration\dotnet"),
  [string]$Clone  = "C:\Users\nabee\Downloads\IE-Project\easylift-intelligence\EasyLift-Server"
)
$Source = (Resolve-Path $Source).Path
if (-not (Test-Path (Join-Path $Clone "EasyLift.sln"))) { throw "STOP: clone server folder not found: $Clone" }
Get-ChildItem $Source -Recurse -File | ForEach-Object {
  $rel = $_.FullName.Substring($Source.Length + 1)
  $to = Join-Path $Clone $rel
  New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
  Copy-Item $_.FullName $to -Force -ErrorAction Stop
  "synced $rel"
}