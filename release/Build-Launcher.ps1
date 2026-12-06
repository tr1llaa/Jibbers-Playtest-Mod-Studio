param([switch]$Development)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$key=Join-Path $root 'launcher/ReleasePublicKey.txt'
if(!$Development -and !(Select-String -Path $key -Pattern 'BEGIN PUBLIC KEY' -Quiet)){throw 'Integrator public signing key required; use -Development only for testing.'}
dotnet publish (Join-Path $root 'launcher/Jibbers.Launcher.csproj') -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o (Join-Path $root 'launcher/bin/publish')
if($LASTEXITCODE -ne 0){throw 'Launcher publish failed'}
