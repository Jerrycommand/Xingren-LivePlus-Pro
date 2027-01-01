param([string]$Zig='zig')
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
[void][IO.Directory]::CreateDirectory("$PSScriptRoot\work")
if(!(Test-Path $Zig)){$Zig='zig'}
if(!$env:ZIG_GLOBAL_CACHE_DIR){$env:ZIG_GLOBAL_CACHE_DIR="$pwd\work\zig-global"}
$env:ZIG_LOCAL_CACHE_DIR="$pwd\work\zig-local"
& $Zig cc -target x86_64-windows-gnu -O3 -Wall -Wextra -shared -s -o work\FrontRow3.dll src\plugin.c
if($LASTEXITCODE){throw 'Native build failed'}
Get-FileHash work\FrontRow3.dll
