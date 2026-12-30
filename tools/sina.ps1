# Modu kurar, oyunu Steam'den acar ve oz sinamayi calistirir. Kaydin kopyasiyla oynar.
param([string]$Bolum='', [switch]$Normal, [int]$Bekle=560,
  [string]$g='C:\Program Files (x86)\Steam\steamapps\common\Enter the Gungeon')
$k=Split-Path $PSScriptRoot
$kayit="$env:USERPROFILE\AppData\LocalLow\Dodge Roll\Enter the Gungeon"
$pf="$k\tools\oyun.pid"
if (Test-Path $pf) { $id=[int](Get-Content $pf); $p=Get-Process -Id $id -ErrorAction SilentlyContinue
  if ($p -and $p.ProcessName -eq 'EtG') { [void]$p.CloseMainWindow(); if (-not $p.WaitForExit(15000)) { Stop-Process -Id $id -Force; Start-Sleep 2 } } }
if (Get-Process EtG -ErrorAction SilentlyContinue) { 'Baska bir EtG acik, dokunulmadi.'; exit 1 }
Start-Sleep 2
$hedef=(Get-ChildItem "$g\BepInEx\plugins" -Recurse -Filter DortluYerel.dll | Select-Object -First 1).FullName
Copy-Item "$k\bin\Release\net35\DortluYerel.dll" $hedef -Force
$d="$g\BepInEx\DortluYerel"; New-Item -ItemType Directory -Force $d | Out-Null
Get-ChildItem $d -Filter 's*-*.png' | Remove-Item
if (-not $Normal) { Set-Content "$d\oz-sinama.txt" $Bolum -Encoding ascii }
$once=Get-ChildItem $kayit -Filter 'SlotA*' | Get-FileHash | ForEach-Object { $_.Hash }
$l="$g\BepInEx\LogOutput.log"; if (Test-Path $l) { Remove-Item $l }
Start-Process 'steam://rungameid/311690'
$son=(Get-Date).AddSeconds(60); while (-not ($p=Get-Process EtG -ErrorAction SilentlyContinue) -and (Get-Date) -lt $son) { Start-Sleep 1 }
if (-not $p) { 'Oyun acilmadi.'; exit 1 }
Set-Content $pf $p.Id; "PID $($p.Id)"
if ($Normal) { exit 0 }
$son=(Get-Date).AddSeconds($Bekle)
while ((Get-Date) -lt $son -and -not $p.HasExited) { Start-Sleep 3; if ((Test-Path $l) -and (Select-String -Path $l -Pattern 'SINAMA BITTI' -Quiet)) { break } }
$sonra=Get-ChildItem $kayit -Filter 'SlotA*' | Get-FileHash | ForEach-Object { $_.Hash }
"Asil kayit degisti mi: $((Compare-Object $once $sonra) -ne $null)"
Select-String -Path $l -Pattern 'SINAMA|Yamalar:|Yama tutmadi|HUD |bekleniyordu|Dortlu.*(Error|Warning)|\[Error' | Select-Object -ExpandProperty Line | Where-Object { $_ -notmatch 'Unable to find clip' } | Select-Object -First 220
