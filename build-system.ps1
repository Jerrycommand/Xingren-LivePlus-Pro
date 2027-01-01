param([switch]$Native,[switch]$Scene,[string]$Zig='zig')
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
if($Native){& .\build-native.ps1 -Zig $Zig}
if($Scene -or !(Test-Path -LiteralPath 'work\Aurora.dll') -or
    ((Get-Item -LiteralPath 'work\Aurora.dll').LastWriteTime -lt (Get-Item -LiteralPath 'src\Aurora.c').LastWriteTime) -or
    ((Get-Item -LiteralPath 'work\Aurora.dll').LastWriteTime -lt (Get-Item -LiteralPath 'src\Aurora.hlsl').LastWriteTime)){& .\build-scene.ps1 -Zig $Zig}
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dest=-join [char[]](0x8bd5,0x542c)
[void][IO.Directory]::CreateDirectory("$pwd\$dest")
$sha=@{'EqualizerAPO-src-1.4.2.zip'='BACD5C78BE71F3AAAB010684AB39F0E5C1BBB45FCD75CBB92C103A145A731DC4';'EqualizerAPO-x64-1.4.2.exe'='7403BE7427BBE1936A40DDED082829B6E217FC4F5990FEE5CBA501F0AE055AFA'}
foreach($name in $sha.Keys){if((Get-FileHash -LiteralPath "work\$name").Hash -ne $sha[$name]){throw $name}}
& $csc /nologo /codepage:65001 /out:work\Icon.exe src\Brand.cs tests\Icon.cs
if($LASTEXITCODE){throw "Icon compiler failed"}
& .\work\Icon.exe
if($LASTEXITCODE){throw "Icon build failed"}
$common=@('/nologo','/win32icon:work\Xingren.ico','/platform:x64','/codepage:65001','/optimize+','/target:winexe','/win32manifest:src\app.manifest','src\Brand.cs','src\Appearance.cs','src\Frame.cs','src\Polish.cs','src\UI.cs','src\Wasapi.cs')
$assets=@('/res:work\FrontRow3.dll,effect','/res:work\EqualizerAPO-x64-1.4.2.exe,EqualizerAPO-x64-1.4.2.exe','/res:work\EqualizerAPO-src-1.4.2.zip,EqualizerAPO-src-1.4.2.zip','/res:licenses\GPL-2.txt,GPL','/res:licenses\NOTICE.md,credits','/res:licenses\demo.txt,demo')
$name=(-join [char[]](0x661f,0x7a14))+" Live+"
& $csc "/out:$name.exe" /unsafe /res:work\Aurora.dll,visuals @assets @common src\Studio.cs src\Surface.cs src\Layers.cs src\Stage.cs src\Glass.cs src\Motion.cs src\Listener.cs src\Mix.cs src\Probe.cs src\Setup.cs src\Deploy.cs src\Bus.cs src\Arena.cs src\Cinema.cs src\Display.cs
if($LASTEXITCODE){throw "Control build failed"}
& $csc "/out:$dest\$name-$dest.exe" @common src\Compare.cs src\Decoder.cs
if($LASTEXITCODE){throw "Comparison build failed"}
Get-FileHash -LiteralPath "$name.exe","$dest\$name-$dest.exe" | Format-List Hash
