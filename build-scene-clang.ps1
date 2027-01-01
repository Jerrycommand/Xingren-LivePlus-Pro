param(
 [string]$LLVM="$HOME\AppData\Local\Android\Sdk\ndk\28.2.13676358\toolchains\llvm\prebuilt\windows-x86_64\bin",
 [string]$ZigLib=$env:ZIG_LIBC,
 [string]$CRTCache=$env:XR_CRT_CACHE
)
$ErrorActionPreference='Stop'
if (!$ZigLib -or !$CRTCache) {throw 'Supply -ZigLib and -CRTCache, or use build-system.ps1 -Native -Scene with Zig.'}
Push-Location -LiteralPath $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory("$pwd\work")
    $csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $csc /nologo /codepage:65001 /platform:x64 /out:work\CompileScene.exe tests\CompileScene.cs
    if($LASTEXITCODE){throw 'Shader tool build failed'}
    & .\work\CompileScene.exe
    if($LASTEXITCODE){throw 'Scene shader compilation failed'}
    $flags=@('--target=x86_64-w64-windows-gnu','-isystem',"$ziglib\include\any-windows-any",'-O2','-fno-stack-protector','-msse2','-std=c11','-Iwork')
    & "$llvm\clang.exe" @flags -c src\Aurora.c -o work\Aurora.o
    if($LASTEXITCODE){throw 'compile'}
    $files=Get-ChildItem -Path $CRTCache -Recurse -Include '*.lib','dllcrt2.obj'
    $libs=@($files|Where-Object {$_.Name -like 'api-ms-win-crt*' -or $_.Name -in 'kernel32.lib','ntdll.lib','compiler_rt.lib','d3d11.lib','dxgi.lib','dxguid.lib','uuid.lib'}|ForEach-Object FullName)
    $crtobj=($files|Where-Object Name -eq 'dllcrt2.obj'|Select-Object -First 1).FullName
    $mingw=($files|Where-Object Name -eq 'mingw32.lib' |Sort-Object Length -Descending| Select-Object -First 1).FullName
    & "$llvm\ld.lld.exe" -flavor link /lldmingw /dll /machine:x64 /nodefaultlib /entry:DllMainCRTStartup /dynamicbase /nxcompat /opt:ref /opt:icf /out:work\Aurora.dll work\Aurora.o $crtobj $mingw @libs
    if($LASTEXITCODE){throw 'link'};
    Get-FileHash -LiteralPath 'work\Aurora.dll'
} finally {Pop-Location}
