param([string]$GamePath,[string]$PlayerName='Friend')
$ErrorActionPreference='Stop'
if(!$GamePath){$GamePath=Read-Host 'Paste Jibbers Playtest folder from Steam Browse local files'}
$GamePath=$GamePath.Trim('"')
if(!$PSBoundParameters.ContainsKey('PlayerName')){$n=Read-Host 'Player name (letters, numbers, spaces, underscore, hyphen; Enter for Friend)';if($n){$PlayerName=$n}}
if($PlayerName -notmatch '^[A-Za-z0-9 _-]{1,24}$'){throw 'Invalid player name'}
$g=(Resolve-Path -LiteralPath $GamePath).Path
$manifest=Join-Path (Split-Path (Split-Path $g)) 'appmanifest_4397910.acf'
if(!(Test-Path -LiteralPath (Join-Path $g 'Jibbers.exe')) -or !(Test-Path -LiteralPath $manifest)){throw 'Steam Jibbers Playtest installation not found'}
$m=[IO.File]::ReadAllText($manifest)
if($m -notmatch '"appid"\s+"4397910"' -or $m -notmatch '"buildid"\s+"26701377"'){throw 'This beta requires Steam Playtest build 26701377. Do not install into a different build.'}
if(Get-Process Jibbers -ErrorAction SilentlyContinue){throw 'Close Jibbers before installing'}
$src=Join-Path $PSScriptRoot 'payload'
$paths=@('BepInEx','dotnet','winhttp.dll','doorstop_config.ini','.doorstop_version')
$present=@($paths|Where-Object {Test-Path -LiteralPath (Join-Path $g $_)})
if($present.Count -ne 0 -and $present.Count -ne $paths.Count){throw 'Partial loader installation; do not overwrite it. Contact the beta author.'}
if($present.Count -eq $paths.Count){
 if(!(Test-Path (Join-Path $g 'BepInEx\core\BepInEx.Unity.IL2CPP.dll'))){throw 'Existing loader is not recognized'}
 $sha=[Security.Cryptography.SHA256]::Create()
 foreach($f in @('BepInEx\core\BepInEx.Unity.IL2CPP.dll','BepInEx\core\Il2CppInterop.Runtime.dll','winhttp.dll')){
  $a=[BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes((Join-Path $g $f))))
  $b=[BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes((Join-Path $src $f))))
  if($a -ne $b){throw "Different existing loader: $f. Contact beta author."}
 }
}
$plugin=Join-Path $g 'BepInEx\plugins\JibbersPlaytestDemoPort.dll'
$config=Join-Path $g 'BepInEx\config\JibbersDemoPort.browser.json'
if(Test-Path (Join-Path $g 'BepInEx\plugins\JibbersPlaytestCommunity.dll')){throw 'Old experimental multiplayer plugin detected; contact beta author'}
$added=[Collections.Generic.List[string]]::new(); $touched=[Collections.Generic.List[string]]::new()
$backup=Join-Path $g ('JibbersBetaBackup-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
try{
 if($present.Count -eq 0){
  foreach($p in $paths){$dst=Join-Path $g $p;Copy-Item -LiteralPath (Join-Path $src $p) -Destination $dst -Recurse;$added.Add($dst)}
 }
 New-Item -ItemType Directory -Force (Split-Path $plugin),(Split-Path $config)|Out-Null
 foreach($file in @($plugin,$config)){if(Test-Path $file){New-Item -ItemType Directory -Force $backup|Out-Null;Copy-Item -LiteralPath $file -Destination $backup}}
 $touched.Add($plugin); Copy-Item -LiteralPath (Join-Path $src 'BepInEx\plugins\JibbersPlaytestDemoPort.dll') -Destination $plugin -Force
 $cfg=@{host='45.151.153.75';port=47650;pin_sha256='917346D193FF2F5C755389DFC5ABCAA2148A8FAE07E744FDA6ED91A5A15D116A';name=$PlayerName;seconds=3600}
 $touched.Add($config); [IO.File]::WriteAllText($config,($cfg|ConvertTo-Json -Compress))
 $sha=[Security.Cryptography.SHA256]::Create()
 if([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($plugin))) -ne [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes((Join-Path $src 'BepInEx\plugins\JibbersPlaytestDemoPort.dll'))))){throw 'Plugin hash mismatch'}
 Write-Host 'Installed. Launch Jibbers Playtest normally through Steam. Load a map and press F7.'
}catch{
 foreach($f in $touched){$b=Join-Path $backup (Split-Path $f -Leaf);if(Test-Path $b){Copy-Item $b $f -Force}elseif(Test-Path $f){Remove-Item -LiteralPath $f -Force}}
 foreach($p in $added){if(Test-Path $p){Remove-Item -LiteralPath $p -Recurse -Force}}
 throw
}
