param([string]$Exe="$PSScriptRoot\Xingren-LivePlus-4.0.0-Preview-win-x64.exe")
$ErrorActionPreference='Stop'
$Exe=(Resolve-Path -LiteralPath $Exe).Path
if ((Get-FileHash -LiteralPath $Exe -Algorithm SHA256).Hash -ne 'dbb62cc50a42f3365587fe4d53622912ad5097277dc70c32c13647a2a31bd2d2') {throw 'Use the original historical release executable.'}
Set-Location -LiteralPath $PSScriptRoot
[void][IO.Directory]::CreateDirectory("$PSScriptRoot\work")
$resources=@{'effect'='FrontRow3.dll'; 'visuals'='Aurora.dll'; 'EqualizerAPO-x64-1.4.2.exe'='EqualizerAPO-x64-1.4.2.exe';'EqualizerAPO-src-1.4.2.zip'='EqualizerAPO-src-1.4.2.zip'}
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
