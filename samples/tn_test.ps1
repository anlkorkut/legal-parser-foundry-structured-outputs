param([string]$Mode = "Foundry")
$ErrorActionPreference = "Stop"
$base = "http://localhost:5176"
$src = "c:\Users\anilkorkut\value-check-v2\storage\uploads\db9c8b8195a440138d77a28a6e8c267f_Sample Legal Data - TN.csv"
$rows = Import-Csv $src | Select-Object -First 12
$tmp = Join-Path $env:TEMP "tn12.csv"
$rows | Export-Csv $tmp -NoTypeInformation
$up = Invoke-RestMethod "$base/api/files/upload" -Method Post -Form @{ file = Get-Item $tmp }
$an = Invoke-RestMethod "$base/api/files/analyze-columns" -Method Post -ContentType "application/json" -Body (@{ fileId = $up.fileId } | ConvertTo-Json)
Write-Host "DETECTED legal column: $($an.detectedLegalColumn) (conf $([math]::Round($an.detectionConfidence,2)))"
Write-Host "WILL ADD: $($an.outputColumnsMissing -join ', ')"
$body = @{ fileId = $up.fileId; legalDescriptionColumn = $an.detectedLegalColumn; parserMode = $Mode; overwriteExistingValues = $false } | ConvertTo-Json
$st = Invoke-RestMethod "$base/api/parse" -Method Post -ContentType "application/json" -Body $body
$s = Invoke-RestMethod "$base/api/parse/$($st.parseJobId)/status"
while ($s.status -eq "Running" -or $s.status -eq "Queued") { Start-Sleep -Milliseconds 600; $s = Invoke-RestMethod "$base/api/parse/$($st.parseJobId)/status" }
Write-Host "PARSE: $($s.status) ok=$($s.successRows) fail=$($s.failedRows) foundry=$($s.foundryRows) regex=$($s.regexRows)"
$out = Join-Path $env:TEMP "tn12_out.csv"
Invoke-WebRequest "$base/api/parse/$($st.parseJobId)/download" -OutFile $out | Out-Null
$res = Import-Csv $out
Write-Host ""
Write-Host "OUTPUT COLUMNS:"
Write-Host ($res[0].PSObject.Properties.Name -join ", ")
Write-Host ""
foreach ($r in $res) {
  $leg = $r.Legal; if ($leg.Length -gt 46) { $leg = $leg.Substring(0,46) }
  Write-Host ("[{0,-46}] pt={1} Lot={2} Low={3} Hi={4} Sec={5} Sub=`"{6}`" rel={7}" -f $leg, $r.partial, $r.Lot, $r.LowLot, $r.HighLot, $r.Section, $r.SubName, $r.relationship_type)
}