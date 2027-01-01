# 从源码构建 Windows x64 版本

在新的仓库副本根目录打开 PowerShell 7。准备 Windows x64、.NET Framework 4.8（含 Framework64 的 csc.exe）和系统 D3D 编译组件。脚本将中间文件写入 `work`。构建和下列测试无需接管耳机。

## 1. 准备宿主资源

可从 [Equalizer APO 1.4.2 原始发行目录](https://sourceforge.net/projects/equalizerapo/files/1.4.2/) 获取以下两份未修改文件，放入 `work`。构建脚本校验 SHA-256。

| 文件 | SHA-256 |
| --- | --- |
| EqualizerAPO-x64-1.4.2.exe | `7403be7427bbe1936a40dded082829b6e217fc4f5990fee5cba501f0ae055afa` |
| EqualizerAPO-src-1.4.2.zip | `bacd5c78be71f3aaab010684ab39f0e5c1bbb45fcd75cbb92c103a145a731dc4` |

另一种方式是将已验证的 [本站 Release](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v5.1.0-g4) 程序放在仓库根目录，从内嵌资源提取宿主、源码和两个本机 DLL。此操作只补缺失文件，已有文件会保留。仅使用已验证的程序集。

```powershell
$exe = (Resolve-Path '.\Xingren-LivePlus-Pro-5.1.0-G4-win-x64.exe').Path
if ((Get-FileHash -LiteralPath $exe).Hash -ne '2a8df501443de567e97d59e807c5812f8657764a51b94f0868a97eb097c91414') { throw 'SHA-256 mismatch' }
.\restore-build.ps1 -Exe $exe
```

只改控制台时，提取后执行 `.\build-system.ps1` 即可。修改 C、HLSL 或模型头文件后务必重编对应 DLL。

## 2. 重建全部组件

**Zig 路径**　准备 Zig 0.13.0 x64，加入 PATH 或将下方 zig 换为 zig.exe 绝对路径。此路径适合没有预建 MinGW 缓存的环境，本次发布未在全新机器上验证。

```powershell
.\build-system.ps1 -Native -Scene -Zig zig
```

**本次发布采用的 Clang 路径**　需要可编译 Windows GNU 目标的 clang.exe 和 ld.lld.exe、Zig 的 lib/libc 目录以及已生成的 x64 MinGW CRT 库缓存。发布机使用 NDK 28.2.13676358 中的 LLVM 和 Zig 0.13.0 的头文件及缓存。按实际路径替换以下示例。请使用只含兼容 x64 库的缓存。

```powershell
$toolchain = @{
    LLVM = 'C:\tools\llvm\bin'
    ZigLib = 'C:\tools\zig\lib\libc'
    CRTCache = 'C:\tools\zig-global'
}
.\build-clang.ps1 @toolchain
.\build-scene-clang.ps1 @toolchain
.\build-system.ps1
```

音频插件为 `work/FrontRow3.dll`，沿用内部文件名。渲染模块为 `work/Aurora.dll`。脚本将二者和宿主资源嵌入根目录下的 **星稔 Live+ Pro G4.exe**。发行时仅更改文件名。编译时间戳和工具链可能改变重建文件的散列。

## 3. 运行检查

先完成构建，保留生成的中文文件名。界面检查使用独立测试程序。其余测试需要 x64 Python 3 和 NumPy。宿主测试另需将原版宿主安装包解包到 `work/apo`，使 `work/apo/EqualizerAPO.dll` 及其依赖可用。

```powershell
pwsh -NoProfile -File .\tests\ui-check.ps1
python -B tests/quality4.py
python -B tests/perf4.py
python -B tests/apohost.py
```

## 4. 本次发布验证

Windows 11 x64，公开源码副本重建。控制台通过 99 项检查，覆盖旁路及效果回传等。合成信号经原版 Equalizer APO 进程内测试，48 kHz、每块 480 帧、每代 18,000 次回调，时间预算 10 ms。

| 模型 | 回调耗时 P99 | 最慢 | 超时次数 |
| --- | ---: | ---: | ---: |
| 三代 | 0.3469 ms | 1.7756 ms | 0 |
| 四代 | 0.3467 ms | 0.8222 ms | 0 |

直接插件压力测试在 192 kHz、每块 192 帧、不对称信号下，三代与四代各有 1 次超过 1 ms，最慢分别为 1.0418 和 1.0127 ms。建议日常用 48 kHz。回调耗时反映计算开销，未计入设备、系统缓冲和无线传输。上述测试不涉及真实耳机安装、跨设备兼容性、真人听感或长期疲劳度。
