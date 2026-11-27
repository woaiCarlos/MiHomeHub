# 目标

用 Avalonia 跨平台路线把 MiHomeHub 原样搬到 macOS：保留现有 C# 代码与 XAML UI，不做 Swift/UIKit 重写，交付一个功能与 Windows 版对齐、可在 macOS 上安装运行的 `.app`（.dmg）版本。

原始请求：「看一下这个项目，评估一下是否可以用Swift 写一遍，一模一样就行。等于是给这个项目写个 mac 版」，用户最终决定：「/comet 就用Avalonia 方案」。

交付目标：用户自己的公开仓库 https://github.com/woaiCarlos/MiHomeHub（Feiyudevs/MiHomeHub 的 fork），每轮实现都 git push。

# 范围

## 目录结构

### 新建

| 路径 | 职责 |
| --- | --- |
| `Services/MacOS/MacOsWindowInterop.cs` | Avalonia 平台句柄 → NSWindow 的 AppKit 胶水：桌面层级（`kCGDesktopIconWindowLevel`）、`collectionBehavior`（Stationary/CanJoinAllSpaces/IgnoresCycle）、鼠标穿透、圆角/毛玻璃、`ignoresMouseEvents`。仅在 `osx` 编译 |
| `Services/MacOS/MacOsCarbonHotkey.cs` | macOS 上「收起/呼出桌面组件」的最终实现：Carbon `RegisterEventHotKey` 全局快捷键（免辅助功能权限）+ 菜单栏开关。**原计划的 `Services/MacOS/DesktopDoubleClickWatcher.cs`（CGEventTap 双击桌面）已按用户确认取消** —— 自签分发每次重编译签名都会变，辅助功能授权会被系统重置，方案不稳定 |
| `Services/MacOS/MacOsKeychain.cs` | 登录凭据（auth.json 等敏感字段）改存 macOS Keychain，替代 Windows DPAPI |
| `Services/MacOS/MacOsLaunchAgent.cs` | 开机自启，替代 Windows 启动项注册 |
| `build/macos/` | macOS 打包脚本：`Info.plist`、`entitlements`（含 `com.apple.security.cs.allow-jit`）、签名、公证（`xcrun notarytool`）、staple、DMG 制作 |
| `.github/workflows/macos-release.yml` | 在 macOS runner 上出 arm64/x64 包并挂到 GitHub Release（可复用现有 release 流程） |

### 修改

| 路径 | 改动 |
| --- | --- |
| `MiHomeHub.csproj` | 增加 `osx-arm64` / `osx-x64` RID；按平台条件包含原生胶水；保留 `PublishSingleFile` 等既有发布设置；Windows 专用打包参数移到 `win-x64` 条件段 |
| `Program.cs` | 去掉 `[SupportedOSPlatform("windows")]` 与 `Win32PlatformOptions`；按平台选择 `UsePlatformDetect` / macOS 原生选项；字体回退改为 macOS 可用字体 |
| `Services/DesktopEmbed.cs`、`Services/DesktopNative.cs`、`Services/DesktopDoubleClickHook.cs` | 平台分派：Windows 保留原 Win32 实现，macOS 走 `Services/MacOS/*` shim |
| `Services/GlobalHotkeyService.cs`、`Views/TrayMenuWindow.axaml.cs`、`Services/TrayIconHost.cs` | 托盘图标用 Avalonia 内置 `TrayIcon`（macOS 上 `TrayIcon.Clicked` 不触发，交互统一走原生菜单）。**全局热键：Avalonia 11.3.9 没有 `GlobalHotKey` 类型** —— macOS 上设备级全局热键与桌面组件显隐统一走 Carbon `RegisterEventHotKey`（免辅助功能权限，支持同时注册多条，每条绑定独立 comboId）；CGEventTap 只用于「录制组合键」，没辅助功能权限时退化为窗口内录制。Windows 行为保持不变 |
| `Services/Setup/SetupEntry.cs`、`Services/Setup/SetupRegistry.cs`、`installer/MiHomeHub.Setup/*` | macOS 不使用 Windows 安装器/注册表逻辑，改为 `.app`/`.dmg` 分发；Windows 安装器保持原样 |
| `ViewModels/MainViewModel.Auth.cs` | 凭据持久化按平台分派（macOS → Keychain） |
| `Services/StartupRegistration.cs` | macOS → LaunchAgent/SMAppService |
| `Services/TelemetryService.cs`、`Services/MemoryTrimmer.cs` | macOS 不启用（无对应需求，Windows 行为不变） |
| `Assets/Nav/*.svg`（23 个） | macOS 渲染路径确认可用（项目已依赖 `Avalonia.Svg.Skia`），必要时预转 PDF/PNG |
| `README.md`、`THIRD-PARTY-NOTICES.md`、`NOTICE` | 增加 macOS 构建/安装/公证说明，保留 GPL-3.0 与上游署名 |
| `update.json`、`scripts/`、`changelog/` | 增加 macOS 产物条目；更新检查沿用现有 GitHub Release 机制 |

### 明确不建

- 不新建 Swift / Objective-C 独立工程：macOS 专属代码只以 C# + 少量 AppKit 胶水形式存在于 `Services/MacOS/`。
- 不新建 macOS 版业务逻辑副本：云端 API 协议、RC4 加密、扫码登录、场景/分区模型与 Windows 版共用同一份 C# 代码。

## Source coverage

覆盖边界：整个上游仓库 https://github.com/Feiyudevs/MiHomeHub（用户要求「一模一样」，未限定章节，故整仓库为边界）。下表按模块登记；每条待实现条目对应完整目标 Spec 位置与验收 ID（ID 以 Runtime 分配的 A1..An 为准，下表编号与之对齐）。

| 来源条目与位置 | 读取状态 | 需要保留的内容 | Spec 位置 | 验收 ID | 覆盖状态 | 理由或替代关系 |
| --- | --- | --- | --- | --- | --- | --- |
| S1：`MiHomeHub.csproj`、`global.json`、`Program.cs`、`App.axaml(.cs)` | complete | 依赖集合、启动流程、字体回退、平台初始化差异 | specs/macos-port/spec.md「工程与启动」 | A1 | covered | 迁移基线 |
| S2：`Services/`（云端客户端、`MijiaCrypto.cs` RC4、扫码登录、JSON 存储、更新检查） | complete | 与云端协议一致：RC4+SHA1/SHA256+gzip、api.mijia.tech miot 网关、扫码登录与 Cookie 生命周期 | specs/macos-port/spec.md「云端与登录」 | A2 A3 | covered | 设备控制核心 |
| S3：`ViewModels/`（设备、场景、分组、桌面分区、设置、登录） | complete | 同样的 MVVM 行为与状态流转，含桌面分区三类 VM | specs/macos-port/spec.md「功能行为对齐」 | A3 A6 | covered | 功能面 |
| S4：`Views/`（主窗口、设备卡片、弹窗、托盘菜单、13 个 `Desktop*.axaml`） | complete | 同样的界面结构与交互路径 | specs/macos-port/spec.md「界面与桌面组件」 | A1 A4 A6 | covered | 界面面 |
| S5：`Controls/`（`TrendChart.cs`、`CircularProgress.cs`、`VoiceBars.cs`、`FanSpeedGauge`） | complete | 自绘控件在 macOS 渲染一致 | specs/macos-port/spec.md「渲染与控件」 | A8 | covered | 自绘控件易受后端差异影响 |
| S6：`Models/`、`Converters/` | complete | 数据模型与转换规则不变 | specs/macos-port/spec.md「功能行为对齐」 | A3 | covered | 随主体迁移 |
| S7：`Themes/`（Fluent 主题、样式、字体） | complete | 主题外观接近 Windows 版，不出现缺字方块 | specs/macos-port/spec.md「渲染与控件」 | A9 | covered | 字体后端差异点 |
| S8：桌面组件总控 `Services/DesktopHost.cs` + `Services/DesktopEmbed.cs` + `DesktopDoubleClickHook.cs` | complete | 分区卡片贴壁纸、位置持久化、多屏落位、圆角/毛玻璃、双击临时隐藏 | specs/macos-port/spec.md「桌面组件」 | A6 A7 | covered | Windows 版最大差异点 |
| S9：Win32 平台层 12 个文件（`DesktopNative.cs`、`GlobalHotkeyService.cs`、`TrayIconHost.cs`、`MemoryTrimmer.cs`、`StartupRegistration.cs`、`DpapiStore.cs`、`TelemetryService.cs`、`Setup/SetupEntry.cs`、`Setup/SetupRegistry.cs`、`MainViewModel.Auth.cs`、`TrayMenuWindow.axaml.cs`、`installer/.../ShellNative.cs`，约 3,227 行） | complete | 逐个给出 macOS 等价实现或明确不做 | specs/macos-port/spec.md「平台能力映射」 | A2 A4 A5 A10 | covered | 平台移植主体 |
| S10：`installer/`、`build.cmd`、`scripts/`、`update.json`、`changelog/` | complete | Windows 侧继续可用；新增 macOS 打包/公证与产物清单 | specs/macos-port/spec.md「打包与分发」 | A11 A12 | covered | 分发面 |
| S11：`Assets/`（`device-icons.json.gz` 小米 CDN 图标映射、`Assets/Nav` 23 个 SVG、`logo.ico`） | complete | 图标来源与加载路径一致，macOS 可渲染 | specs/macos-port/spec.md「渲染与控件」 | A8 | covered | 资源面 |
| S12：`LICENSE`（GPL-3.0-only）、`NOTICE`、`THIRD-PARTY-NOTICES.md`、README | complete | 派生作品同样以 GPL-3.0 开源，公开仓库提供完整对应源码，保留上游署名 | specs/macos-port/spec.md「许可与交付」 | A13 | covered | 上游许可为硬约束 |

# 关键决定

- 路线：保留 C#/XAML，跨平台编译（Avalonia 11.3.9 macOS 后端 `Avalonia.Native`），不写 Swift 重写版。
- 桌面组件：保留 `Desktop*.axaml` 原样，靠一层 AppKit shim 把窗口钉到 macOS 桌面层。
- macOS 原生能力缺口全部用小胶水补：层级/置底/圆角/毛玻璃/鼠标穿透 → NSWindow；凭据 → Keychain；开机自启 → LaunchAgent；托盘图标 → Avalonia `TrayIcon`（macOS 上 `TrayIcon.Clicked` 不触发，交互走原生菜单）；全局热键 → Avalonia 11.3.9 没有 `GlobalHotKey` 类型，设备级快捷键与桌面组件显隐都用 Carbon `RegisterEventHotKey`（免辅助功能权限、可同时注册多条）。
- 桌面组件显隐（Q1 已在实现阶段按用户确认改定）：macOS 放弃桌面双击识别，改为**菜单栏开关 + Carbon `RegisterEventHotKey` 全局快捷键**（默认 `Alt+Cmd+D`，设置页可换），零权限、开机即用、不受自签重编译导致授权失效的影响。Windows 版仍沿用 `DoubleClickDesktopToggles` 与原有热键。
- 交付形态：同一份代码同时产出 Windows 与 macOS 包，Windows 侧行为不回退。
- 许可：GPL-3.0-only 继承，macOS 版与公开仓库保持开源。
- 签名与分发（Q2 已定）：本机无付费 Apple Developer ID，macOS 包用现有自签身份做 Hardened Runtime 签名（含 `com.apple.security.cs.allow-jit`），**不做 notarization**；README 写明首次打开需「右键 → 打开」或 `xattr -dr com.apple.quarantine`。打包脚本预留 `--notarize` 与 keychain profile 参数，拿到 Developer ID 后可直接开启公证。
- 支持范围（Q3 已定）：最低 macOS 14（Sonoma），同时产出 arm64（Apple Silicon）与 x64（Intel）两个包；`LSMinimumSystemVersion=14.0`，CI 分别构建两个 RID 的 `.app`/`.dmg`。
- 环境前置：仓库 `global.json` 锁定 .NET SDK **10.0.301**，本机当前只有 9.0.312 → Build 第一步安装 .NET 10 SDK（`dotnet-install.sh`），否则 `net10.0` 无法编译。

# 非目标

- 不做 iOS / Android 移植。
- 不改云端 API 协议、加密算法与登录流程的实现方式（只搬不改）。
- 不重新设计 UI：沿用现有 XAML 与视觉规格，不引入新设计语言。
- 不做 macOS App Store 上架（GPL-3.0 与 App Store 分发条款存在冲突；如需上架需先解决许可问题）。
- 不移植 Windows 安装器（Inno Setup）与注册表逻辑；macOS 用 `.app` / `.dmg`。
- 不在 macOS 上启用遥测与内存裁剪（Windows 行为不变）。
- 不把 macOS 专属逻辑写成第二套业务代码副本。

# 验收条目（草案，ID 由 Runtime 分配后回填）

- A1 在 macOS 上可安装并启动 `.app`，主窗口正常显示、设备列表可从云端加载；Windows 版 `dotnet build -r win-x64` 仍成功。
- A2 米家扫码登录可用，敏感凭据存于 macOS Keychain，不再落本地明文 JSON。
- A3 设备控制（开关、调节、场景/分组触发、状态刷新）与 Windows 版行为一致。
- A4 托盘图标与托盘菜单（显示/隐藏主窗口、桌面组件入口、设置、退出）可用。
- A5 全局快捷键可注册并触发对应功能（含桌面组件显示/隐藏）。
- A6 桌面组件按分区显示为桌面层卡片：位于壁纸之上、其它应用窗口之下，可拖动/贴边，多显示器与位置记忆（`desktop.json`）保持。
- A7 「收起/呼出桌面组件」在 macOS 上通过菜单栏开关与全局快捷键生效（Carbon `RegisterEventHotKey`，免辅助功能权限；桌面双击在 macOS 按用户确认取消）；Windows 版仍可用双击桌面空白处触发，且点到桌面图标或本应用卡片时不触发。
- A8 设备图标（小米 CDN PNG）与导航图标（SVG）在 macOS 正常渲染，无缺图/缺字。
- A9 主题、字体、圆角与阴影观感接近 Windows 版，自绘控件（趋势图、进度环、语音条）渲染正常。
- A10 可设置开机自启（LaunchAgent / SMAppService），卸载时能清理。
- A11 更新检查沿用现有 GitHub Release 机制，macOS 产物出现在 Release 清单中。
- A12 `.app`/`.dmg` 打包完成：Hardened Runtime 自签（含 `com.apple.security.cs.allow-jit`），未公证；`LSMinimumSystemVersion=14.0`；arm64 与 x64 两个产物；README 写明安装方式与 Gatekeeper 绕过步骤；打包脚本预留公证开关。
- A13 许可证与署名合规：仓库保持公开、完整对应源码可取、保留上游 GPL-3.0 与版权声明。

# Open questions

当前无未决项。已确认：Q1 桌面组件显隐（macOS 改为菜单栏 + 免权限 Carbon 全局快捷键，桌面双击取消）、Q2 签名（自签、未公证）、Q3 支持范围（macOS 14+ / arm64 + x64）。

验收文案对齐（2026-11-28，独立验收 r20 提出）：A7 在 Runtime 里仍是旧文案（「用户授予辅助功能权限后额外支持双击桌面空白处触发」），与 Q1 已确认的口径冲突；A11 场景仍写「按既有 `update.json` 机制」，而 macOS 客户端实际读的是按架构分开的 `update-macos-<rid>.json`（根 `update.json` 只服务 Windows 客户端）。本次 Shape 只把这两处描述同步到已确认的事实，**验收范围与实现均不变**：A7 仍是「菜单栏开关 + Carbon 全局快捷键」生效，A11 仍是「沿用 GitHub Release 更新机制、macOS 产物出现在 Release 清单」。
