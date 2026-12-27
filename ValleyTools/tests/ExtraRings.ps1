# Run with PowerShell 7 from the ValleyTools folder after building Release. No game or save writes.
$g='C:\Program Files (x86)\Steam\steamapps\common\Stardew Valley'; $ErrorActionPreference='Stop'
foreach($dll in 'MonoGame.Framework','xTile','Stardew Valley','StardewModdingAPI','smapi-internal/0Harmony'){[Reflection.Assembly]::LoadFrom("$g/$dll.dll") | Out-Null}
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path 'bin/Release/net6.0/StardewGCore.dll').Path)
$t=$a.GetType('ValleyTools.Features.ExtraRings',$true)
$p=[StardewValley.Menus.InventoryPage]
$o=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($p)
$o.equipmentIcons=[System.Collections.Generic.List[StardewValley.Menus.ClickableComponent]]::new()
$c=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([StardewValley.Menus.ClickableComponent])
$c.name='Left Ring'
$c.bounds=[Microsoft.Xna.Framework.Rectangle]::new(48,300,64,64)
$o.equipmentIcons.Add($c)
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$anchor=[Microsoft.Xna.Framework.Rectangle]::new(48,372,64,64)
$rects=[Collections.Generic.List[Microsoft.Xna.Framework.Rectangle]]::new()
foreach($i in 0..7){
 $r=$t.GetMethod('RingSlot',$flags).Invoke($null,@($anchor,$i))
 $rects.Add($r)
 foreach($point in @($r.Location,$r.Center,[Microsoft.Xna.Framework.Point]::new(($r.Right-1),($r.Bottom-1)))){
  $hit=$t.GetMethod('HitCell',$flags).Invoke($null,@($anchor,$point.X,$point.Y))
  if($hit -ne $(if($i -in 2..5){$i-2}else{-1})){throw 'Hit mismatch'}
 }
}
foreach($i in 0..3){
 foreach($m in 'Clothes','Stat'){$rects.Add($t.GetMethod($m,$flags).Invoke($null,@($anchor,$i)))}
}
$rects.Add($t.GetMethod('Portrait',$flags).Invoke($null,@($anchor)))
foreach($i in 0..5){$rects.Add([Microsoft.Xna.Framework.Rectangle]::new((448+62*$i),564,56,56))}
foreach($r in $rects){
 if($r.Left -lt 40 -or $r.Right -gt 840 -or $r.Top -lt 368 -or $r.Bottom -gt 632){throw "Outside panel $r"}
 foreach($other in $rects){if($r -ne $other -and $r.Intersects($other)){throw "Collision $r $other"}}
}
foreach($limit in 0,2,4){foreach($i in 0..3){
 if($t.GetMethod('Visible',$flags).Invoke($null,@($null,$i,$limit)) -ne ($i -lt $limit)){throw 'Lock state'}
}}
'Panel geometry, locked slots, hit tests passed'
$inv=[StardewValley.Inventories.Inventory]::new()
foreach($i in 0..3){$inv.Add($null)}
function Assert-Effects([string]$id,[int]$n){
 foreach($mult in $false,$true){
  $params=[object[]]::new(3);$params[0]=$inv;$params[1]=$id;$params[2]=$mult
  if($t.GetMethod('Effects',$flags).Invoke($null,$params) -ne $n){throw "Bad effect $id $n"}
 }
}
Assert-Effects '527' 0
foreach($i in 0..3){
 $ring=[StardewValley.Objects.Ring]::new()
 [StardewValley.Item].GetProperty('ItemId').SetValue($ring,'527')
 $inv[$i]=$ring
 Assert-Effects '527' ($i+1)
}
$inv[1]=$null
Assert-Effects '527' 3
Assert-Effects '810' 0
"Ring counts and multipliers: 14 checks OK"
$combo=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([StardewValley.Objects.CombinedRing])
# Initialize the real Ring net fields without needing the game's content database.
$init=[Reflection.Emit.DynamicMethod]::new('InitBaseRing',[void],[type[]]@([StardewValley.Objects.Ring]))
$il=$init.GetILGenerator()
$il.Emit([Reflection.Emit.OpCodes]::Ldarg_0)
$il.Emit([Reflection.Emit.OpCodes]::Call,[StardewValley.Objects.Ring].GetConstructor([type[]]@()))
$il.Emit([Reflection.Emit.OpCodes]::Ret)

$field=[StardewValley.Objects.CombinedRing].GetField('combinedRings')
$list=[Activator]::CreateInstance($field.FieldType)
$field.SetValue($combo,$list)
$init.Invoke($null,@($combo))
foreach($id in '527','810'){
 $part=[StardewValley.Objects.Ring]::new()
 [StardewValley.Item].GetProperty('ItemId').SetValue($part,$id)
 $list.Add($part)
}
$inv[1]=$combo
Assert-Effects '527' 4
Assert-Effects '810' 1
"Fused ring checks passed"

$settings=[ValleyTools.CheatSettings]::new()
function Assert-Limit([int]$expected) {
 if ($t.GetMethod('ConfiguredLimit',$flags).Invoke($null,@($settings)) -ne $expected){throw "Limit expected $expected"}
}
Assert-Limit 0
$settings.Set('items.extrarings',1)
Assert-Limit 4
foreach($n in 0..5){$settings.Set('items.ringslots',$n); Assert-Limit $(if($n -le 2){2}else{4})}
$settings=[ValleyTools.CheatSettings]::AllOff()
Assert-Limit 0
$bag=[StardewValley.Inventories.Inventory]::new()
$bag.Add([StardewValley.Objects.Ring]::new())
$bag.Add($null)
$t.GetMethod('Park',$flags).Invoke($null,@($inv,1,$combo))
Assert-Effects '810' 0
Assert-Effects '527' 3
$t.GetMethod('TryReturn',$flags).Invoke($null,@($inv,1,$bag,1))
if (![object]::ReferenceEquals($inv[5],$combo) -or $null -ne $bag[1]) {throw 'Full bag lost ring'}
$t.GetMethod('TryReturn',$flags).Invoke($null,@($inv,1,$bag,2))
if (![object]::ReferenceEquals($bag[1],$combo) -or $null -ne $inv[5]) {throw 'Ring return failed'}
$t.GetMethod('TryReturn',$flags).Invoke($null,@($inv,1,$bag,2))
if ($bag.Count -ne 2 -or $null -ne $inv[1]){throw 'Duplicate'}
'Limits, all-off, full bag and fused ring recovery OK'



$instructions=[Collections.Generic.List[HarmonyLib.CodeInstruction]]::new()
$dm=[Reflection.Emit.DynamicMethod]::new('TestPanel',[void],[type[]]@())
$gen=$dm.GetILGenerator()
$instructions.Add([HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Ldarg_1))
$instructions.Add([HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Ldsfld,[StardewValley.Game1].GetField('timeOfDay')))
$instructions.Add([HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Ldarg_0))
$instructions.Add([HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Ldfld,$p.GetField('organizeButton')))
$patched=$t.GetMethod('BeforeCursor',$flags).Invoke($null,@($instructions,$gen))
if(@($patched | Where-Object {$_.operand.Name -eq 'DrawPanel'}).Count -ne 1){throw 'Unexpected draw hook'}
'Draw hook insertion passed'
$list=[Activator]::CreateInstance([StardewValley.Farmer].GetField("trinketItems").FieldType)
$first=[StardewValley.Objects.Trinkets.Trinket]::new()
$second=[StardewValley.Objects.Trinkets.Trinket]::new()
$third=[StardewValley.Objects.Trinkets.Trinket]::new()
$swap=$t.GetMethod('ExchangeSecond',$flags)
$list.Add($first)
if($null -ne $swap.Invoke($null,@($list,$second)) -or ![object]::ReferenceEquals($second,$list[1])){throw "Equip failed"}
if(![object]::ReferenceEquals($swap.Invoke($null,@($list,$third)),$second)){throw "Swap failed"}
if(![object]::ReferenceEquals($swap.Invoke($null,@($list,$null)),$third)){throw "Remove failed"}
if($null -ne $list[1] -or ![object]::ReferenceEquals($first,$list[0])){throw "First slot changed"}
$list.Clear()
$null=$swap.Invoke($null,@($list,$second))
if($null -ne $list[0] -or ![object]::ReferenceEquals($second,$list[1])){throw "Empty first slot failed"}
'Second trinket equip, swap, remove and empty first slot passed'
$spacing=$a.GetType('ValleyTools.Features.TrinketSpacing',$true)
$sep=$spacing.GetMethod('Separation',$flags)
$v=[Microsoft.Xna.Framework.Vector2]::Zero
$tested=0
foreach($dx in -140,-72,-44,-8,0,8,44,72,140){
 foreach($dy in -100,-60,0,60,100){
  $pos=[Microsoft.Xna.Framework.Vector2]::new($dx,$dy)
  foreach($pa in $false,$true){foreach($pb in $false,$true){
   $x=$sep.Invoke($null,@($v,$pos,$true,$pa,$pb))
   $y=$sep.Invoke($null,@($v,$pos,$false,$pa,$pb))
   if([Math]::Abs($dx) -ge 72 -or [Math]::Abs($dy) -ge 96){
    if($x -ne 0 -or $y -ne 0){throw 'Distant companions displaced'}
   }elseif([Math]::Abs($dx+$y-$x) -lt 71.99){throw 'Overlap'}
   if($pa -ne $pb -and (($pa -and $x -ne 0) -or ($pb -and $y -ne 0))){throw 'Moved perched bird'}
   ++$tested
  }}
 }
}
"$tested spacing cases passed"
$bird=[StardewValley.Companions.FlyingCompanion]::new()
$spacing.GetField('Flit',$flags).GetValue($null).SetValue($bird,[Microsoft.Xna.Framework.Vector2]::new(8,5))
$spacing.GetField('Perched',$flags).GetValue($null).SetValue($bird,$true)
$center=$spacing.GetMethod('SpriteOffset',$flags).Invoke($null,@($bird))
if(!$spacing.GetMethod('Anchored',$flags).Invoke($null,@($bird)) -or $center.X -ne 8){throw 'Flying companion position failed'}
'Flight animation and perched state passed'

