param(
    [string]$LLVM="$HOME\AppData\Local\Android\Sdk\ndk\28.2.13676358\toolchains\llvm\prebuilt\windows-x86_64\bin",
    [string]$ZigLib=$env:ZIG_LIBC,
    [string]$CRTCache=$env:XR_CRT_CACHE
)
$ErrorActionPreference='Stop'
if (!$ZigLib -or !$CRTCache) {throw 'Supply -ZigLib and -CRTCache, or use build-system.ps1 -Native -Scene with Zig.'}
Set-Location -LiteralPath $PSScriptRoot
[void][IO.Directory]::CreateDirectory("$PSScriptRoot\work")
$flags=@('--target=x86_64-w64-windows-gnu','-isystem',"$ZigLib\include\any-windows-any",'-O3','-fno-stack-protector','-msse2')
$c='src\plugin.c'
& "$LLVM\clang.exe" @flags -c $c -o work\XingrenPro.o
if($LASTEXITCODE){throw 'compile'}
$files=Get-ChildItem -Path $CRTCache -Recurse -Include '*.lib','dllcrt2.obj'
$libs=@($files|Where-Object {$_.Name -like 'api-ms-win-crt*' -or $_.Name -in 'kernel32.lib','ntdll.lib','compiler_rt.lib'}|ForEach-Object FullName)
$crt=($files|Where-Object Name -eq 'dllcrt2.obj'|Select-Object -First 1).FullName
$mingw=($files|Where-Object Name -eq 'mingw32.lib' |Sort-Object Length -Descending| Select-Object -First 1).FullName
if(!$crt -or !$mingw){throw 'Need x64 MinGW CRT cache'}
& "$LLVM\ld.lld.exe" -flavor link /lldmingw /dll /machine:x64 /nodefaultlib /entry:DllMainCRTStartup /dynamicbase /nxcompat /opt:ref /opt:icf /out:work\FrontRow3.dll work\XingrenPro.o $crt $mingw @libs
if($LASTEXITCODE){throw 'link error'}
Get-FileHash -LiteralPath "work\FrontRow3.dll"
