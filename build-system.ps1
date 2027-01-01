param([switch]$Native)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
if($Native){& .\build-native.ps1}
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dest=-join [char[]](0x8bd5,0x542c)
[void][IO.Directory]::CreateDirectory("$pwd\$dest")
$sha=@{'EqualizerAPO-src-1.4.2.zip'='BACD5C78BE71F3AAAB010684AB39F0E5C1BBB45FCD75CBB92C103A145A731DC4';'EqualizerAPO-x64-1.4.2.exe'='7403BE7427BBE1936A40DDED082829B6E217FC4F5990FEE5CBA501F0AE055AFA'}
foreach($name in $sha.Keys){if((Get-FileHash -LiteralPath "work\$name").Hash -ne $sha[$name]){throw $name}}
$common=@('/nologo','/platform:x64','/codepage:65001','/optimize+','/target:winexe','/win32manifest:src\app.manifest','src\UI.cs','src\Wasapi.cs')
$assets=@('/res:work\FrontRow2.dll,effect','/res:work\EqualizerAPO-x64-1.4.2.exe,EqualizerAPO-x64-1.4.2.exe','/res:work\EqualizerAPO-src-1.4.2.zip,EqualizerAPO-src-1.4.2.zip','/res:licenses\GPL-2.txt,GPL','/res:licenses\NOTICE.md,credits','/res:licenses\demo.txt,demo')
& $csc /out:FrontRow-System-x64.exe /unsafe @assets @common src\Console.cs src\Probe.cs src\Setup.cs src\Deploy.cs src\Bus.cs
if($LASTEXITCODE){throw "Control build failed"}
& $csc "/out:$dest\Compare.exe" @common src\Compare.cs src\Decoder.cs
if($LASTEXITCODE){throw "Comparison build failed"}
Get-FileHash -LiteralPath 'FrontRow-System-x64.exe',"$dest\Compare.exe" | Format-List Hash
