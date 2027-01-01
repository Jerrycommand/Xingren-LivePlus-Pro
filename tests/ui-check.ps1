$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot -Parent)
$ErrorActionPreference='Stop'
 & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize+ /codepage:65001 /platform:x64 /win32manifest:src\app.manifest /out:work\ProCheck.exe tests\ProCheck.cs
if($LASTEXITCODE){throw 'compile'}
[void][IO.Directory]::CreateDirectory("$PSScriptRoot\..\evidence")
& .\work\ProCheck.exe |Tee-Object evidence\ui.txt
exit $LASTEXITCODE
