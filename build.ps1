# PowerShell, Windows x64, .NET Framework 4.8. No SDK, package download or install.
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if(!(Test-Path -LiteralPath $csc)){throw 'Missing .NET Framework 4.x x64 compiler'}
    $clips=-join [char[]](0x8bd5,0x542c)
    New-Item -ItemType Directory -Force -Path 'portable',$clips | Out-Null
    $shared=@('/nologo','/optimize+','/codepage:65001','/platform:x64','/target:winexe',
       '/win32manifest:src\app.manifest','src\UI.cs','src\Wasapi.cs','src\Decoder.cs')
    & $csc /out:portable\FrontRow.exe @shared src\FrontRow.cs src\Stage.cs src\StreamPlayer.cs
    if($LASTEXITCODE){throw 'Player build failed. Close the application and retry.'}
    & $csc "/out:$clips\Compare.exe" @shared src\Compare.cs
    if($LASTEXITCODE){throw 'Listening test build failed'}
    Get-FileHash -LiteralPath 'portable\FrontRow.exe',"$clips\Compare.exe" -Algorithm SHA256
} finally { Pop-Location }

