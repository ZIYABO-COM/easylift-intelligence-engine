# LOCAL TEST HELPER - sets the test variables in THIS terminal only (nothing is written to a file).
# Use with a dot and a space so the values stay in the terminal:   . .\scripts\dev_test_env.ps1
# Asks only for values that are not set yet. Add -Reset to type all values again.
param([switch]$Reset)
function Ask($name, $prompt) {
  if ($Reset -or -not (Get-Item "Env:$name" -ErrorAction SilentlyContinue).Value) { Set-Item "Env:$name" (Read-Host $prompt) }
}
Ask "EASYLIFT_INTEL_READER_PW" "Reader password (easylift_intel_reader)"
Ask "EL_PG_ADMIN_PW" "postgres password"
Ask "EVALUATOR_SERVICE_TOKEN" "Evaluator service token"
Ask "EL_TEST_ADMIN_PASSWORD" "Password of admin@easylift.local"
$cs = "Host=localhost;Port=5432;Database=easylift_intel_test"
$env:EASYLIFT_INTEL_READER_CS = "$cs;Username=easylift_intel_reader;Password=$env:EASYLIFT_INTEL_READER_PW"
$env:EASYLIFT_INTEL_ADMIN_CS = "$cs;Username=postgres;Password=$env:EL_PG_ADMIN_PW"
$env:EASYLIFT_EVALUATOR_URL = "http://localhost:8090"
$env:EL_TEST_ADMIN_EMAIL = "admin@easylift.local"
Write-Host "Test variables set in this terminal:" -ForegroundColor Green
foreach ($n in "EASYLIFT_INTEL_READER_CS","EASYLIFT_INTEL_ADMIN_CS","EASYLIFT_EVALUATOR_URL","EVALUATOR_SERVICE_TOKEN","EL_TEST_ADMIN_EMAIL","EL_TEST_ADMIN_PASSWORD","EASYLIFT_INTEL_READER_PW") {
  $v = (Get-Item "Env:$n" -ErrorAction SilentlyContinue).Value
  "  {0,-26} {1}" -f $n, $(if ($v) { "set ($($v.Length) characters)" } else { "MISSING" })
}
