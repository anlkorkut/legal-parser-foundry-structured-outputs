# Exhaustive end-to-end test suite for the Value Check Legal Parser API (Value Check / SoftPro schema).
# Covers both parser modes, CSV + XLSX, background-job live progress, overwrite behavior,
# auto-detection of the "Legal" column, and the required output-column set.
$ErrorActionPreference = "Stop"
$base = "http://localhost:5176"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$csv = Join-Path $here "sample_legal_descriptions.csv"
$xlsx = Join-Path $here "sample_legal_descriptions.xlsx"

$required = @("Sub","SubName","SubName_NoFiling","Filing","Amendment","Replat","Phase","Block","Lot",
  "HighLot","LowLot","Tract","Parcel","Section","Township","QuarterSection","partial","subdivision",
  "plat","municipality","parcel_id","parent_reference","relationship_type")

$pass = 0; $fail = 0
function Assert($name, $cond, $detail = "") {
  if ($cond) { Write-Host "  PASS  $name" -ForegroundColor Green; $script:pass++ }
  else { Write-Host "  FAIL  $name  $detail" -ForegroundColor Red; $script:fail++ }
}
function Upload($p) { Invoke-RestMethod "$base/api/files/upload" -Method Post -Form @{ file = Get-Item $p } }
function Analyze($id) { Invoke-RestMethod "$base/api/files/analyze-columns" -Method Post -ContentType "application/json" -Body (@{ fileId = $id } | ConvertTo-Json) }
function StartParse($id, $col, $mode, $ow) { Invoke-RestMethod "$base/api/parse" -Method Post -ContentType "application/json" -Body (@{ fileId = $id; legalDescriptionColumn = $col; parserMode = $mode; overwriteExistingValues = $ow } | ConvertTo-Json) }
function JobStatus($j) { Invoke-RestMethod "$base/api/parse/$j/status" }
function WaitJob($j) { $s = JobStatus $j; $n = 0; while (($s.status -eq "Running" -or $s.status -eq "Queued") -and $n -lt 600) { Start-Sleep -Milliseconds 400; $s = JobStatus $j; $n++ }; $s }
function Parse($id, $col, $mode, $ow) { $x = StartParse $id $col $mode $ow; [pscustomobject]@{ parseJobId = $x.parseJobId; status = (WaitJob $x.parseJobId) } }
function Dl($j) { $tmp = Join-Path $env:TEMP "vc_$j.csv"; Invoke-WebRequest "$base/api/parse/$j/download" -OutFile $tmp | Out-Null; Import-Csv $tmp }

Write-Host "`n=== 1. Upload + auto-detect (CSV) ==="
$u = Upload $csv
Assert "CSV uploads, 15 rows" ($u.rowCount -eq 15) "got $($u.rowCount)"
$a = Analyze $u.fileId
Assert "Auto-detects Legal column" ($a.detectedLegalColumn -eq "Legal") "got $($a.detectedLegalColumn)"
Assert "Detection confidence > 0.9" ($a.detectionConfidence -gt 0.9) "got $($a.detectionConfidence)"
Assert "Adds 6 semantic columns" ($a.outputColumnsMissing.Count -eq 6) "got $($a.outputColumnsMissing.Count): $($a.outputColumnsMissing -join ',')"

Write-Host "`n=== 2. Background job + live progress ==="
$sp = StartParse $u.fileId "Legal" "Foundry" $false
Assert "POST /parse returns jobId immediately" ([bool]$sp.parseJobId)
Assert "Initial status Running/Queued" ($sp.status.status -in @("Running","Queued")) "got $($sp.status.status)"
$fin = WaitJob $sp.parseJobId
Assert "Job reaches Completed" ($fin.status -eq "Completed") "got $($fin.status)"
Assert "processedRows == totalRows" ($fin.processedRows -eq $fin.totalRows) "$($fin.processedRows)/$($fin.totalRows)"

Write-Host "`n=== 3. AI-ONLY (Foundry) must NOT use regex + correct columns ==="
$r = Parse $u.fileId "Legal" "Foundry" $false
$s = $r.status
Write-Host "  regex=$($s.regexRows) foundry=$($s.foundryRows) ok=$($s.successRows) fail=$($s.failedRows)"
Assert "regexRows == 0 (pure AI)" ($s.regexRows -eq 0) "got $($s.regexRows)"
Assert "foundryRows >= 13" ($s.foundryRows -ge 13) "got $($s.foundryRows)"
$rows = Dl $r.parseJobId
$cols = $rows[0].PSObject.Properties.Name
$missingReq = $required | Where-Object { $_ -notin $cols }
Assert "All 23 required output columns present" ($missingReq.Count -eq 0) "missing: $($missingReq -join ',')"
Assert "No 'parse_method' column" ("parse_method" -notin $cols)
Assert "No 'confidence' column" ("confidence" -notin $cols)
Assert "Original 'Legal' + 'ID' preserved" (("Legal" -in $cols) -and ("ID" -in $cols))

Write-Host "`n=== 4. Field values (TN patterns) ==="
$vc1 = $rows | Where-Object { $_.ID -eq "VC-1" }
Assert "VC-1 partial=Y" ($vc1.partial -eq "Y") "got '$($vc1.partial)'"
Assert "VC-1 Lot=98" ($vc1.Lot -eq "98") "got '$($vc1.Lot)'"
Assert "VC-1 Section=5" ($vc1.Section -eq "5") "got '$($vc1.Section)'"
Assert "VC-1 SubName has GRIZZARD" ($vc1.SubName -match "GRIZZARD") "got '$($vc1.SubName)'"

Write-Host "`n=== 5. No-overwrite + overwrite (pre-filled SubName on VC-5) ==="
$vc5 = $rows | Where-Object { $_.ID -eq "VC-5" }
Assert "Pre-filled SubName preserved (overwrite off)" ($vc5.SubName -eq "Red Hawk Trail (pre-filled)") "got '$($vc5.SubName)'"
$r2 = Parse $u.fileId "Legal" "Foundry" $true
$vc5b = (Dl $r2.parseJobId) | Where-Object { $_.ID -eq "VC-5" }
Assert "Overwrite replaces pre-filled SubName" ($vc5b.SubName -ne "Red Hawk Trail (pre-filled)" -and $vc5b.SubName) "got '$($vc5b.SubName)'"

Write-Host "`n=== 6. REGEX + FOUNDRY FALLBACK (mix) ==="
$r3 = Parse $u.fileId "Legal" "RegexPlusFoundry" $false
$s3 = $r3.status
Write-Host "  regex=$($s3.regexRows) foundry=$($s3.foundryRows)"
Assert "regexRows > 0 (clean rows)" ($s3.regexRows -gt 0) "got $($s3.regexRows)"
Assert "foundryRows > 0 (lineage rows escalate)" ($s3.foundryRows -gt 0) "got $($s3.foundryRows)"

Write-Host "`n=== 7. XLSX in AI-only mode ==="
$ux = Upload $xlsx
Assert "XLSX uploads, 15 rows" ($ux.rowCount -eq 15) "got $($ux.rowCount)"
$rx = Parse $ux.fileId "Legal" "Foundry" $false
Assert "XLSX AI-only: regex == 0" ($rx.status.regexRows -eq 0) "got $($rx.status.regexRows)"
Assert "XLSX AI-only: foundry >= 13" ($rx.status.foundryRows -ge 13) "got $($rx.status.foundryRows)"

Write-Host "`n================ RESULT: $pass passed, $fail failed ================" -ForegroundColor $(if ($fail -eq 0) { "Green" } else { "Red" })
if ($fail -gt 0) { exit 1 }