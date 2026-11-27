MiHomeHub **macOS 版 1.0.5**（同一套 Avalonia 代码，Windows 版行为不变）

本轮修掉的问题：
- **拖边缩放不再抖动**：之前读光标位置的 P/Invoke 签名写错（`CGEventGetLocation` 是「返回结构体」而不是 out 参数），而且释放事件用了已经不存在的 `CGEventRelease` 导出 → 取光标永远失败 → 只能退回会漂移的兜底算法。现在改成 `CFRelease`，光标位置是真实值，拖四边跟手
- **拖到窗口边缘时鼠标变成可拖动光标**（左右 / 上下 / 四角各对应一种形状，之前完全没有提示）
- **点 Dock 图标能唤回最小化的窗口**：Avalonia 的 `ClassicDesktopStyleApplicationLifetime` 并不实现 `IActivatableLifetime`，原来那句 `desktop is IActivatableLifetime` 永远为 false、订阅从未发生。改成用 `Application.TryGetFeature` 拿 `MacOSActivatableLifetime`，另外每 800ms 对一次账（原生窗口已被系统还原、Avalonia 状态还停在 Minimized 时自动拉回）
- **桌面分区卡片不再「看得见但点不动」**：卡片改到比访达桌面图标层高一层的位置，主窗口最小化、系统激活访达桌面时也不会被盖住；取消「钉住」后也回这一层（原来回到壁纸层，会被访达整个盖住）
- **主窗口铺满工作区时保留圆角**（之前会变成直角）

沿用：标题栏红黄绿（红＝隐藏这一扇窗、黄＝最小化、绿＝铺满工作区）、桌面组件显隐走菜单栏 + 全局快捷键 `Alt+Cmd+D`（Carbon 注册，不需要辅助功能权限）、开机自启走 LaunchAgent、更新走 GitHub Release（dmg 就地替换 .app 后自动重启）、登录凭证存 macOS 钥匙串。

打包：`.app` + `.dmg`，Apple Silicon / Intel 双架构，Hardened Runtime 自签（**未公证**，首次打开请右键 → 打开，或 `xattr -dr com.apple.quarantine /Applications/MiHomeHub.app`）。
