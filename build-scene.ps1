param([string]$Zig='zig')
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory("$PSScriptRoot\work")
    if(!(Test-Path -LiteralPath $Zig)){$Zig="zig"}
    if(!$env:ZIG_GLOBAL_CACHE_DIR){$env:ZIG_GLOBAL_CACHE_DIR="$pwd\work\zig-global"}
    $env:ZIG_LOCAL_CACHE_DIR="$pwd\work\zig-local"
    $csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $csc /nologo /codepage:65001 /platform:x64 /out:work\CompileScene.exe tests\CompileScene.cs
    if($LASTEXITCODE){throw 'Shader tool build failed'}
    & .\work\CompileScene.exe
    if($LASTEXITCODE){throw 'Scene shader compilation failed'}
    & $Zig cc -target x86_64-windows-gnu -O2 -Wall -Wextra -std=c11 -Iwork -shared -s -o work\Aurora.dll src\Aurora.c -ld3d11 -ldxgi -ldxguid
    if($LASTEXITCODE){throw 'D3D11 renderer build failed'}
} finally {Pop-Location}
