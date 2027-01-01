$ErrorActionPreference='Stop'
$g='D:\Steam\steamapps\common\Elven Watcher'
[void][Reflection.Assembly]::LoadFrom("$g\BepInEx\core\Mono.Cecil.dll")
$a=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$g\BepInEx\plugins\HeroineOutfits\HeroineOutfits.dll")
$colors=@(
 @('Северное сияние','d8fff2 70e9cf 32a8c5 6559aa 30245c'),
 @('Опаловый закат','fff0bc ffa585 e66d9c 9154a1 47275e'),
 @('Аметистовый лёд','f3f6ff b5b1ff 8374d7 4a478e 24204e'),
 @('Павлиньи','e7ffd1 65dca6 188eac 3557a2 252451'),
 @('Чёрная вишня','ffd6df c95b83 8d2459 511942 260f2b')
)
try{
 $t=$a.MainModule.Types | Where-Object FullName -eq 'HeroineOutfits.HairColour'
 $cctor=$t.Methods | Where-Object Name -eq '.cctor'
 $ctor=$t.Methods | Where-Object {$_.IsConstructor -and !$_.IsStatic}
 $ins=$cctor.Body.Instructions
 $arr=$ins | Where-Object {$_.OpCode.Name -eq 'newarr' -and $_.Operand.FullName -eq $t.FullName}
 $length=$arr.Previous
 if($length.OpCode.Name -ne 'ldc.i4.s' -or [int]$length.Operand -ne 10){throw 'Unexpected hair initializer'}
 $length.OpCode=[Mono.Cecil.Cil.OpCodes]::Ldc_I4;$length.Operand=[int]15
 $target=$ins | Where-Object {$_.OpCode.Name -eq 'stsfld' -and $_.Operand.FullName -match 'HairColour::All$'}
 if(!$target){throw 'Hair array field missing'}
 $il=$cctor.Body.GetILProcessor()
 for($i=0;$i -lt $colors.Count;$i++){
  $seq=@(
   [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Dup),
   [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldc_I4,[int](10+$i)),
   [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldstr,[string]$colors[$i][0]),
   [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldstr,[string]$colors[$i][1]),
   [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Newobj,[Mono.Cecil.MethodReference]$ctor),
   [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Stelem_Ref)
  )
  foreach($op in $seq){$il.InsertBefore($target,$op)}
 }
 $a.Name.Version=[Version]'1.8.0.0'
 foreach($ca in ($a.MainModule.Types | ForEach-Object {$_.CustomAttributes})){
  if($ca.AttributeType.FullName -eq 'BepInEx.BepInPlugin'){
   $arg=$ca.ConstructorArguments[2]
   $ca.ConstructorArguments[2]=[Mono.Cecil.CustomAttributeArgument]::new($arg.Type,'1.8.0')
  }
 }
 $a.Write((Join-Path (Resolve-Path work) 'HeroineOutfitsV18.dll'))
}finally{$a.Dispose()}
$p="$g\BepInEx\plugins\HeroineOutfits\HeroineOutfits.cs"
$s=[IO.File]::ReadAllText($p)
$start=$s.IndexOf('internal static readonly HairColour[] All')
$end=$s.IndexOf('};',$start)
if($start -lt 0 -or $end -lt 0){throw 'Source initializer missing'}
$prefix=$s.Substring(0,$end).TrimEnd()
$prefix+=','+[char]10
foreach($c in $colors){$prefix+='            new HairColour("'+$c[0]+'", "'+$c[1]+'"),'+[char]10}
$s=$prefix+'        '+$s.Substring($end)
$s=$s.Replace('1.7.0','1.8.0')
[IO.File]::WriteAllText((Join-Path (Resolve-Path work) 'HeroineOutfitsV18.cs'),$s,(New-Object Text.UTF8Encoding($true)))