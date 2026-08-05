# Demonstrates LIVE progress on a larger file (mirrors the user's 254-row scenario).
# Builds a 60-row CSV from the sample, starts an AI-only parse, and polls status,
# printing processed/total as it increments to prove the progress bar moves.
$ErrorActionPreference = 'Stop'
$base = 'http://localhost:5176'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path

# Build a 60-row file by replicating the sample data rows with unique order numbers.
$src = Import-Csv (Join-Path $here 'sample_legal_descriptions.csv')
$big = for ($copy = 0; $copy -lt 4; $copy++) {
  foreach ($row in $src) {
    $clone = $row.PSObject.Copy()
    $clone.OrderNumber = "$($row.OrderNumber)-$copy"
    $clone
  }
}
$bigPath = Join-Path $here '_sample_large.csv'
$big | Export-Csv -Path $bigPath -NoTypeInformation
Write-Host "Built $($big.Count)-row file: $bigPath`n"

$up = Invoke-RestMethod -Uri "$base/api/files/upload" -Method Post -Form @{ file = Get-Item $bigPath }
$an = Invoke-RestMethod -Uri "$base/api/files/analyze-columns" -Method Post -ContentType 'application/json' -Body (@{ fileId = $up.fileId } | ConvertTo-Json)
$body = @{ fileId = $up.fileId; legalDescriptionColumn = $an.detectedLegalColumn; parserMode = 'Foundry'; overwriteExistingValues = $false } | ConvertTo-Json
$start = Invoke-RestMethod -Uri "$base/api/parse" -Method Post -ContentType 'application/json' -Body $body
Write-Host "Started job $($start.parseJobId) — initial status: $($start.status.status), processed $($start.status.processedRows)/$($start.status.totalRows)`n"

$samples = @()
$s = $start.status; $i = 0
while (($s.status -eq 'Running' -or $s.status -eq 'Queued') -and $i -lt 300) {
  Start-Sleep -Milliseconds 1000
  $s = Invoke-RestMethod -Uri "$base/api/parse/$($start.parseJobId)/status"
  $pct = [math]::Round(100 * $s.processedRows / $s.totalRows)
  Write-Host ("  t+{0,2}s  {1,3}/{2} ({3,3}%)  parsed={4} foundry={5} failed={6}" -f $i, $s.processedRows, $s.totalRows, $pct, $s.successRows, $s.foundryRows, $s.failedRows)
  $samples += $s.processedRows
  $i++
}
Write-Host "`nFinal: $($s.status) — $($s.successRows) parsed, $($s.failedRows) failed, $($s.foundryRows) via Foundry, $($s.regexRows) via regex"

$distinct = ($samples | Select-Object -Unique).Count
if ($s.status -eq 'Completed' -and $s.regexRows -eq 0 -and $distinct -ge 3) {
  Write-Host "`nLIVE-PROGRESS PROOF: PASS (processed advanced through $distinct distinct values; regex=0)" -ForegroundColor Green
} else {
  Write-Host "`nLIVE-PROGRESS PROOF: CHECK (status=$($s.status), distinctSteps=$distinct, regex=$($s.regexRows))" -ForegroundColor Yellow
}
Remove-Item $bigPath -ErrorAction SilentlyContinue
