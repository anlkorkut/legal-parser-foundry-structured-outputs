# Smoke test for the Value Check Legal Parser API (regex mode, no Foundry needed).
param(
  [string]$File = (Join-Path $PSScriptRoot 'sample_legal_descriptions.csv'),
  [ValidateSet('RegexPlusFoundry','Foundry')]
  [string]$Mode = 'RegexPlusFoundry'
)
$ErrorActionPreference = 'Stop'
$base = 'http://localhost:5176'
$csv  = $File

$up = Invoke-RestMethod -Uri "$base/api/files/upload" -Method Post -Form @{ file = Get-Item $csv }
Write-Host "UPLOAD fileId=$($up.fileId) rows=$($up.rowCount) cols=$($up.columns -join ',')"

$an = Invoke-RestMethod -Uri "$base/api/files/analyze-columns" -Method Post -ContentType 'application/json' -Body (@{ fileId = $up.fileId } | ConvertTo-Json)
Write-Host "ANALYZE detected=$($an.detectedLegalColumn) conf=$([math]::Round($an.detectionConfidence,2)) missing=$($an.outputColumnsMissing -join ',')"

$body = @{ fileId = $up.fileId; legalDescriptionColumn = $an.detectedLegalColumn; parserMode = $Mode; overwriteExistingValues = $false } | ConvertTo-Json
$pr = Invoke-RestMethod -Uri "$base/api/parse" -Method Post -ContentType 'application/json' -Body $body
Write-Host "PARSE job=$($pr.parseJobId) status=$($pr.status.status) ok=$($pr.status.successRows) warn=$($pr.status.warningRows) fail=$($pr.status.failedRows) regex=$($pr.status.regexRows) foundry=$($pr.status.foundryRows)"

$pv = Invoke-RestMethod -Uri "$base/api/parse/$($pr.parseJobId)/preview?take=15"
foreach ($r in $pv.rows) {
  Write-Host ("  r{0} [{1}] {2} c={3} lot={4} sub={5} ph={6} rel={7}" -f $r.rowNumber, $r.status, $r.parseMethod, $r.confidence, $r.result.lot, $r.result.subdivision, $r.result.phase, $r.result.relationshipType)
}

$out = Join-Path $PSScriptRoot '_smoke_output.csv'
Invoke-WebRequest -Uri "$base/api/parse/$($pr.parseJobId)/download" -OutFile $out | Out-Null
Write-Host "DOWNLOAD ok=$(Test-Path $out)"
