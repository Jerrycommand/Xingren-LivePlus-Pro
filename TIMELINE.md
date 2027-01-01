# 从 Front Row 到星稔 Live+ Pro

从第一版只处理本地文件，到第二版接入 Windows 耳机输出，再到第三版引入神经网络，软件和模型沿着两条时间线演进。**软件 4.0 首次提供第二代模型，软件 5.1 才出现第四代。**

日常使用可选 [星稔 Live+ Pro 5.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v5.0.0)。想比较四代模型，可下载 [星稔 Live+ Pro 5.1 G4](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v5.1.0-g4)，打开「智能调音 → 神经网络 → 第四代·实验」。

## 八个 Windows 版本

按已公开 EXE 的 PE 时间戳排列，时区统一为 UTC+8。点击版本查看当版说明、校验文件和程序，点击源码查看对应标签。

| 构建时间 | 版本 | 默认网络 | 本版变化 | 下载 |
| --- | --- | --- | --- | --- |
| 2026-12-19 13:28:56 | [Front Row 1.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v1.0.0) | 无 | 独立播放器 | [EXE](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/download/v1.0.0/FrontRow.exe) · [源码](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/tree/v1.0.0) |
| 2026-12-20 12:30:27 | [Front Row 2.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v2.0.0) | 无 | 系统级耳机输出 | [EXE](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/download/v2.0.0/FrontRow-System-x64.exe) · [源码](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/tree/v2.0.0) |
| 2026-12-25 23:10:27 | [星稔 Live+ 3.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v3.0.0) | 第一代 | 更名与首代推理 | [EXE](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/download/v3.0.0/Xingren-LivePlus-3.0.0-win-x64.exe) · [源码](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/tree/v3.0.0) |
| 2026-12-25 23:59:01 | [星稔 Live+ 3.1](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v3.1.0) | 第一代 | 全屏声场 | [EXE](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/download/v3.1.0/Xingren-LivePlus-3.1.0-win-x64.exe) · [源码](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/tree/v3.1.0) |
| 2026-12-26 16:21:25 | [星稔 Live+ 4 Preview](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v4.0.0-preview) | 第一代 | 工作区与响度匹配 | [EXE](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/download/v4.0.0-preview/Xingren-LivePlus-4.0.0-Preview-win-x64.exe) · [源码](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/tree/v4.0.0-preview) |
| 2026-12-26 20:57:16 | [星稔 Live+ 4](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v4.0.0) | 第二代 | 模型选择与情绪力度 | [EXE](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/download/v4.0.0/Xingren-LivePlus-4.0.0-win-x64.exe) · [源码](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/tree/v4.0.0) |
| 2027-01-01 04:05:05 | [星稔 Live+ Pro 5.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v5.0.0) | 第三代 | 专业监听与短时上下文 | [EXE](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/download/v5.0.0/Xingren-LivePlus-Pro-5.0.0-win-x64.exe) · [源码](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/tree/v5.0.0) |
| 2027-01-01 12:49:01 | [星稔 Live+ Pro 5.1 G4](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v5.1.0-g4) | 第三代 | 第四代实验模型 | [EXE](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/download/v5.1.0-g4/Xingren-LivePlus-Pro-5.1.0-G4-win-x64.exe) · [源码](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/tree/v5.1.0-g4) |

## 三个容易混淆的版本节点

- **3.0 → 3.1**　3.1 在 12 月 25 日 23:59 完成构建，旧压缩包在次日 00:05 生成。这两版内嵌的音频插件逐字节一致，3.1 更新了界面、动画和全屏声场。
- **4 Preview → 4 正式版**　两者 Windows 文件版本均为 `4.0.0.0`。下午的预览版保留一代网络，晚上的正式版增加代际选择和二代模型。如有疑问，请核对下方哈希。
- **Pro 5.0 → 5.1 G4**　G4 指第四代控制模型。5.1 保留第三代为出厂默认值。表格列出 GitHub 发行文件的时间，5.1 为独立公开副本的重建时间。

## 每一版解决了什么

### 01　Front Row 1.0

仅处理播放器里打开的本地音乐。用 Ctrl+O 导入，按 B 比较低频、鼓点起音和空间反射。 这是唯一需要导入音乐的一代。无需安装系统宿主，关闭程序后即可删除 EXE。

### 02　Front Row 2.0

首次接入 Equalizer APO，播放器和浏览器共享同一耳机处理链。提供 16 个参数、5 个预设和 9.1.6 双耳虚拟声场。 这一代用信号分析和规则调整鼓点与齿音。关闭控制台后效果可以继续工作，按 B 才会旁路。

### 03　星稔 Live+ 3.0

Front Row 更名为星稔 Live+。加入首代本地推理、3D 舞台、强拍时的空间避让和密度保护。 强拍出现时收低反射声，为中间的人声与鼓点留出位置。

### 04　星稔 Live+ 3.1

引入 Direct3D 11 全屏声场，按 F11 进入，移除边缘色散，优化断续信号和调参时的界面刷新。 3.0 与 3.1 的音频插件 SHA-256 完全一致。已接入 3.0 的用户只需退出旧控制台，再启动 3.1。

### 05　星稔 Live+ 4 Preview

重排聆听、调音、智能与声位页面。16 个虚拟音响跟随各路电平运动，新增实时响度匹配并修复部分预设导出故障。 预览版与当晚的正式版都显示 4.0.0.0。可通过文件名、SHA-256 或是否有二代选择器区分。

### 06　星稔 Live+ 4

新增代际选择器、0–150% 情绪力度和八组重调预设。第二代跟随乐句变化、人声频段和鼓点起音，仍可切回第一代。 情绪力度调节的是声学控制量的变化幅度。关闭网络仍保留基础 DSP，使用 B 键才能比较完整旁路。

### 07　星稔 Live+ Pro 5.0

第三代加入过去 250 ms 和 1 s 的上下文。新增监听冻结与差值、迷你模式、键盘精调、撤销重做和 .xrp 预设。 按 4 打开监听，Ctrl+M 进入迷你模式，F4 打开数值面板。5.1 G4 是后续实验版，默认仍使用第三代。

### 08　星稔 Live+ Pro 5.1 G4

保留第三代默认值，第四代作为实验选项。进入「智能调音 → 神经网络 → 第四代·实验」手动开启。 第四代关注段落起伏，尚未确认对人声和鼓点或听者偏好有普遍优势。

## 校验与回退

以下是每个程序的 SHA-256。也可从对应发布页下载校验清单，在 PowerShell 中运行 `Get-FileHash -Algorithm SHA256 .\文件名.exe`。所有 EXE 均未签名。

| 版本标签 | SHA-256 |
| --- | --- |
| [v1.0.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v1.0.0) | `7b444304f28741a0c754bd2d1fc7d6d38b867335c82385460bdf51f36445c072` |
| [v2.0.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v2.0.0) | `45963441a1c526eb2228dc3ef514f4bc397b4a4bec722d535f83a581dbf2629a` |
| [v3.0.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v3.0.0) | `1ea2a8e2a93b82eac07bff7554046fd040614405ca1724328466825b1d2dc73f` |
| [v3.1.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v3.1.0) | `4cf61a7fd669b339c1b5cd0467e995c8e6032f36f75106179e3c0921224dc2e0` |
| [v4.0.0-preview](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v4.0.0-preview) | `dbb62cc50a42f3365587fe4d53622912ad5097277dc70c32c13647a2a31bd2d2` |
| [v4.0.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v4.0.0) | `4a22b1e733d63ca1a4124debaf3d918d8a0e58725357abf180f518191550bca8` |
| [v5.0.0](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v5.0.0) | `563ebd6d010f8be93e9dda0709e1341f952bf689110c68c4499aa3d813891dd4` |
| [v5.1.0-g4](https://github.com/Jerrycommand/Xingren-LivePlus-Pro/releases/tag/v5.1.0-g4) | `2a8df501443de567e97d59e807c5812f8657764a51b94f0868a97eb097c91414` |

1.0 只处理本地文件，2.0 起需要系统接入。回退前先保存预设，调低音量，再从当前版本移除处理段。旧版未必能识别新版本的配置，不要叠加两套插件。3.0 和 3.1 复用同一音频插件，正常接入后可直接切换控制台。

## 归档范围

1.0 至 5.0 为历史版本补发，按顺序将原程序和各版运行源码配对。历史标签对应整理过的可构建快照，构建脚本、说明与无素材检查工具按需补齐。Git 提交和 Release 的创建日期记录此次归档操作，原始构建时间以上表为准。5.1 的已发布标签保持不变。

只包含公开程序、运行源码、必要推理权重、构建工具脚本与适用的第三方声明。未公开训练素材、个人试听、日志或检查点。项目自有代码和权重尚未另行指定许可。历史版本未重新进行真实设备接入、端到端延迟和真人盲听测试。

[返回当前版本使用说明](README.md)
