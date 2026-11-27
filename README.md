<div align="center">

# MiHomeHub

**把米家设备管得又好看、又好用的 Windows 桌面控制中心**

深色玻璃拟态 · 深浅双主题 · 全屋设备与场景尽在掌握 · 可视化自动化编辑 · 轻量常驻，后台仅几兆

[![License](https://img.shields.io/badge/license-GPL--3.0--only-blue.svg)](LICENSE)
[![Release](https://img.shields.io/github/v/release/Feiyudevs/MiHomeHub?color=27ae60&label=release)](https://github.com/Feiyudevs/MiHomeHub/releases/latest)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4.svg)](https://dotnet.microsoft.com)
[![Avalonia](https://img.shields.io/badge/Avalonia-11.3-8B44D0.svg)](https://avaloniaui.net)
[![Platform](https://img.shields.io/badge/platform-Windows%20x64-0078D4.svg)](#快速开始)
[![Build](https://github.com/Feiyudevs/MiHomeHub/actions/workflows/build.yml/badge.svg)](https://github.com/Feiyudevs/MiHomeHub/actions/workflows/build.yml)

基于 **Avalonia 11 + .NET 10** 原生构建，不是套壳、不是 Web 页面包装——代码一套到底，架构跨平台，当前发布 Windows x64。
扫码登录即可接管你的全部米家设备——灯、空调、窗帘、开关、传感器、音箱、场景与自动化。

</div>

<p align="center">
  <img src="docs/screenshots/home-dark.png" alt="MiHomeHub 深色主题首页" width="880">
  <br>
  <sub>深色主题 · 首页总览：房间导航、环境读数、设备概览与场景快捷入口</sub>
</p>

## 为什么是 MiHomeHub

市面上不缺米家第三方客户端，缺的是**既好看又能真的把设备管全**的那一个。
MiHomeHub 的取舍很明确：视觉不将就，控制不打折。

### 界面是设计出来的，不是拼出来的

- **深色 / 浅色双主题共享同一套玻璃拟态语言**——半透明卡片、分层圆角、克制的光影，不是简单地反色，而是两套各自成体系的配色。
- **无边框窗口 + 自定义标题栏**，标题栏与内容区无缝衔接，没有系统灰边和丑陋的原生控件。
- **每台设备自动拉取真机产品图**，矢量图标兜底：灯带、筒灯、磁吸格栅灯、网关、电视，一眼可辨，而不是清一色的通用图标。
- **统一的动效与状态反馈**：场景卡悬停浮起、设备卡电源键由灰转紫、抽屉从右侧滑入，点哪里都有回应。
- 场景卡按语义着色——电竞是紫、温馨是红、清洁是青，一眼扫过去就知道该点哪个。

### 流畅靠架构，不靠祈祷

- **滚动时不重建**：整屏设备卡滑动是复用而不是反复创建，五十多台设备的房间照样跟手。
- **首屏不等网络**：启动先用上次的设备快照把界面铺满，再在后台悄悄刷新——不用对着转圈等。
- **重活都在后台**：真机产品图、设备能力都在后台加载好再上屏，鼠标和动画不受牵连。
- **一个 exe 就够**：单文件自包含，不用装 .NET 运行时，双击即用。
- **轻量常驻**：主窗口收进托盘时，整个界面是被**卸下**而不是藏起来，桌面只留卡片，内存回落到几兆 —— 详见[资源占用](#资源占用)。

### 控制齐全，不挑型号

- **常用品类做深**：灯的亮度 / 色温 / 模式，空调的模式 / 温度 / 风速 / 摆风，窗帘的开合 / 暂停 / 百分比，**风扇的挡位 / 无级调速 / 摆风 / 模式**，开关插座、传感器、环境读数、耗材寿命。
- **摄像头**：设备本身照常控制（开关、侦测、耗材读数全走云端属性）；**实时画面**由本地 [go2rtc](https://github.com/AlexxIT/go2rtc) 桥接后在浏览器打开——米家云端接口不含视频流，画面必须走局域网 P2P，配置步骤见 `docs/摄像头与风扇兼容.md`。
- **冷门型号也能控**：面板按设备自己的能力自动生成——该出现滑杆就滑杆，该出现下拉就下拉，新买的设备不用等适配，**不为单个型号写死**。
- **设备组与组内成员**（灯组、开关组）一起开关，组里任何一台状态变了都会同步；单盏灯也能查出它所在灯组的场景和自动化。
- **小爱音箱**：语音指令下发、音量与播放控制。

### 功能强大，一直做到自动化编辑

- **场景 / 自动化可视化编辑**：改名、启停、**拖拽调整执行顺序**、增删动作，改完直接写回米家云端，手机 App 同步生效——不是在本地做假动作。
- **设备详情抽屉**：控制项与关联的智能场景、自动化清单同屏呈现，并标注「场景 / 控制 / 仅本机」来源，不用再回手机翻。
- **全局搜索、房间分组、多家庭切换**，设备再多也能三步之内找到。
- **桌面分区卡片**：把常用设备与场景贴到桌面，可以跨房间混着摆，多块屏幕都能放——不打开主界面也能控制，详见[桌面组件](#桌面组件)。
- **托盘常驻 + 快捷菜单 + 开机自启**，深浅主题与外观细节可调。

## 界面

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshots/home-light.png" alt="浅色主题首页"><br>
      <sub><b>浅色主题</b> · 同一套布局，完全不同的呼吸感</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshots/device-drawer.png" alt="设备控制抽屉"><br>
      <sub><b>设备抽屉</b> · 亮度色温滑杆 + 关联场景清单</sub>
    </td>
  </tr>
</table>

<p align="center">
  <img src="docs/screenshots/scene-editor.png" alt="场景编辑" width="880">
  <br>
  <sub><b>场景编辑</b> · 执行顺序可拖拽，逐条动作带设备图标，改完直写云端</sub>
</p>

## 桌面组件

主界面之外还有一层：把常用的设备、场景和音箱**钉到桌面本身**，不打开窗口也能随手控制。
卡片是半透明的，壁纸的颜色会从底下透上来——和系统长在一起，而不是桌面上多了一块板子。

<p align="center">
  <img src="docs/screenshots/desktop-widgets.jpg" alt="桌面分区卡片：设备分区卡与音箱播放卡" width="880">
  <br>
  <sub><b>桌面组件</b> · 设备分区卡 + 音箱播放卡，随壁纸透光的玻璃拟态</sub>
</p>

- **一张卡就是一处置物架**：放什么自己挑，客厅的灯可以和书房的空调摆进同一张卡，不必按房间分组。
- **开着几个，一眼看到**：标题栏的 `6/8` 是「当前开着 6 个 / 共 8 个」——扫一眼就知道有没有忘了关的灯。
  传感器的温度湿度直接印在设备行上，掉线的设备灰下去并标「离线」，不用点进去猜。
- **标题栏就几个按钮**：置顶、折叠 / 展开、添加设备或场景、分区菜单；点标题还能直接改名。
- **开关就在格子上**：灯、插座、窗帘、空调直接点，不用先进详情页。
- **音箱单独一张卡**：换哪台音箱、播放与暂停、上一首 / 下一首、音量，都在手边。
- **贴着桌面，不挡路**：默认嵌在壁纸层，开别的窗口不会被它挡着；需要时点图钉浮到最前，再点一次放回桌面。
- **多屏也能摆**：分区记住自己在哪块屏、摆在什么位置，重开还原。

## 资源占用

界面做得厚，不代表要吃得重。

- **前台也不重**：上百台设备、几十张卡片的房间照样轻快，不靠堆控件堆出来的华丽。
- **后台只留几兆**：收进托盘时主界面整个被卸下，桌面上只剩卡片那一小份 UI，挂着不心疼。
- **空闲会自己瘦下来**：滚动停下、切页之后、闲置一阵，都会把已经释放的东西还回去，高峰过后自动回落。
- **不拿流畅度换内存**：拖滚动条、切页动画期间一律不整理内存，宁可晚一点回收。

## 功能一览

| 分类 | 能力 |
| --- | --- |
| 账号 | 扫码登录、免扫码一键登录（沿用本机已保存的登录状态）、退出登录、多家庭切换 |
| 设备 | 房间分组、全局搜索、设备详情抽屉、状态轮询、离线标记、耗材与环境读数 |
| 控制 | 灯 / 空调 / 窗帘 / 风扇 / 摄像头属性 / 开关插座面板，没适配过的型号也能自动生成控制项，设备组统一开关 |
| 场景 | 手动执行、可视化编辑（启停 / 排序 / 增删动作）、与米家云端双向同步 |
| 语音 | 小爱音箱语音指令、音量与播放控制 |
| 桌面 | 多显示器分区卡片、拖拽排序、托盘快捷菜单、开机自启 |
| 外观 | 深浅双主题、侧栏图标风格等外观选项，设置会记住 |

## 技术栈

| 项目 | 内容 |
| --- | --- |
| UI | Avalonia 11.3.9（Themes.Fluent、Svg.Skia） |
| 运行时 | .NET 10，`win-x64` 自包含单文件发布 |
| MVVM | CommunityToolkit.Mvvm 8.4.0 |
| 二维码 | QRCoder 1.6.0 |
| 构建 / 打包 | `build.cmd`、`package.cmd`、Inno Setup 6 |

性能相关的几处关键设计：

- 编译绑定 + 虚拟化网格（`VirtualizingAdaptiveGridPanel` / `RecyclingItemsControl`），复用卡片而非每次重建
- 缓存优先渲染，网络请求异步补齐
- 设备图标与 MIoT 规格分离加载，失败自动降级到矢量图标
- 后台驻留时卸载界面树并归还内存（`MemoryTrimmer`），空闲与滚停自动整理，避让滚动和动画
- 发布不做裁剪：界面绑定与数据序列化依赖运行时反射，裁掉会让界面变空壳（因此以体积换稳定）

## 目录

```
MiHomeHub/
├── MiHomeHub.csproj / Program.cs / App.axaml(.cs)
├── Assets/          # 矢量图标与程序图标
├── Controls/        # 自定义控件（虚拟化网格、拖拽排序、浮层等）
├── Converters/      # XAML 值转换器
├── Themes/          # 画笔、模板与样式
├── Models/          # 设备、场景、规格、设置等模型
├── Services/        # 登录与加解密、云端 API、规格/图标、缓存、托盘与桌面钩子
├── ViewModels/      # MVVM 视图模型（按功能拆分 partial）
├── Views/           # AXAML 视图与 code-behind
├── docs/            # 构建与技术文档、界面截图
├── installer/       # Inno Setup 脚本
├── scripts/         # 编译、发布、打包与 GitHub Release 脚本
└── .github/         # CI 与 issue 模板
```

## 快速开始

不愿编译的话，直接下载现成的：**[最新版安装包](https://github.com/Feiyudevs/MiHomeHub/releases/latest)**
（约 52 MB，双击安装，免管理员、装到当前用户目录；装好就是自包含单文件，不需要 .NET 运行时）。下载后可对照 Release 说明核对 SHA256。

想自己编译：Windows x64、.NET 10 SDK（版本由 `global.json` 固定为 `10.0.301`，允许 `latestPatch`）。
仅生成安装包时需要 Inno Setup 6。

```bat
build.cmd                  :: 编译 + 单文件发布 + 启动
build.cmd -NoRun           :: 只编译
package.cmd                :: 按当前版本打包（exe + 安装包 + SHA256）
package.cmd -Bump patch    :: 升版本后打包
package.cmd -SkipInstaller :: 只出单文件 exe
```

产物：`publish\sc-win-x64\MiHomeHub.exe`（启动与回归的固定路径）、
`publish\release\<版本>\`（发版目录）。完整流程见 [docs/一键编译与打包.md](docs/一键编译与打包.md)。

> 只运行 publish 产物，不要运行 `bin\Release` 下的中间产物（裁剪与自包含行为不一致）。
> 应用为托盘常驻，关闭窗口只收进托盘；发布脚本会精确结束占用发布 exe 的旧实例。

等价的 PowerShell 入口：`.\scripts\build.ps1 [-NoRun]`、`.\scripts\release.ps1 [-Bump patch] [-SkipInstaller]`。

## 使用

1. 运行 `publish\sc-win-x64\MiHomeHub.exe`。
2. 首次在设置 → 账号中点「获取二维码」，用米家 App 扫码登录。
3. 登录后自动同步家庭、房间、设备与场景；后续启动可一键登录。

登录凭证保存在 `%APPDATA%\Feiyu\MiHomeHub\auth.json`，以 Windows DPAPI 加密（仅当前用户可解密），
**不要提交或分享**，详见 [SECURITY.md](SECURITY.md)。

### 匿名使用统计（默认关闭）

「设置 → 关于 → 隐私」里的匿名使用统计需要手动打开才会工作，关掉时不会产生任何上报请求。开启后只上报以下事件，用于判断版本分布、控制可靠性与更新链路健康度：

- `app_launch`：启动（附版本、平台、是否静默启动）
- `mijia_login`：登录方式（auto / quick / qr）与结果
- `devices_loaded`：设备数量区间（0 / 1-5 / 6-20 / 20+）与加载耗时
- `device_control`：控制设备类别（light / air-conditioner / curtain …）与成败、耗时；成功的那几次按会话合批上报（一条事件里的 `_merge_n` 就是实际操作次数），失败逐条上报
- `scene_run`：执行场景的成败与耗时
- `update_check` / `update_download` / `update_install`：更新通道、结果

**不会上报**：账号、昵称、家庭与设备名称、设备 did、令牌、米家服务器地址、IP 之外的地理位置。
设备标识是本机随机 UUID（`telemetry.json` 里的 `deviceId`），与硬件无关，删掉该文件即重置。

## 文档

- [构建与打包](docs/一键编译与打包.md)
- [贡献指南](CONTRIBUTING.md)
- [贡献者行为准则](CODE_OF_CONDUCT.md)
- [安全说明](SECURITY.md)

## 致谢

感谢以下开源项目：

- **[Do1e/mijia-api](https://github.com/Do1e/mijia-api)** —— 米家云端 API 的 Python 实现，本项目的登录、签名与加解密流程移植自该项目。

上游以 GNU GPL v3 发布，移植部分同样依 GPL-3.0 提供，版权归原作者所有。完整版权声明见 [NOTICE](NOTICE)。

## 许可证

GNU General Public License v3（`GPL-3.0-only`）。许可证全文见 [LICENSE](LICENSE)，
移植代码来源与版权声明见 [NOTICE](NOTICE)。

依据 GPL-3.0 第 6 节：分发本项目的可执行文件（单文件 exe、安装包）时，
对应版本的完整源代码可通过仓库 https://github.com/Feiyudevs/MiHomeHub 获取，
每个发布版本均以 Git 标签（如 `v1.0.0`）固定，标签上的源码即对应二进制的构建来源，
标签与源码将长期保留。本项目不附加任何超出 GPL-3.0 的限制条款。

---

<div align="center">
<sub>本项目与小米科技无隶属关系，米家、小米为小米科技有限责任公司商标。</sub>
</div>

---

## macOS 版本

macOS 版与 Windows 版**同一套代码**（Avalonia 11.3.9 + .NET 10），不是另写的一套界面。

| 项目 | macOS |
| --- | --- |
| 最低系统 | macOS 14.0 |
| 架构 | Apple Silicon（arm64）、Intel（x64）各一份 |
| 运行时 | .NET 10 自包含，不需要另装运行时 |
| 分发形式 | `.dmg` 磁盘映像（对应 Windows 的安装包） |
| 签名 | 默认 ad-hoc 临时签名；**未公证**（没有付费 Apple Developer ID） |

### 安装

1. 到 [Releases](https://github.com/woaiCarlos/MiHomeHub/releases/latest) 下载对应架构的包（macOS 版发布在
   本仓库的 fork，上游仓库还没有 macOS 流水线）：
   - Apple Silicon：`MiHomeHub-Setup-<版本>-osx-arm64.dmg`
   - Intel：`MiHomeHub-Setup-<版本>-osx-x64.dmg`
   - 不确定架构：左上角 → 关于本机 → 「芯片」写的是 Apple M 系列还是 Intel。
2. 双击 `.dmg`，把 `MiHomeHub.app` 拖进「应用程序」。
3. 首次启动会被拦一下（没有公证）：右键点 `MiHomeHub.app` → **打开** → 再点「打开」；或在终端执行：

```bash
xattr -dr com.apple.quarantine /Applications/MiHomeHub.app
```

### 从源码构建

需要 macOS 14 或更高，外加 .NET 10 SDK（版本由 `global.json` 固定为 `10.0.301`）。

```bash
git clone https://github.com/woaiCarlos/MiHomeHub.git
cd MiHomeHub
git checkout comet/macos-avalonia-port   # macOS 移植分支
git commit -am "你的改动"                  # 先提交：包内版本戳要等于这一次提交
bash build/macos/publish-test-build.sh     # 唯一入口：两个架构都打
```

`build/macos/publish-test-build.sh` 是**唯一入口**：它负责打包 → 校验包内版本戳 → 把 `.app` 覆盖到固定测试目录
`output/macos-build-next/<rid>/` → 同步 dmg / 清单 / 校验和。它会在包内版本戳（`<版本>+<提交 SHA>`）
与当前 `HEAD` 不一致时直接失败——上一版 1.0.12 就是「先打包、后提交」，溯源戳停在父提交上，验收被判失败。
只打单个架构用 `--rid osx-arm64`（或 `osx-x64`）。

产物在 `publish/release/<版本>/`：`osx-arm64/MiHomeHub.app` 与 `osx-x64/MiHomeHub.app`（按架构分目录，避免互相覆盖）、`MiHomeHub-Setup-<版本>-<rid>.dmg`、
`update-macos-<rid>.json`（更新清单）、`SHA256SUMS-macos-<rid>.txt`（校验和）。
脚本说明见 [build/macos/README.md](build/macos/README.md)。

有付费 Apple Developer ID 时可以签名并公证（这一步用底层脚本 `package-macos.sh`，入口脚本不转发签名参数）：

```bash
xcrun notarytool store-credentials mihomehub-notary     # 存一次钥匙串配置
bash build/macos/package-macos.sh \
  --rid osx-arm64 \
  --sign-identity "Developer ID Application: 你的名字 (TEAMID)" \
  --notarize --notary-profile mihomehub-notary
```

公证默认关闭：没有开发者账号时用不着，也省掉 Apple 上传与审核的等待。

> **两个更新渠道各管各的**：仓库根的 `update.json` 是 **Windows 客户端**用的清单（它校验 `.exe` 文件名，
> 客户端实际读的是**上游仓库** `Feiyudevs/MiHomeHub` 的 Release）；macOS 客户端读的是 fork 上的
> `update-macos-<rid>.json`（按架构分开）。两条渠道互不影响。

### 设置与登录凭证在哪

| 内容 | 位置 |
| --- | --- |
| 后台地址 / app_id | `MiHomeHub.app/Contents/Resources/MiHomeHub.settings.json`（真实文件；`Contents/MacOS/` 里是同名软链接，应用启动时读到的就是它）；本机私有覆盖写同目录的 `MiHomeHub.settings.local.json` |
| 临时覆盖（推荐） | 环境变量 `MIHOMEHUB_API_BASE` / `MIHOMEHUB_APP_ID`，不动包内文件 |
| 登录凭证、设备缓存、偏好 | `~/Library/Application Support/Feiyu/MiHomeHub/`（`auth.json`、`devices.json` 等） |

两个坑：

- **改包内的文件会破坏签名**（`codesign` 校验不过）。要换后台地址优先用环境变量；真要改文件，改完必须重新签名。
- **`auth.json` 在 macOS 上默认走钥匙串**（`Services/MacOS/MacOsKeychain.cs`，服务名 `com.mihomehub.app`）。
  Windows 版用 DPAPI 加密，macOS 用 Keychain 加密，行为一致。**例外**：钥匙串写入失败
  （用户拒绝授权、没有登录钥匙串）时会回退成明文 `auth.json`，此时别把
  `~/Library/Application Support/Feiyu/MiHomeHub/` 分享给别人。

### 与 Windows 版的差异

- **安装方式**：Windows 用 Inno Setup 安装包，macOS 用 `.dmg` 拖进「应用程序」。
- **开机自启**：Windows 版写注册表 Run 键，macOS 版写 `~/Library/LaunchAgents/com.mihomehub.app.plist`
  （`Services/MacOS/MacOsLaunchAgent.cs`），在「系统设置 → 通用 → 登录项」里能看到。
- **标题栏按钮**：Windows 版右上角是方块「最小化 / 最大化 / 关闭」；macOS 版按原生习惯换成左上角
  红黄绿三个圆点（红＝**隐藏这一扇主窗口**、应用继续驻留菜单栏，黄＝最小化到 Dock，
  绿＝铺满工作区）。**macOS 上没有真全屏**：Avalonia 的 macOS 后端在 `WindowState.FullScreen`
  下只改状态位、不改窗口尺寸，原生 `toggleFullScreen:` 对自绘无边框窗口也不生效，
  所以绿键做的是「铺满工作区」而不是系统全屏。
  红点只隐藏窗口、不退出程序（与「关闭时收进托盘」的设置无关），要在 macOS 上真正退出
  用菜单栏图标里的「退出」或 ⌘Q。
- **点 Dock 图标唤回窗口**：macOS 没有「点任务栏还原」这套机制。Avalonia 把系统的 reopen 事件
  转成 lifetime 的 `Activated(ActivationKind.Reopen)`，应用接住这个事件后调原生
  `deminiaturize:` 再显示并激活（`App.axaml.cs` 的 `RestoreMainWindow` +
  `Services/MacOS/MacOsWindowInterop.cs`）。少了这一步，最小化后的窗口点 Dock 图标会没反应
  （窗口最小化时 `IsVisible` 仍是 true，靠「前台上升沿」那条看门狗是看不见它的）。
- **窗口边缘缩放**：Windows 用 `WM_NCHITTEST` 让系统做边缘命中；macOS 没有这套消息，
  改由 `Controls/CustomWindow.cs` 自己按指针事件判定卡片边缘（阴影留白 34 DIP 内的 8 DIP 带宽）
  并计算新尺寸与位置。最小化时 macOS 侧保留主界面树（Windows 侧会卸下内容省内存），
  避免从 Dock 还原后主界面空白。
  顶边那条缩放带压在自绘标题栏上，所以 macOS 的边缘命中走**隧道阶段**（`RoutingStrategies.Tunnel`）：
  缩放先于标题栏拿到按下事件并标记 `Handled`，否则标题栏的原生拖窗会和缩放同时进行，
  窗口在两个位置之间狂跳（左/右/下边没有标题栏，所以不受影响）。
- **桌面分区卡片**：Windows 靠 `SetWindowLongPtr(GWL_HWNDPARENT)` 把窗口挂到桌面层（Progman），
  macOS 没有这层机制，改用 AppKit 把窗口的 `level` 设为 `kCGDesktopIconWindowLevel`
  并设 `NSWindowCollectionBehaviorStationary | CanJoinAllSpaces | IgnoresCycle`
  （`Services/MacOS/MacOsWindowInterop.cs`），效果一致：卡片贴在桌面图标层、不参与窗口切换。
  之所以不用更低的壁纸层（`kCGDesktopWindowLevel`）：访达的桌面窗口就在壁纸层之上、还铺满整块
  屏幕，卡片停在壁纸层会被它整个盖住 → 点不动、拖不动；抬到同一个图标层后卡片在访达之前，
  才能正常接收鼠标。
  代价是需要自己维护层级——Avalonia 在 macOS 后端没有公开的置顶 API，切换「置顶/贴底」时
  直接改 `NSWindow.level`（不设 Avalonia 的 `Topmost`，否则会被 Avalonia 覆盖回去）。
  卡片圆角靠 Avalonia 自己裁剪，原生窗口背景同时设成 clear + 非不透明（`MakeTransparent`），
  否则窗口矩形会露出一圈黑边。
  「置顶」与「贴回桌面」在 macOS 上只差一个 `NSWindow.level`（浮层 3 ↔ 桌面卡片层），
  屏幕上没别的窗口叠着时肉眼看不出差别，所以置顶时额外挂一个「置顶」标记在卡片标题栏上，
  点击后立刻能看到状态。
- **桌面卡片怎么拖**：macOS 上贴桌面的窗口不激活，指针事件还会时有时无，
  自己按指针位移改窗口位置经常「推不动」。所以 macOS 侧改成交给 AppKit 原生拖窗
  （`performDragWithEvent:`，`Views/DesktopGroupWindow.axaml.cs` 的 `BeginNativeDrag`），
  跟的是系统光标，一定跟手；拖完再把新位置写回模型落盘。
- **桌面卡片默认落在哪**：默认落位取**主屏**工作区的右上角（`Services/DesktopHost.cs`
  的 `PrimaryTopRightSpot`）。早先取的是「所有屏幕拼起来的虚拟桌面」的右上角——
  多屏时那就是第二屏的边角，卡片还会有一半露在屏幕外（用户反馈：分区跑到第二屏、
  贴边还超出屏幕）。老配置里的落位会一次性搬回主屏
  （`Services/DesktopGroupStore.cs` 的 `MigratePlacement`，靠 `PlacementVersion` 保证只搬一次）。
- **卡片配色与毛玻璃**：Windows 用 DWM 的窗口级亚克力 + DWM 圆角；macOS 的 `AcrylicBlur`
  在 Avalonia 11.3.9 里**其实是没启用的**（它建出来的 `NSVisualEffectView` 一直是隐藏的），
  所以这里**自建一个效果层**：在窗口的 `contentView` 里插一个 `NSVisualEffectView`
  （BehindWindow 混合 + HUDWindow 材质 + Active 状态），再用 `contentView.layer` 的
  `cornerRadius=8` + `masksToBounds` 把它和卡片一起裁成圆角
  （`Services/MacOS/MacOsWindowInterop.cs` 的 `SetDesktopBlur` / `RoundContentCorners`）。
  卡片底色的浓度滑杆也恢复成和 Windows 同一套半透区间（`Services/DesktopPalette.cs`）。
- **桌面卡片能拖**：macOS 以前用 AppKit 原生拖窗，但贴桌面的窗不是前台 App 的 key window，
  原生拖窗对非激活窗口不生效 → 卡片拖不动。现在两端**同一套逻辑**：按下记起点、
  过了 4 像素阈值才算拖动，之后按屏幕光标位移推窗口（`Views/DesktopGroupView.axaml.cs`），
  macOS 上光标、窗口坐标都是「点」，单位天然一致，不用换算。
- **点桌面卡片不抢焦点**：Windows 靠 `WS_EX_NOACTIVATE`；macOS 没有直接对应的窗口样式位，
  这里在运行时给窗口类加一个子类，覆写 `canBecomeKeyWindow` / `canBecomeMainWindow` 返回否
  （`Services/MacOS/MacOsWindowInterop.cs` 的 `MakeNonActivating`）→ 点卡片不会把别的 App 顶到前台。
- **桌面浮层压在卡片之上**：菜单 / 外观 / 重命名 / 音量 / 音箱 / 空调这些浮层在 Windows 上是置顶窗口，
  macOS 上原来和「钉住的卡片」是同一层（浮层级），会被卡片盖住；现在浮层单独抬到
  `NSWindowLevelForKey(.statusPanel)` 一层（`Services/DesktopHost.cs` 的 `RaisePopup`）。
- **桌面分区卡片显隐**：Windows 用 `WH_MOUSE_LL` 全局钩子 + 跨进程读 Explorer 的
  `SysListView32` 判断落点是不是桌面空白，支持双击桌面空白处收起/呼出；
  macOS 上双击做不到——监听双击要用 `CGEventTap`，需要辅助功能权限，而本项目自签分发、
  每次重编译签名都变，系统会把新程序当成另一个应用 → 授权被重置。
  所以 macOS 改成**菜单栏开关 + 全局快捷键**：菜单栏图标里有「显示-隐藏桌面组件」，
  快捷键默认 `Alt+Cmd+D`（设置 → 桌面组件里可改），用 Carbon 的 `RegisterEventHotKey`
  注册（`Services/MacOS/MacOsCarbonHotkey.cs`）——系统级全局热键，**不需要任何授权**。
- **全局快捷键（设备触发）**：Windows 用 `WH_KEYBOARD_LL`；macOS 用 **Carbon 的系统全局热键**
  （`RegisterEventHotKey`，见 `Services/MacOS/MacOsCarbonHotkey.cs` 与
  `Services/MacOS/MacOsHotkeyService.cs`）——**不需要辅助功能权限**，按真实按键就能触发。
  每条绑定单独注册（`comboId` 一一对应），多条互不干扰，删掉/停用会立刻注销。
  `CGEventTap` 只留作「录制组合键」用，没有辅助功能权限时录制退成「窗口内录制」。
  组合键按 Mac 的写法显示（`Cmd` / `Option`，不是 `Win` / `Alt`）。
- **监听状态跟着实际走**：绑定保存 / 删除 / 启用停用之后，页面上的状态点会立刻按真实状态刷新
  （`PersistHotkeys` → `SyncHotkeyHookState`），不会再长期停在「未监听」。
  注册失败（组合被别的程序占用、该键没有对应键码、没带修饰键）会在界面上直接给出中文提示。
- **托盘菜单有「设置」**：macOS 菜单栏图标点开的原生菜单里补了「设置」——点一下就把主界面
  叫出来并直接打开设置页；Windows 版自绘托盘菜单同步补了同一个入口，两端一致。
- **开机自启不再拉起第二个实例**：以前每次启动都会把 LaunchAgent 重新 `bootout` + `bootstrap`
  一遍，而 plist 里 `RunAtLoad=true`，`bootstrap` 会让 launchd 立刻再拉一个进程——那个副本抢不到
  单实例锁，还会把已有实例的主窗口顶出来。现在 plist 没变化就完全不去动 launchd，路径变了才重写；
  而且被 launchd 拉起的进程不会再 `bootout` 自己正在跑的那个 job（那等于自杀），发现已有实例在跑时
  安静退出，不去顶别人的窗口。
- **匿名统计**：`Services/Telemetry/TelemetryService.cs` 在 macOS 上照常发送，只是「是否在前台」
  的判断从 Win32 前台窗口换成了 `NSWorkspace.frontmostApplication`。
- **内存整理**：Windows 收缩工作集用 `SetProcessWorkingSetSize`，macOS 换用
  `malloc_zone_pressure_relief`（`Services/MemoryTrimmer.cs`）。
- **自动更新**：macOS 侧清单是 `update-macos-<rid>.json`（`osx-arm64` / `osx-x64` 各一份），
  随 Release 一起发布；客户端从 `.app` 启动时会自动检查更新，命中后挂载 `.dmg`、
  把新版本换到当前 `.app` 位置再重新拉起（`Services/MacOS/MacOsUpdater.cs`）。
  应用装在没有写权限的位置（或者直接跑裸可执行文件）时，只打开镜像请用户手动拖拽，不硬失败。
  macOS 版的发布仓库是 <https://github.com/woaiCarlos/MiHomeHub>（上游仓库还没有 macOS 流水线），
  可用环境变量 `MIHOMEHUB_UPDATE_REPO` 指向别的仓库。
  未公证的包更新后同样要重新放行一次（Gatekeeper 每次都问）。
  当前 macOS 发布是 tag `v1.0.13-macos.1`（标签指向的提交就是这份二进制的构建来源）：
  <https://github.com/woaiCarlos/MiHomeHub/releases/tag/v1.0.13-macos.1>
  （清单地址 `releases/latest/download/update-macos-<rid>.json`）。
- **更新说明的来源**：macOS 清单里的 `notes` 取自仓库内的 `build/macos/release-notes-macos.md`
  （根目录 `update.json` 是 Windows 版的清单，不能拿来填 macOS 的说明）。
- **两个更新渠道各管各的**：Windows 客户端只认根目录的 `update.json`（它校验安装包是不是 `.exe`），
  macOS 客户端只认 `update-macos-<rid>.json`（按架构分开，指向 `.dmg`）。
  仓库里的更新日志 `changelog/released.md` 两条线都记：Windows 用 `## [1.0.x]`，
  macOS 用 `## [macOS 1.0.x]`。
- **打包顺序有硬约束**：`bash build/macos/publish-test-build.sh` 会比对包内 `MiHomeHub.dll`
  的版本戳（`<版本>+<提交 SHA>`）和当前 HEAD，对不上直接失败 —— 所以**先 commit，再打包**。
  这条断言是为了避免发出「溯源到上一次提交」的包（1.0.12 就翻过一次车）。
- **打包脚本**：同一个工作树里先跑过 `dotnet build -r <rid>` 再跑打包脚本也不会互相干扰——
  脚本把 publish 的中间目录放在 `publish/obj-macos-<rid>/`（并从 `Compile` 里排除），
  避开 MSBuild 增量缓存导致 deps.json 不再生成、publish 报 MSB3030 的坑。
- **公证**：没有付费 Apple Developer ID 时默认不公证，也不做 stapling。
- **窗口尺寸闸门与自检**：macOS 上「铺满工作区」的实现细节和系统有冲突，
  一旦窗口帧被撑得远超屏幕，位图缓冲会按 `宽 × 高 × 4 字节 × 缩放倍数` 分配、很快撑爆。
  现在任何路径把窗口撑过 6000 点都会被立刻拉回（`Services/WindowSizeLimits.cs`），
  布局文件里离谱的尺寸在启动时会被丢弃并记进 `crash.log`，
  未处理的主线程 / 后台任务 / UI 线程异常也会写进 `crash.log`（`Services/CrashLog.cs`）。
  想自己验一遍：

  ```bash
  ./MiHomeHub --self-test    # 连做三轮「铺满 → 还原」，输出 [self-test] PASS
  ```

### 辅助功能权限（录制快捷键时才需要）

macOS 上**触发**设备全局快捷键走 Carbon 的系统全局热键，**不需要任何授权**。

只有**录制组合键**这一步会用 `CGEventTap` 监听键盘，需要辅助功能权限：

1. 点「录制」时若系统弹窗询问，选「打开系统设置 → 隐私与安全性 → 辅助功能」；
2. 把 `MiHomeHub` 打开开关；
3. **完全退出应用再重新启动**（权限在进程启动时读取）。

没授权也不会拦你：录制会自动退成「窗口内录制」——在快捷键编辑窗口里直接按下组合键即可。
其余功能（托盘、设备控制、桌面卡片、开机自启、桌面卡片的显隐快捷键）照常。

### 许可证

macOS 版是同一个 GPL-3.0-only 项目的移植，**继承 GPL-3.0-only**，不附加任何额外限制：
分发 macOS 版可执行文件时，同样按 GPL-3.0 第 6 节提供对应版本的完整源代码
（仓库 <https://github.com/woaiCarlos/MiHomeHub>，macOS 移植分支 `comet/macos-avalonia-port`，
以 Git 标签固定对应版本，如 macOS 发布 `v1.0.13-macos.1`；标签上的源码即该二进制的构建来源），
并随包附带 `LICENSE`、`NOTICE`、`THIRD-PARTY-NOTICES.md`。
