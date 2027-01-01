# 星稔 Live+ Pro

Windows 耳机实时效果器 · **5.1 G4 实验版** · x64

[下载 Windows 单文件程序](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/download/v5.1.0-g4/Xingren-LivePlus-Pro-5.1.0-G4-win-x64.exe)　·　[版本说明与 SHA-256](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v5.1.0-g4)　·　[源码构建与测试](BUILD.md)

星稔在指定的耳机播放端点处理系统声音。继续使用平常的播放器、浏览器或音乐软件即可。音频运算和模型推理在本机 CPU 上完成，无需联网、独显或 Python。

## 历代版本

**[八版时间线](TIMELINE.md)**　每版均列出原始构建时间、程序、对应源码和 SHA-256。GitHub 的补发顺序与原始构建时间不同。

- **Front Row**　[1.0.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v1.0.0) → [2.0.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v2.0.0)
- **星稔 Live+**　[3.0.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v3.0.0) → [3.1.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v3.1.0) → [4.0.0-preview](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v4.0.0-preview) → [4.0.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v4.0.0)
- **星稔 Live+ Pro**　[5.0.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v5.0.0) → [5.1.0-g4](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v5.1.0-g4)

1.0 是独立播放器，2.0 起支持系统输出。正式版为 [Pro 5.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v5.0.0)，本页介绍后续的 5.1 实验版。两版均默认启用第三代模型。

## 从原声开始

1. **下载并核对文件**　选择 Release 下的 `.exe`，配套校验文件为 `SHA256SUMS.txt`。程序未签名。用 PowerShell 运行 `Get-FileHash .\Xingren-LivePlus-Pro-5.1.0-G4-win-x64.exe -Algorithm SHA256`，与校验文件逐字符比对。
2. **先试控制台**　打开程序。尚未接入时，可点左下角波形运行无声自检。自检只能确认本地处理链工作。
3. **接入耳机**　先导出现有预设，关闭旧版控制台并调低音量。点顶部耳机打开「系统接入」。已有可用的 Equalizer APO x64 时沿用。首次安装可选「安装原版宿主」，然后在「宿主设备选择器」中仅选择目标耳机播放端点。安装可能需要管理员权限及重启。
4. **确认生效**　核对设备后点「接入此耳机」。播放音乐，观察底栏「处理生效」。控制台获得焦点时按 **B**，等「原声已回传」后再按一次恢复。若无回传，检查播放器是否走同一端点、共享模式和系统音频增强。
5. **回退**　选择「系统接入 → 移除 G4」恢复原处理段。宿主和备份会保留。确认没有其他配置依赖宿主后，才单独卸载宿主。未接入时可直接删除单文件程序。

建议 Windows 10/11 x64、.NET Framework 4.8、48 kHz 立体声有线耳机。独占模式或关闭系统音频增强可能绕过效果器。升级接入会备份配置并暂停识别到的旧版处理段。手工改过的配置可能需要检查，避免两个版本同时加载。

## 调出合适的现场感

| 想比较什么 | 操作 |
| --- | --- |
| 原声与完整处理 | 用 B 旁路，等待底栏回传，固定播放器音量 |
| 三代与四代 | 在「智能调音 → 神经网络」选择「第四代·实验」，用 A/B 槽保留同一预设、力度和音量 |
| 只听基础 DSP | 将神经网络设为「关闭」。调低力度至零仍保留音色网络 |
| 方位和空间 | 用声场监听与独听辨别前方、侧方及高度，最后回到完整混音检查人声和鼓点 |

默认使用第三代。四代侧重跟随段落变化，人声和冲击感的优势仍需盲听验证。模型输出用于调节 DSP，运行时不匹配曲名、不读取 Live 录音。9.1.6 的虚拟方位最终混合成双耳信号。个体耳廓、耳机低频能力与佩戴密封会影响定位和下潜，耳机无法重现演唱会的全身体感。

## 发布边界

- [src](src) 包含控制台、音频插件、声场渲染与四代推理权重。模型文件为 `model.h`、`live4.h`、`pro_model.h` 和 `g4weights.h`。
- [tests](tests) 提供无需个人音乐的验证工具。[构建说明](BUILD.md) 列出实测条件、延迟边界和已知压力测试告警。
- 不提供个人录音、曲目清单、训练记录或训练检查点。本仓库用于构建和验证推理产品。
- 发行程序内含未经修改的 Equalizer APO 1.4.2 x64、对应源码及许可证，可从系统接入页导出。参见 [第三方声明](licenses/NOTICE.md) 和 [GPL 文本](licenses/GPL-2.txt)。项目自有代码和推理权重尚未另行指定授权许可。
