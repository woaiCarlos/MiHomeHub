# macOS 端口规格（macos-port）

本规格描述归档后 MiHomeHub 在 macOS 上的完整行为。Windows 版行为保持不变；同一份 C#/XAML 代码同时产出 Windows 与 macOS 包。

## ADDED Requirements

### Requirement: 工程与启动

系统 SHALL 在 macOS 上以 Avalonia 11.3.9 的 macOS 原生后端（`Avalonia.Native`）构建并运行，产出可双击启动的 `.app`；构建目标 SHALL 同时覆盖 `osx-arm64` 与 `osx-x64`。

- 启动初始化 SHALL NOT 依赖仅 Windows 可用的 API；`Win32PlatformOptions` 等 Windows 专属选项 SHALL 仅在 Windows 平台生效。
- `Program.cs` SHALL NOT 再以 `[SupportedOSPlatform("windows")]` 整体标注。
- 默认字体 SHALL 使用跨平台可得的字体族（macOS 侧以 PingFang SC 为首选回退），界面 SHALL NOT 出现缺字方块。
- 同一份代码在 Windows 上的构建 SHALL 仍然成功，Windows 行为 SHALL NOT 因 macOS 适配而回退。
- 验收：A1

#### Scenario: 在 macOS 上启动并加载设备列表

- **验收：A1**
- **WHEN** 用户双击安装后的 `.app`
- **THEN** 主窗口正常显示，登录态可恢复，并从云端加载出设备列表

#### Scenario: Windows 构建不回退

- **验收：A1**
- **WHEN** 在 Windows 或 macOS 上执行 `dotnet build -r win-x64`
- **THEN** 编译成功且既有 Windows 功能不受影响

### Requirement: 云端与登录

系统 SHALL 复用现有云端协议实现：设备控制请求全部发往 `api.mijia.tech` 的 `/appgateway/miot/...` 接口；请求/响应加解密 SHALL 与 Windows 版完全一致（自研 RC4 + SHA1/SHA256 + Base64 + gzip，含既有 `Discard(1024)` 行为）。

- 米家扫码登录 SHALL 完整可用，包括 `account.xiaomi.com` 长轮询取码与 Cookie 会话维持。
- 凭据中的敏感字段 SHALL 存放于 macOS Keychain，SHALL NOT 再以明文写入本地 JSON；非敏感偏好数据仍可存本地 JSON。
- 局域网直连能力（HubGeek 网关极客版、go2rtc 摄像头桥）SHALL 保持既有端口与行为。

- 验收：A2 A3

#### Scenario: 扫码登录并持久化会话

- **验收：A2**
- **WHEN** 用户在 macOS 版中扫码登录
- **THEN** 登录成功，会话可用，且敏感凭据可在 Keychain 中查到而不再出现在本地 JSON 明文里

#### Scenario: 控制设备

- **验收：A3**
- **WHEN** 用户在 macOS 版中开关设备或调节参数
- **THEN** 请求按与 Windows 版相同的加解密与接口路径发送，设备状态得到刷新

### Requirement: 功能行为对齐

设备列表、分组/场景、设置项、面板交互等业务行为 SHALL 与 Windows 版一致，由同一份 C# 代码实现；本地数据（`desktop.json`、`MiHomeHub.settings.json` 等）SHALL 保持既有结构与位置语义。

- macOS SHALL NOT 引入第二套业务逻辑副本。
- 更新检查 SHALL 沿用现有 `update.json` + GitHub Release 机制。

- 验收：A3 A6

#### Scenario: 分组与场景触发

- **验收：A3**
- **WHEN** 用户触发一个场景或分组
- **THEN** 行为与 Windows 版一致，设备状态刷新正确

### Requirement: 界面与桌面组件

主窗口、设备卡片、设置面板、各类弹窗与托盘菜单 SHALL 在 macOS 上正常渲染并可交互；样式来源 SHALL 为既有 `Themes/` 与 XAML，SHALL NOT 另起一套 macOS 专用视觉设计。

- 桌面组件 SHALL 复用既有 `Desktop*.axaml` 卡片界面，仅在窗口层级与外观合成上做平台适配。
- 窗口圆角与阴影观感 SHALL 接近 Windows 版（macOS 侧不使用 DWM 圆角，改由 AppKit 侧实现等价效果）。

- 验收：A1 A4 A6

#### Scenario: 打开设置与设备面板

- **验收：A1**
- **WHEN** 用户打开设置或设备详情面板
- **THEN** 界面完整显示，无缺失控件或字体回退错误

#### Scenario: 桌面卡片沿用既有 XAML

- **验收：A6**
- **WHEN** 用户开启桌面组件
- **THEN** 卡片外观与 Windows 版一致（同一套 XAML 渲染），差异只出现在平台合成层（亚克力/阴影实现方式）

### Requirement: 渲染与控件

自绘控件（趋势图 `TrendChart`、圆形进度环 `CircularProgress`、语音条 `VoiceBars`、风扇转速表）SHALL 在 macOS 后端正常绘制；导航图标（`Assets/Nav/*.svg`，23 个）与设备图标（小米 CDN PNG，经 `device-icons.json.gz` 映射）SHALL 正常显示。

- 若 macOS 后端对 SVG 或自绘路径支持不足，SHALL 通过既有 `Avalonia.Svg.Skia` 依赖或预转换为 PDF/PNG 解决，SHALL NOT 出现空白图标。

- 验收：A8

#### Scenario: 设备图标与导航图标显示

- **验收：A8**
- **WHEN** 用户浏览设备列表并切换导航
- **THEN** 所有图标正常显示，无空白、无缺字方块

#### Scenario: 自绘图表渲染

- **验收：A8**
- **WHEN** 用户查看带趋势图或进度环的设备卡片
- **THEN** 图表、进度环按数据正确绘制

### Requirement: 桌面组件

桌面组件 SHALL 以分区卡片形式贴在 macOS 桌面层：位于壁纸之上、其它应用窗口之下，SHALL NOT 抢焦点、不干扰正常窗口操作。

- 卡片位置、尺寸与分区布局 SHALL 持久化在既有 `desktop.json` 结构中，重启后恢复。
- 多显示器场景下 SHALL 按各屏虚拟坐标重新落位。
- 收起/呼出 SHALL 通过菜单栏开关与全局快捷键完成（macOS 用 Carbon `RegisterEventHotKey`，零辅助功能权限；默认 `Alt+Cmd+D`，设置页可换）。macOS 上 SHALL NOT 依赖 CGEventTap 双击桌面识别（自签重编译后授权会被系统重置）；Windows 版 SHALL 沿用既有 `DoubleClickDesktopToggles` 开关与双击桌面触发。
- 圆角与半透明观感 SHALL 通过 AppKit 侧实现（`NSWindow` 圆角/遮罩 + 毛玻璃合成）逼近 Windows 版。

- 验收：A6 A7

#### Scenario: 桌面卡片显示层级

- **验收：A6**
- **WHEN** 用户开启桌面组件并打开其它应用窗口
- **THEN** 桌面卡片仍可见且位于窗口之下，切换应用不改变其层级

#### Scenario: 位置持久化

- **验收：A6**
- **WHEN** 用户拖动桌面卡片后退出并重启应用
- **THEN** 卡片回到上次保存的位置与分区布局

#### Scenario: 收起与呼出

- **验收：A7**
- **WHEN** 用户按下设定的全局快捷键（macOS）或点击菜单栏的显隐项（macOS），或（仅 Windows）双击桌面空白处
- **THEN** 桌面卡片隐藏或重新显示；在 Windows 上双击落在桌面图标或本应用卡片上时不触发

### Requirement: 平台能力映射

Windows 平台层能力 SHALL 在 macOS 上有等价实现或明确不做：

| Windows 实现 | macOS 等价 |
| --- | --- |
| 全局热键（`GlobalHotkeyService`） | Avalonia 11.3.9 无 `GlobalHotKey` 类型：设备级快捷键与桌面组件显隐统一走 Carbon `RegisterEventHotKey`（免辅助功能权限、可同时注册多条，`Services/MacOS/MacOsCarbonHotkey.cs` + `Services/MacOS/MacOsHotkeyService.cs`）；CGEventTap 仅用于录制组合键 |
| 托盘图标与菜单（`TrayIconHost`、`TrayMenuWindow`） | Avalonia 内置 `TrayIcon`（macOS 上 `TrayIcon.Clicked` 不触发，交互统一走托盘原生菜单） |
| DPAPI 凭据存储（`DpapiStore`） | macOS Keychain |
| 启动项注册（`StartupRegistration`） | LaunchAgent / `SMAppService` |
| 窗口层级与亚克力（`DesktopNative`、`DesktopEmbed`） | AppKit `NSWindow` shim（层级、collectionBehavior、毛玻璃、圆角、鼠标穿透） |
| 遥测（`TelemetryService`） | macOS 不启用 |
| 内存裁剪（`MemoryTrimmer`） | macOS 不启用 |
| Windows 安装器与注册表（`Setup/SetupEntry`、`Setup/SetupRegistry`、`installer/`） | macOS 不使用，改为 `.app`/`.dmg` |

- 验收：A2 A4 A5 A10

#### Scenario: 托盘菜单

- **验收：A4**
- **WHEN** 用户点击菜单栏托盘图标
- **THEN** 菜单项（显示/隐藏主窗口、桌面组件入口、设置、退出）均可点击且行为正确

#### Scenario: 全局快捷键

- **验收：A5**
- **WHEN** 用户在设置中注册一个全局快捷键并触发
- **THEN** 对应功能被调用，即使应用窗口不在前台

#### Scenario: 开机自启

- **验收：A10**
- **WHEN** 用户在设置中开启开机自启后重新登录系统
- **THEN** 应用自动启动；关闭该设置后对应注册项被清理

### Requirement: 打包与分发

macOS 产物 SHALL 以标准 `.app` bundle 结构产出（含 `Info.plist` 必填字段、`LSMinimumSystemVersion=14.0`、图标），并提供 `.dmg` 分发件。

- 签名 SHALL 使用 Hardened Runtime，且 SHALL 包含 `com.apple.security.cs.allow-jit` 等 .NET 必需 entitlement。
- 打包脚本 SHALL 支持可选公证（`xcrun notarytool` + `stapler`），当前默认关闭（无付费 Apple Developer ID）。
- README SHALL 说明安装方式与 Gatekeeper 处理步骤（首次打开需「右键 → 打开」或 `xattr -dr com.apple.quarantine`）。
- CI SHALL 为 `osx-arm64` 与 `osx-x64` 分别构建产物，并把 macOS 产物挂到 GitHub Release 清单。
- 验收：A11 A12

#### Scenario: 构建 macOS 安装包

- **验收：A12**
- **WHEN** 在 macOS 上执行打包脚本
- **THEN** 生成可安装的 `.app` 与 `.dmg`，签名信息可被 `codesign -dv` 读出，README 中含 Gatekeeper 绕过说明

#### Scenario: 发布检查更新

- **验收：A11**
- **WHEN** macOS 版启动并检测到 GitHub Release 有新版本
- **THEN** 按既有 GitHub Release 更新机制提示更新（macOS 端读按架构分开的 `update-macos-<rid>.json`；仓库根的 `update.json` 只服务 Windows 客户端，两条渠道互不干扰），Release 清单中包含 macOS 产物条目

### Requirement: 许可与交付

macOS 版为上游 GPL-3.0-only 项目的衍生作品，SHALL 同样以 GPL-3.0 开源；交付仓库 SHALL 保持公开并提供完整对应源码，SHALL 保留上游版权声明与 `NOTICE`/`THIRD-PARTY-NOTICES.md`。

- 每轮实现 SHALL push 到用户仓库 `https://github.com/woaiCarlos/MiHomeHub`（上游 `Feiyudevs/MiHomeHub` 的 fork），SHALL NOT 向上游推送。
- 验收：A13

#### Scenario: 仓库与许可合规

- **验收：A13**
- **WHEN** 检查交付仓库
- **THEN** 仓库公开、包含完整源码、许可证与上游署名完整保留
