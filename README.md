# 星稔 Live+ Pro 5.0

Windows x64 历史归档 · 文件版本 5.0.0.0 · 默认三代控制模型

原始程序的 PE 时间戳换算为北京时间 **2027-01-01 04:05:05**。GitHub 的归档时间另计。公开的 EXE 保留历史构建内容，只改用英文文件名。

默认模型为三代 `src/pro_model.h`，引入过去 250 ms 和 1 s 的上下文，保留一代 `src/model.h` 与二代 `src/live4.h`。监听页可冻结曲线和比较差值，支持 .xrp 预设与撤销、重做。按 Ctrl + M 切换迷你模式，按 F4 打开数值面板。

| 下载文件 | SHA-256 |
| --- | --- |
| `Xingren-LivePlus-Pro-5.0.0-win-x64.exe` | `563ebd6d010f8be93e9dda0709e1341f952bf689110c68c4499aa3d813891dd4` |

## 使用与回退

适用 Windows 10/11 x64、.NET Framework 4.8、双声道耳机和共享输出，建议 48 kHz。独占播放或禁用系统增强可能绕过效果器。实时推理在本机运行，无需个人曲库、Live 音轨或训练环境。

1. 先核对 EXE 的 SHA-256，历史程序未签名。若已在使用更高版本，先导出当前调音，在**当前安装版**的系统接入页移除对应处理段，再退出控制台。旧程序可能无法识别更新的配置，避免叠加加载。
2. 降低音量，打开程序。在尚未接入时，点左下角波形可用无声诊断信号自检。需要系统级声音处理时，进入耳机接入页，沿用已有 Equalizer APO x64 或运行内置原版安装包。只选择实际耳机播放端点。首次接入可能需要管理员权限、暂时断音和重启，原版宿主可能修改全机音频进程保护设置。
3. 核实耳机后选择「接入此耳机」。正常播放时查看「处理生效」，按 **B** 并确认「原声已回传」，再按一次恢复。顶栏 A/B 用于比较两套调音。单独关闭网络仍会保留基础 DSP。
4. 回退时先在耳机接入页选「移除 Pro」，然后再关闭和删除该程序。退出控制台本身会留下系统处理。保留共享宿主、备份与其他版本的文件。遇到手改配置或被占用的插件时，先核查旧配置，停播后重试。

## 在独立副本中重建

使用 Windows x64 和 PowerShell 7，在源码根目录打开终端。准备 .NET Framework 4.8 的 Framework64 编译器及系统 D3D 编译组件。先把匹配的发行程序放入根目录，保留上面列出的英文文件名。

```powershell
.\restore-build.ps1
.\build-system.ps1
pwsh -NoProfile -File .\tests\ui-check.ps1
```

`restore-build.ps1` 会校验历史 EXE 的哈希，将音频插件、渲染器、宿主安装包及对应源码提取到 `work`，已有文件会保留。上述流程使用原版两个 DLL 重建控制台。若只拿到源码，也可从 [Equalizer APO 1.4.2 官方目录](https://sourceforge.net/projects/equalizerapo/files/1.4.2/) 获取 `EqualizerAPO-x64-1.4.2.exe` 和 `EqualizerAPO-src-1.4.2.zip` 放入 `work`，直接执行以下完整构建。构建脚本会核对宿主文件哈希。

**完整构建**需要重编音频与画面模块。使用 Zig 0.13.0 x64，把 zig.exe 加到 PATH 或用 `-Zig` 指定绝对路径。

```powershell
.\build-system.ps1 -Native -Scene -Zig zig
```

**归档复查使用的另一条完整构建路径**需要 Windows 上的 clang.exe / ld.lld.exe、Zig 0.13.0 的 MinGW 头文件与现有 x64 CRT 缓存。归档复查使用 NDK 28.2.13676358 的 LLVM。请替换下列路径为对应本地目录。

```powershell
$toolchain = @{
  LLVM = 'C:\tools\llvm\bin'
  ZigLib = 'C:\tools\zig\lib\libc'
  CRTCache = 'C:\tools\zig-global'
}
.\build-clang.ps1 @toolchain
.\build-scene-clang.ps1 @toolchain
.\build-system.ps1
pwsh -NoProfile -File .\tests\ui-check.ps1
```

构建会生成中文文件名的单文件程序。插件中间文件沿用 `work/FrontRow3.dll`，接入时使用 `XingrenPro.dll`。编译器和时间戳可能改变二进制哈希。

## 归档说明

历史发行包与此处 `src`、`licenses` 逐字节核对一致。归档补充了可移植的构建入口和脱离个人素材的界面测试。复用原版 DLL 重建控制台及使用 Clang 重建全部模块的两个副本，分别通过 73 项界面检查。未在本次归档中测试新机器上的 Zig 路径、实际耳机接入与卸载、端到端延迟或真人听感。

程序内含 Equalizer APO 1.4.2 x64 原版安装包、对应源码及 GPL 文本。参见 [第三方出处](licenses/NOTICE.md) 和 [GPL 文本](licenses/GPL-2.txt)。未附个人音频、训练记录和训练检查点。项目自有代码和推理权重未另行指定授权许可。
