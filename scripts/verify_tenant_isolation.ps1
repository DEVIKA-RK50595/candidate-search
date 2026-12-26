Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$baseUrl = "http://localhost:5246"
$password = "Password@123"
$runId = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()

$defEmail = "iso_def_${runId}@example.com"
$bEmail   = "iso_b_${runId}@example.com"

$regScript = {
  param($baseUrl, $email, $pwd, $tenantSlug, $name)
  $body = @{
    email = $email; password = $pwd; fullName = $name
    dateOfBirth = "2001-04-10"; gender = "Female"; location = "Kerala"; education = "B.Tech"
    tenantSlug = $tenantSlug
  } | ConvertTo-Json
  Invoke-RestMethod -Method Post -Uri "$baseUrl/api/auth/register" -ContentType "application/json" -Body $body
}

$j1 = Start-Job -ScriptBlock $regScript -ArgumentList $baseUrl, $defEmail, $password, "default", "Iso Def $runId"
$j2 = Start-Job -ScriptBlock $regScript -ArgumentList $baseUrl, $bEmail, $password, "tenant-b", "Iso B $runId"

$defRes = $j1 | Wait-Job | Receive-Job
$bRes   = $j2 | Wait-Job | Receive-Job
$j1, $j2 | Remove-Job

$defToken = $defRes.token
$bToken   = $bRes.token

$defSearch = Invoke-RestMethod -Uri "$baseUrl/api/candidates/search?search=iso_&pageSize=100" -Headers @{ Authorization = "Bearer $defToken" }
$bSearch   = Invoke-RestMethod -Uri "$baseUrl/api/candidates/search?search=iso_&pageSize=100" -Headers @{ Authorization = "Bearer $bToken" }

$defLeaks = @($defSearch.items | Where-Object { $_.email -eq $bEmail }).Count
$bLeaks   = @($bSearch.items | Where-Object { $_.email -eq $defEmail }).Count

"RunId: $runId"
"Default user registered: $defEmail"
"Tenant-B user registered: $bEmail"
"Cross-tenant leaks in default search: $defLeaks"
"Cross-tenant leaks in tenant-b search: $bLeaks"

if ($defLeaks -ne 0 -or $bLeaks -ne 0) {
  throw "Tenant isolation check FAILED!"
}
"RESULT: PASS (0 cross-tenant leaks)"
