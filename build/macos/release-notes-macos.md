MiHomeHub **macOS 版 1.0.12**（同一套 Avalonia 代码，Windows 版行为不变）

本轮修掉的问题（桌面分区卡片按 Windows 版行为逐项对齐）：
- **桌面卡片拖不动**：以前 macOS 用 AppKit 原生拖窗，但贴桌面的窗口不是前台 App 的 key window，原生拖窗对非激活窗口不生效。现在两端走同一套逻辑——按下记起点、过了 4 像素阈值才算拖动，之后按屏幕光标位移推窗口，松手写回位置
- **桌面卡片没有磨砂玻璃、颜色全偏**：macOS 的窗口级 `AcrylicBlur` 在 Avalonia 11.3.9 里其实没真正启用（建出来的效果视图一直是隐藏的），所以以前只能退回「透明窗口 + 不透明卡片底色」，看上去是一块实色板。现在在窗口里自建一层 `NSVisualEffectView`（BehindWindow 混合 + HUDWindow 材质），并用 `contentView.layer` 的 8 像素圆角裁掉四角的黑边；卡片底色的浓度滑杆也恢复成和 Windows 同一套半透区间
- **点桌面卡片会把别的 App 顶到前台**：Windows 靠 `WS_EX_NOACTIVATE`。macOS 没有直接对应的窗口样式位，改成在运行时给窗口类加子类、覆写 `canBecomeKeyWindow` / `canBecomeMainWindow` 返回否，点卡片不再抢焦点
- **菜单、外观、重命名这些浮层会被钉住的卡片盖住**：浮层原来和「钉住的卡片」是同一层（浮层级），靠激活顺序决定前后。现在浮层单独抬到 `NSWindowLevelForKey(.statusPanel)` 一层，稳定压在卡片之上
- **双击桌面空白处的折叠延时写死 500ms**：现在读系统设置里的双击间隔（`[NSEvent doubleClickInterval]`），和 Windows 的 `GetDoubleClickTime()` 取同一个值

沿用：标题栏红黄绿（红＝隐藏这一扇窗、黄＝最小化、绿＝铺满工作区）、拖四边跟手且边缘有可拖动光标、点 Dock 图标能唤回最小化的窗口、桌面分区卡片贴在访达桌面图标层之上（可点可拖、跨桌面空间）、桌面组件显隐走菜单栏 + 全局快捷键 `Alt+Cmd+D`（Carbon 注册，不需要辅助功能权限）、设备级全局快捷键走 Carbon `RegisterEventHotKey`（可同时注册多条、各自绑定设备、免辅助功能权限）、开机自启走 LaunchAgent、更新走 GitHub Release（dmg 就地替换 .app 后自动重启）、登录凭证存 macOS 钥匙串。

打包：`.app` + `.dmg`，Apple Silicon / Intel 双架构，Hardened Runtime 自签（**未公证**，首次打开请右键 → 打开，或 `xattr -dr com.apple.quarantine /Applications/MiHomeHub.app`）。
