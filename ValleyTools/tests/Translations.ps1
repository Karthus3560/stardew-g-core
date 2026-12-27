# Run with PowerShell 7 from the ValleyTools folder. No game needed.
# Every text handed straight to Tr.T("...") must have a key in i18n/default.json, or translators never see it.
$ErrorActionPreference='Stop'
$json=Get-Content i18n/default.json -Raw | ConvertFrom-Json -AsHashtable
$keys=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase); foreach($e in $json.GetEnumerator()){ [void]$keys.Add($e.Key) }
$missing=[Collections.Generic.SortedSet[string]]::new()
foreach($f in @(Get-ChildItem Features,Framework -Filter *.cs) + (Get-Item ModEntry.cs)){
 foreach($m in [regex]::Matches((Get-Content $f -Raw),'Tr\.T\(\s*"((?:[^"\\\r\n]|\\.)*)"')){
  $t=[regex]::Unescape($m.Groups[1].Value)
  if(-not $keys.Contains($t)){ [void]$missing.Add("$($f.Name): $t") }
 }
}
if($missing.Count){ $missing | ForEach-Object { "  missing: $_" }; throw "$($missing.Count) Tr.T texts are not in i18n/default.json (run tools/extract_i18n.py)" }
'Every Tr.T text has a translation key'
