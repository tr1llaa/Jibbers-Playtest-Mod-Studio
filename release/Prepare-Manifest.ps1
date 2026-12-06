param(
 [Parameter(Mandatory=$true)][string]$MultiplayerDll,
 [Parameter(Mandatory=$true)][string]$GraphicsDll,
 [ValidateSet('stable','beta')][string]$Channel='beta',
 [Parameter(Mandatory=$true)][version]$Version,
 [Parameter(Mandatory=$true)][long]$Sequence
)
$ErrorActionPreference='Stop'
if($Version -lt [version]'0.2.3' -or $Sequence -lt 1){throw 'Invalid version or sequence'}
function Hash([string]$p){
 $s=[IO.File]::OpenRead((Resolve-Path -LiteralPath $p).Path)
 $h=[Security.Cryptography.SHA256]::Create()
 try{[BitConverter]::ToString($h.ComputeHash($s)).Replace('-','')}finally{$s.Dispose();$h.Dispose()}
}
$manifest=[ordered]@{schema=1;channel=$Channel;appId='4397910';buildId='26701377';version=$Version.ToString();sequence=$Sequence;allowBaselineInterop=$false;allowFreshBootstrap=$false;loaderSha256='5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4';plugins=[ordered]@{'BepInEx/plugins/JibbersPlaytestDemoPort.dll'=(Hash $MultiplayerDll);'BepInEx/plugins/JibbersPlaytestSkybox.dll'=(Hash $GraphicsDll)}}
# Outputs draft JSON only; no signing, copying into game, or publishing.
$manifest | ConvertTo-Json -Depth 4
