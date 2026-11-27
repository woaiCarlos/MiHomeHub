MiHomeHub **macOS 版 1.0.6**（同一套 Avalonia 代码，Windows 版行为不变）

本轮修掉的问题：
- **空闲时不再常驻吃掉一个 CPU 核（之前 95%）**：设备级全局快捷键那条 CGEventTap 的 run loop 在新线程上注册 source 时，把「当前 run loop mode」当注册 mode——但新线程的 run loop 还没跑过，这个值是 NULL；CoreFoundation 拿 NULL 去 mode 集合里查会触发 CFHash 异常并自旋，整进程常驻 95% CPU。现在改成显式用默认 mode 注册，并且**没有启用中的设备级热键绑定、或没有辅助功能权限时根本不装 tap**（装上也收不到按键，白占一个核）
- **桌面组件显隐快捷键不会再被悄悄抹掉**：设置页那个下拉框在当前值不在候选里时会把选中项置空并回写，把用户保存的组合清成空串（快捷键就此失效）。现在空值一律忽略、读盘时空串回落成默认的 `Alt+Cmd+D`
- **更新检查不会被 CDN 的旧缓存骗到**：清单请求带上时间戳参数，`releases/latest` 的 302 短时缓存不再导致「明明发了新版却提示没有更新」
- **发布包和源码对得上**：这一版的 tag 指向的就是构建这份二进制的提交（上一版是提交前从工作树构建的，包里的版本串指向父提交）

沿用：标题栏红黄绿（红＝隐藏这一扇窗、黄＝最小化、绿＝铺满工作区）、拖四边跟手且边缘有可拖动光标、点 Dock 图标能唤回最小化的窗口、桌面分区卡片贴在访达桌面图标层之上（可点可拖）、桌面组件显隐走菜单栏 + 全局快捷键 `Alt+Cmd+D`（Carbon 注册，不需要辅助功能权限）、开机自启走 LaunchAgent、更新走 GitHub Release（dmg 就地替换 .app 后自动重启）、登录凭证存 macOS 钥匙串。

打包：`.app` + `.dmg`，Apple Silicon / Intel 双架构，Hardened Runtime 自签（**未公证**，首次打开请右键 → 打开，或 `xattr -dr com.apple.quarantine /Applications/MiHomeHub.app`）。
