MiHomeHub **macOS 版 1.0.11**（同一套 Avalonia 代码，Windows 版行为不变）

本轮修掉的问题：
- **菜单栏图标里没有「设置」**：之前 macOS 的原生菜单只有「显示主界面 / 显示-隐藏桌面组件 / 切换主题 / 重新启动 / 退出」，缺了设置入口。现在补上「设置」——点一下就把主界面叫出来并直接打开设置页；Windows 版自绘托盘菜单也同步补了同一个入口，两端一致
- **开机自启会拉起第二个实例，把主窗口顶出来**：以前每次启动都会把 LaunchAgent 重新 `bootout` + `bootstrap` 一遍，而 plist 里 `RunAtLoad=true`，`bootstrap` 会让 launchd 立刻再拉一个进程。那个副本抢不到单实例锁，还顺手把已有实例的主窗口弹了出来。现在 plist 没变化就完全不去动 launchd；路径变了才重写并重载
- **开机自启被 launchd 拉起来时应用会自己把自己杀掉**：launchd 拉起的进程再去 `bootout` 那个 job，等于把自己正在跑的那个 job 摘掉，进程当场被终止——所以「登录后自动启动」实际上一直是坏的。现在 plist 里带了一个来源标记，被 launchd 拉起的进程不会去动自己的 job；另外这种进程发现已有实例在跑时会安静退出，不会再去顶别人的主窗口

沿用：标题栏红黄绿（红＝隐藏这一扇窗、黄＝最小化、绿＝铺满工作区）、拖四边跟手且边缘有可拖动光标、点 Dock 图标能唤回最小化的窗口、桌面分区卡片贴在访达桌面图标层之上（可点可拖、跨桌面空间）、桌面组件显隐走菜单栏 + 全局快捷键 `Alt+Cmd+D`（Carbon 注册，不需要辅助功能权限）、设备级全局快捷键走 Carbon `RegisterEventHotKey`（可同时注册多条、各自绑定设备、免辅助功能权限）、开机自启走 LaunchAgent、更新走 GitHub Release（dmg 就地替换 .app 后自动重启）、登录凭证存 macOS 钥匙串。

打包：`.app` + `.dmg`，Apple Silicon / Intel 双架构，Hardened Runtime 自签（**未公证**，首次打开请右键 → 打开，或 `xattr -dr com.apple.quarantine /Applications/MiHomeHub.app`）。
