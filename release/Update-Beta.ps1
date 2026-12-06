param([string]$GamePath)
$ErrorActionPreference='Stop'
if(!$GamePath){$GamePath=Read-Host 'Paste your Jibbers Playtest folder (Steam > Manage > Browse local files)'}
$g=(Resolve-Path -LiteralPath $GamePath.Trim().Trim('"')).Path
$manifest=Join-Path (Split-Path (Split-Path $g)) 'appmanifest_4397910.acf'
if(!(Test-Path -LiteralPath (Join-Path $g 'Jibbers.exe')) -or !(Test-Path -LiteralPath $manifest)){throw 'Not a Steam Jibbers Playtest folder. Select the folder containing Jibbers.exe.'}
$m=[IO.File]::ReadAllText($manifest)
if($m -notmatch '"appid"\s+"4397910"' -or $m -notmatch '"buildid"\s+"26701377"'){throw 'Unsupported Playtest build. This patch is for build 26701377.'}
if(Get-Process Jibbers -ErrorAction SilentlyContinue){throw 'Close Jibbers completely before updating.'}
$dst=Join-Path $g 'BepInEx\plugins\JibbersPlaytestDemoPort.dll'
$src=Join-Path $PSScriptRoot 'JibbersPlaytestDemoPort.dll'
if(!(Test-Path -LiteralPath $dst) -or !(Test-Path -LiteralPath $src)){throw 'Existing multiplayer beta plugin or update DLL missing. Extract the whole ZIP and install the original beta first.'}
if(!(Test-Path -LiteralPath (Join-Path $g 'BepInEx\core\BepInEx.Unity.IL2CPP.dll'))){throw 'Compatible BepInEx installation missing.'}
$backup=Join-Path $g ('JibbersBetaBackup-v023-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $backup|Out-Null
$old=Join-Path $backup 'JibbersPlaytestDemoPort.dll'
Copy-Item -LiteralPath $dst -Destination $old
$sha=[Security.Cryptography.SHA256]::Create()
try{
 Copy-Item -LiteralPath $src -Destination $dst -Force
 if([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($src))) -ne [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($dst)))){throw 'Plugin hash verification failed'}
 Write-Host 'SUCCESS: Multiplayer beta v0.2.3 installed. Your player name, settings, mods and game files were preserved.' -ForegroundColor Green
 Write-Host "Backup: $backup"
 Write-Host 'Launch through Steam, load Joyosa Park, press F7 and click JOIN THIS MAP.'
}catch{Copy-Item -LiteralPath $old -Destination $dst -Force;throw}
