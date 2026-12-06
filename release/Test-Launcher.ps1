param([string]$ReadOnlyExistingPlaytest)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$dir=Join-Path $root 'launcher/bin'
New-Item -ItemType Directory -Force $dir | Out-Null
$zip=Join-Path $dir 'loader.zip'
$url='https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip'
if(!(Test-Path -LiteralPath $zip)){Invoke-WebRequest -UseBasicParsing $url -OutFile $zip}
$sha=[Security.Cryptography.SHA256]::Create()
$stream=[IO.File]::OpenRead($zip)
try{$actual=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','')}finally{$stream.Dispose();$sha.Dispose()}
if($actual -ne '5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4'){throw 'Upstream loader hash mismatch; do not use the archive.'}
$testArgs=@($root)
if($ReadOnlyExistingPlaytest){$testArgs+=$ReadOnlyExistingPlaytest}
dotnet run --project (Join-Path $root 'launcher/tests/Launcher.Tests.csproj') -c Release -- @testArgs
if($LASTEXITCODE -ne 0){throw 'Launcher fixture tests failed'}
