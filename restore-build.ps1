param([string]$Exe="$PSScriptRoot\Xingren-LivePlus-3.0.0-win-x64.exe")
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
[void][IO.Directory]::CreateDirectory("$PSScriptRoot\work")
$resources=@{'effect'='FrontRow3.dll'; 'EqualizerAPO-x64-1.4.2.exe'='EqualizerAPO-x64-1.4.2.exe';'EqualizerAPO-src-1.4.2.zip'='EqualizerAPO-src-1.4.2.zip'}
if ((Get-FileHash -LiteralPath $Exe).Hash -ne '1EA2A8E2A93B82EAC07BFF7554046FD040614405CA1724328466825B1D2DC73F'){throw 'Unexpected release SHA-256'}
$a=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($Exe))
foreach($k in $resources.Keys){
    $target=Join-Path "$PSScriptRoot\work" $resources[$k]
    if(Test-Path -LiteralPath $target){Write-Host "Keeping $target";continue}
    $s=$a.GetManifestResourceStream($k)
    if(!$s){throw "Missing $k"}
    $out=[IO.File]::Open($target,[IO.FileMode]::CreateNew)
    try{$s.CopyTo($out)}finally{$out.Dispose();$s.Dispose()}
    Get-FileHash -LiteralPath $target
}
