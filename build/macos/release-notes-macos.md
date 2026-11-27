MiHomeHub **macOS 版 1.0.4**（同一套 Avalonia 代码，Windows 版行为不变）

macOS 原生外壳：
- 标题栏改成红黄绿三个圆点：**红＝隐藏这一扇窗**（应用继续驻留菜单栏，退出用菜单栏「退出」或 ⌘Q）、黄＝最小化到 Dock、绿＝铺满工作区（macOS 没有真全屏）
- **点 Dock 图标能唤回**最小化的窗口
- 窗口四边拖拽缩放跟手、不抖动；窗口不再留一圈透明外框
- 桌面分区卡片：抬到桌面图标层（能点能拖）、改用 AppKit 原生拖窗跟随手、默认落在**主屏**工作区右上角、配色改不透明底色（不再四角黑边）
- 桌面组件显隐：菜单栏开关 + 全局快捷键 `Alt+Cmd+D`（设置页可换），用 Carbon `RegisterEventHotKey` 注册，**不需要辅助功能权限**（macOS 桌面双击依赖该权限，自签分发每次重编译签名都会变、授权会被系统重置，所以放弃桌面双击）
- 开机自启走 LaunchAgent；更新走 GitHub Release（dmg 就地替换 .app 后自动重启）
- 登录凭证存 macOS **钥匙串**，不再是明文 auth.json

打包：`.app` + `.dmg`，Apple Silicon / Intel 双架构，Hardened Runtime 自签（**未公证**，首次打开请右键 → 打开，或 `xattr -dr com.apple.quarantine /Applications/MiHomeHub.app`）。
