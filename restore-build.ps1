param([string]$Exe="$PSScriptRoot\星稔 Live+ Pro G4.exe")
$ErrorActionPreference='Stop'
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
