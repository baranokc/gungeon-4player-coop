# Installs the build, starts the game through Steam and runs the self-test on a copy of the save.
param([string]$Section='', [switch]$Normal, [int]$Timeout=560,
  [string]$Game='C:\Program Files (x86)\Steam\steamapps\common\Enter the Gungeon')
$root=Split-Path $PSScriptRoot
$save="$env:USERPROFILE\AppData\LocalLow\Dodge Roll\Enter the Gungeon"
$pidFile="$root\tools\game.pid"
if (Test-Path $pidFile) { $id=[int](Get-Content $pidFile); $p=Get-Process -Id $id -ErrorAction SilentlyContinue
  if ($p -and $p.ProcessName -eq 'EtG') { [void]$p.CloseMainWindow(); if (-not $p.WaitForExit(15000)) { Stop-Process -Id $id -Force; Start-Sleep 2 } } }
if (Get-Process EtG -ErrorAction SilentlyContinue) { 'Another EtG is running, left alone.'; exit 1 }
Start-Sleep 2
$plugin="$Game\BepInEx\plugins\GungeonFourPlayer"; New-Item -ItemType Directory -Force $plugin | Out-Null
Copy-Item "$root\bin\Release\net35\GungeonFourPlayer.dll" $plugin -Force
$out="$Game\BepInEx\GungeonFourPlayer"; New-Item -ItemType Directory -Force $out | Out-Null
Get-ChildItem $out -Filter 's*-*.png' | Remove-Item
if (-not $Normal) { Set-Content "$out\self-test.txt" $Section -Encoding ascii }
$before=Get-ChildItem $save -Filter 'SlotA*' | Get-FileHash | ForEach-Object { $_.Hash }
$log="$Game\BepInEx\LogOutput.log"; if (Test-Path $log) { Remove-Item $log }
Start-Process 'steam://rungameid/311690'
$end=(Get-Date).AddSeconds(60); while (-not ($p=Get-Process EtG -ErrorAction SilentlyContinue) -and (Get-Date) -lt $end) { Start-Sleep 1 }
if (-not $p) { 'The game did not start.'; exit 1 }
Set-Content $pidFile $p.Id; "PID $($p.Id)"
if ($Normal) { exit 0 }
$end=(Get-Date).AddSeconds($Timeout)
while ((Get-Date) -lt $end -and -not $p.HasExited) { Start-Sleep 3; if ((Test-Path $log) -and (Select-String -Path $log -Pattern 'TEST FINISHED' -Quiet)) { break } }
$after=Get-ChildItem $save -Filter 'SlotA*' | Get-FileHash | ForEach-Object { $_.Hash }
"Real save changed: $((Compare-Object $before $after) -ne $null)"
Select-String -Path $log -CaseSensitive -Pattern 'TEST |SELF-TEST|Patches:|Patch failed|HUD |expected \d|\[Error' | Select-Object -ExpandProperty Line | Where-Object { $_ -notmatch 'Unable to find clip' } | Select-Object -First 220
