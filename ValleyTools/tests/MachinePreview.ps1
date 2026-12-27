# Run from the G-Core fork with PowerShell 7 after a Release build.
$ErrorActionPreference = "Stop"
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Stardew Valley'
foreach ($dll in 'MonoGame.Framework','xTile','Stardew Valley','StardewValley.GameData','StardewModdingAPI','smapi-internal/0Harmony') {
    [void][Reflection.Assembly]::LoadFrom("$game/$dll.dll")
}
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path 'bin/Release/net6.0/StardewGCore.dll').Path)
$type = $assembly.GetType('ValleyTools.Features.InfoModule',$true)
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$depth = $type.GetField('previewDepth',$flags)
$allow = $type.GetMethod('AllowMachineWarning',$flags)
$preview = $type.GetMethod('PreviewOutput',$flags)
if (!$([StardewValley.Game1].GetMethod('showRedMessage',[type[]]@([string],[bool])))) {throw 'Missing Harmony target'}
foreach ($level in 0,1,2,1,0) {
    $depth.SetValue($null,$level)
    if ($allow.Invoke($null,$null) -ne ($level -eq 0)) {throw "Unexpected warning gate: $level"}
}
$rule = [StardewValley.GameData.Machines.MachineOutputRule]::new()
$rule.OutputItem = $null
$params = [object[]]::new(6)
$params[2] = $rule
if ($null -ne $preview.Invoke($null,$params)) {throw 'Empty recipe produced output'}
if (!$allow.Invoke($null,$null)) {throw 'Warning suppression leaked after empty recipe'}
$rule.OutputItem = [Collections.Generic.List[StardewValley.GameData.Machines.MachineItemOutput]]::new()
$rule.OutputItem.Add($null)
$failed=$false
try {$null=$preview.Invoke($null,$params)} catch {$failed=$true}
if (!$failed -or !$allow.Invoke($null,$null)) {throw 'Exception recovery failed'}
'Machine preview warning gate, nesting, missing output and exception cleanup passed'

