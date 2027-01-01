param([string]$Zig="$PSScriptRoot\work\toolchain\ziglang\zig.exe")
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
[void][IO.Directory]::CreateDirectory("$PSScriptRoot\work")
$env:ZIG_GLOBAL_CACHE_DIR="$pwd\work\zig-global"
$env:ZIG_LOCAL_CACHE_DIR="$pwd\work\zig-local"
& $Zig cc -target x86_64-windows-gnu -O3 -Wall -Wextra -shared -s -o work\FrontRow2.dll src\plugin.c
if($LASTEXITCODE){throw 'Native build failed'}
Get-FileHash work\FrontRow2.dll
