// Copyright (C) 2026 Feiyu
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Avalonia.Threading;

namespace MiHomeHub.Services.MacOS;

/// <summary>
/// macOS 全局「双击桌面空白处」监听。
///
/// <para>
/// Windows 那套是 WH_MOUSE_LL 全局钩子，macOS 没有等价物，这里用 CGEventTap：
/// 在 HID 层挂一个只订阅「左键按下」的 tap，事件回调跑在专用线程的 CFRunLoop 上。
/// 拿到两次左键按下（间隔 ≤ 500ms、位移 ≤ 8px）后，再用 CGWindowList 判断落点是不是
/// Finder 的桌面窗口，是就把「双击桌面」这个动作 Post 回 UI 线程。
/// </para>
///
/// <para>
/// 落点判定是启发式，说明白限制：
/// <list type="bullet">
/// <item>桌面图标和桌面空白在窗口列表里是同一张 Finder 桌面窗（图标画在它上面），
/// CGWindowList 分不出来 —— 所以「点到图标」仍会被当成空白处触发。</item>
/// <item>本程序自己的卡片用 owner PID 单独判：卡片停在 kCGDesktopWindowLevel，
/// 在 Finder 桌面窗之下，靠前后顺序判不出来，必须独立扫一遍自己的窗口。</item>
/// <item>Finder 桌面窗可能落在普通层(0)，也可能落在 kCGDesktopIconWindowLevel
/// （桌面图标层）—— 两个都认，否则这张卡在部分系统版本上永远不触发。</item>
/// </list>
/// </para>
///
/// <para>
/// 权限：CGEventTap 属于「辅助功能」范畴，没授权时 <c>AXIsProcessTrusted()</c> 返回 false，
/// 这里直接返回 false 让上层安静降级（不弹权限框、不打断启动）。
/// </para>
/// </summary>
internal sealed class MacOsDoubleClickWatcher : IDisposable
{
    /// <summary>两次左键按下之间算双击的最大间隔（毫秒）。</summary>
    private const long DoubleClickIntervalMs = 500;

    /// <summary>两次左键按下之间允许的最大位移（点）。</summary>
    private const double DoubleClickRadiusPt = 8;

    /// <summary>两次触发之间最小间隔（毫秒）：按住不动连点时别把卡片闪成抽搐。</summary>
    private const long FireDebounceMs = 350;

    /// <summary>kCGDesktopWindowLevel：壁纸层（桌面背景窗所在层）。</summary>
    private const double DesktopWindowLevel = -2147483623;

    /// <summary>kCGDesktopIconWindowLevel：桌面图标所在层（比壁纸层高一层）。</summary>
    private const double DesktopIconWindowLevel = -2147483603;

    /// <summary>kCGNormalWindowLevel：普通应用窗口层。</summary>
    private const double NormalWindowLevel = 0;

    /// <summary>kCGFloatingWindowLevel：悬浮窗层。</summary>
    private const double FloatingWindowLevel = 3;

    /// <summary>kCGDockWindowLevel：Dock 层（整屏透明窗，按名字跳过）。</summary>
    private const double DockWindowLevel = 20;

    private const uint kCGHIDEventTap = 0;
    private const uint kCGHeadInsertEventTap = 0;
    private const uint kCGEventTapOptionDefault = 0;
    private const uint kCGEventLeftMouseDown = 1;
    private const uint kCGEventTapDisabledByTimeout = 0xFFFFFFFE;
    private const uint kCGEventTapDisabledByUserInput = 0xFFFFFFFF;

    /// <summary>kCGWindowListOptionOnScreenOnly。</summary>
    private const uint kCGWindowListOptionOnScreenOnly = 1;

    /// <summary>kCGNullWindowID：列出所有窗口。</summary>
    private const uint kCGNullWindowID = 0;

    private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string ApplicationServices = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";
    private const string LibSystem = "/usr/lib/libSystem.dylib";

    [StructLayout(LayoutKind.Sequential)]
    private struct CGPoint
    {
        public double X;
        public double Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CGRect
    {
        public double X;
        public double Y;
        public double Width;
        public double Height;
    }

    /// <summary>窗口矩形（全局显示坐标，点为单位）。</summary>
    private readonly struct WindowRect
    {
        public WindowRect(double x, double y, double width, double height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public double X { get; }
        public double Y { get; }
        public double Width { get; }
        public double Height { get; }

        public bool Contains(double px, double py)
            => px >= X && px < X + Width && py >= Y && py < Y + Height;
    }

    private delegate nint EventTapCallback(nint proxy, uint type, nint cgEvent, nint userInfo);

    /// <summary>回调委托必须被 GC 认住，否则 tap 会拿到野指针。</summary>
    private static readonly EventTapCallback TapCallback = OnEvent;

    // 全局唯一会话：TryInstall 装一次，Dispose 拆一次
    private static Action? _callback;
    private static nint _tap;
    private static nint _source;
    private static nint _runLoop;
    private static Thread? _thread;

    private static long _lastDownMs;
    private static double _lastDownX;
    private static double _lastDownY;
    private static long _lastFireMs;

    /// <summary>当前系统是否支持（只有 macOS 有 CGEventTap 这条路）。</summary>
    public static bool IsSupported => OperatingSystem.IsMacOS();

    /// <summary>
    /// 安装监听。没辅助功能权限 / 环境不支持 / tap 创建失败时返回 false（调用方降级即可）。
    /// </summary>
    public static bool TryInstall(Action onDoubleClick)
    {
        if (!IsSupported || onDoubleClick is null) return false;
        if (_tap != nint.Zero) return true;

        try
        {
            // CGEventTap 属于辅助功能范畴：没授权就装不上，这里直接安静返回
            if (AXIsProcessTrusted() == 0)
            {
                DesktopLog.Write("[mac] 未授予辅助功能权限，双击桌面切换不可用");
                return false;
            }

            _callback = onDoubleClick;

            // CGEventMaskBit(kCGEventLeftMouseDown) = 1 << 1
            _tap = CGEventTapCreate(kCGHIDEventTap, kCGHeadInsertEventTap, kCGEventTapOptionDefault,
                1UL << (int)kCGEventLeftMouseDown, TapCallback, nint.Zero);
            if (_tap == nint.Zero)
            {
                _callback = null;
                DesktopLog.Write("[mac] CGEventTap 创建失败");
                return false;
            }

            _source = CFMachPortCreateRunLoopSource(nint.Zero, _tap, 0);
            if (_source == nint.Zero)
            {
                CGEventTapEnable(_tap, 0);
                CFMachPortInvalidate(_tap);
                _tap = nint.Zero;
                _callback = null;
                return false;
            }

            _thread = new Thread(RunLoopThread)
            {
                IsBackground = true,
                Name = "MiHomeHub.MacDoubleClick",
            };
            _thread.Start();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[mac] 安装双击监听失败: {ex.Message}");
            _callback = null;
            return false;
        }
    }

    /// <summary>拆掉监听（全局会话唯一，任意实例的 Dispose 都作用于当前会话）。</summary>
    public void Dispose()
    {
        Thread? thread = null;
        try
        {
            var tap = _tap;
            if (tap != nint.Zero)
            {
                try { CGEventTapEnable(tap, 0); } catch { }
                try { CFMachPortInvalidate(tap); } catch { }
            }

            var rl = _runLoop;
            if (rl != nint.Zero)
            {
                try { CFRunLoopStop(rl); } catch { }
                try { CFRunLoopWakeUp(rl); } catch { }
            }

            thread = _thread;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[mac] 拆双击监听失败: {ex.Message}");
        }
        finally
        {
            _tap = nint.Zero;
            _source = nint.Zero;
            _runLoop = nint.Zero;
            _callback = null;
            _thread = null;
        }

        // run loop 停了线程自己会退出，等一小会儿，别留一条野线程
        try { thread?.Join(300); } catch { }
    }

    // ================= 事件循环 =================

    /// <summary>专用线程：tap 的 mach port 挂进这条 run loop，回调就跑在这里。</summary>
    private static void RunLoopThread()
    {
        try
        {
            var rl = CFRunLoopGetCurrent();
            _runLoop = rl;
            CFRunLoopAddSource(rl, _source, CommonModes);
            // tap 创建出来是禁用的，挂在 run loop 上之后再打开
            CGEventTapEnable(_tap, 1);
            CFRunLoopRun();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[mac] 事件循环退出: {ex.Message}");
        }
    }

    private static nint OnEvent(nint proxy, uint type, nint cgEvent, nint userInfo)
    {
        try
        {
            // 回调跑得太久会被系统禁用（超时/用户输入）：必须重新打开，否则后面再也收不到事件
            if (type == kCGEventTapDisabledByTimeout || type == kCGEventTapDisabledByUserInput)
            {
                var tap = _tap;
                if (tap != nint.Zero) CGEventTapEnable(tap, 1);
                return cgEvent;
            }

            if (type == kCGEventLeftMouseDown)
            {
                var pt = CGEventGetLocation(cgEvent);
                HandleLeftDown(pt);
            }
        }
        catch
        {
            // 回调里绝不能抛异常，否则事件 tap 会被系统摘掉
        }

        // 原样返回事件：不吞掉任何鼠标事件
        return cgEvent;
    }

    private static void HandleLeftDown(in CGPoint pt)
    {
        var now = Environment.TickCount64;
        var second = _lastDownMs != 0
                     && now - _lastDownMs <= DoubleClickIntervalMs
                     && Math.Abs(pt.X - _lastDownX) <= DoubleClickRadiusPt
                     && Math.Abs(pt.Y - _lastDownY) <= DoubleClickRadiusPt;

        if (!second)
        {
            _lastDownMs = now;
            _lastDownX = pt.X;
            _lastDownY = pt.Y;
            return;
        }

        _lastDownMs = 0;

        // 双击成立，再看落点是不是桌面空白处
        if (!IsDesktopBlank(pt)) return;

        if (now - _lastFireMs < FireDebounceMs) return;
        _lastFireMs = now;

        var callback = _callback;
        if (callback is null) return;

        // 事件回调在专用线程上，显隐切换必须回 UI 线程
        Dispatcher.UIThread.Post(() => callback(), DispatcherPriority.Input);
    }

    // ================= 落点判定 =================

    /// <summary>
    /// 落点是不是「桌面空白处」。
    /// <para>
    /// 判定只看窗口层级，不看窗口名：中文系统里 Finder 的窗口名是「访达」，
    /// 按名字匹配必然失效，所以这里改成
    /// 「这一层有没有铺满显示器的桌面窗」+「有没有应用窗口盖在上面」。
    /// </para>
    /// <para>
    /// Dock 的窗口是整屏大的透明窗（层级 20），会永远第一个命中，
    /// 所以按窗口名「Dock」跳过它；其余系统 UI（菜单栏、通知中心）直接判定为「不是桌面」。
    /// </para>
    /// </summary>
    private static bool IsDesktopBlank(in CGPoint pt)
    {
        // 自己的卡片：卡片停在 kCGDesktopWindowLevel，在 Finder 桌面窗之下，
        // 靠前后顺序判不出来，必须按 owner PID 独立扫一遍。
        if (IsOnOwnWindow(pt)) return false;

        var list = CGWindowListCopyWindowInfo(kCGWindowListOptionOnScreenOnly, kCGNullWindowID);
        if (list == nint.Zero) return false;

        try
        {
            var myPid = (long)Environment.ProcessId;
            var count = CFArrayGetCount(list);
            var desktopFound = false;

            for (nint i = 0; i < count; i++)
            {
                var info = CFArrayGetValueAtIndex(list, i);
                if (info == nint.Zero) continue;
                if (GetOwnerPid(info) == myPid) continue;

                var bounds = GetWindowBounds(info);
                if (!bounds.Contains(pt.X, pt.Y)) continue;

                var layer = GetWindowLayer(info);

                // 普通窗口 / 悬浮窗口：一定盖在桌面之上，点到它就不是桌面
                if (layer == NormalWindowLevel || layer == FloatingWindowLevel) return false;

                // 系统 UI：菜单栏、通知中心等。Dock 是整屏透明窗，按名字跳过。
                if (layer >= DockWindowLevel)
                {
                    if (string.Equals(GetOwnerName(info), "Dock", StringComparison.Ordinal)) continue;
                    return false;
                }

                // 桌面层：壁纸层 / 桌面图标层。两个都认，并且要铺满所在显示器。
                if (layer == DesktopWindowLevel || layer == DesktopIconWindowLevel)
                {
                    if (CoversWholeDisplay(bounds, pt)) desktopFound = true;
                }
            }

            if (!desktopFound) return false;

            // 桌面上有图标时，落点可能压在图标上：用辅助功能 API 认一下，避免误触发。
            return !IsOnDesktopIcon(pt);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[mac] 桌面落点判定失败: {ex.Message}");
            return false;
        }
        finally
        {
            CFRelease(list);
        }
    }

    /// <summary>
    /// 落点是不是桌面上的图标。
    /// 桌面图标和桌面空白在窗口列表里是同一张窗（图标画在它上面），
    /// 只有辅助功能树能区分：图标的 AXRole 是 AXIcon。
    /// 没授权辅助功能或查询失败时返回 false（按空白处理）。
    /// </summary>
    private static bool IsOnDesktopIcon(in CGPoint pt)
    {
        try
        {
            var status = AXUIElementCopyElementAtPosition(IntPtr.Zero, (float)pt.X, (float)pt.Y, out var element);
            if (status != 0 || element == IntPtr.Zero) return false;
            try
            {
                if (AXUIElementCopyAttributeValue(element, CfKeys.AxRole, out var roleRef) != 0 || roleRef == IntPtr.Zero)
                    return false;
                try
                {
                    var role = CFStringToManagedString(roleRef);
                    return string.Equals(role, "AXIcon", StringComparison.Ordinal);
                }
                finally
                {
                    CFRelease(roleRef);
                }
            }
            finally
            {
                CFRelease(element);
            }
        }
        catch
        {
            return false;
        }
    }

    /// <summary>窗口是否铺满落点所在的那块显示器（桌面窗的特征）。</summary>
    private static bool CoversWholeDisplay(in WindowRect bounds, in CGPoint pt)
    {
        try
        {
            var displays = new uint[16];
            uint count;
            CGGetDisplaysWithPoint(pt, (uint)displays.Length, displays, out count);
            if (count == 0) return false;

            var screen = CGDisplayBounds(displays[0]);
            const double eps = 1.0;
            return bounds.X <= screen.X + eps
                   && bounds.Y <= screen.Y + eps
                   && bounds.X + bounds.Width >= screen.X + screen.Width - eps
                   && bounds.Y + bounds.Height >= screen.Y + screen.Height - eps;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>落点是否在本程序自己的窗口上（卡片本体）。</summary>
    private static bool IsOnOwnWindow(in CGPoint pt)
    {
        var list = CGWindowListCopyWindowInfo(kCGWindowListOptionOnScreenOnly, kCGNullWindowID);
        if (list == nint.Zero) return false;

        try
        {
            var myPid = (long)Environment.ProcessId;
            var count = CFArrayGetCount(list);
            for (nint i = 0; i < count; i++)
            {
                var info = CFArrayGetValueAtIndex(list, i);
                if (info == nint.Zero) continue;
                if (GetOwnerPid(info) != myPid) continue;

                var bounds = GetWindowBounds(info);
                if (bounds.Contains(pt.X, pt.Y)) return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
        finally
        {
            CFRelease(list);
        }
    }

    // ================= 窗口信息读取 =================

    private static string GetOwnerName(nint info)
    {
        var value = CFDictionaryGetValue(info, KeyOwnerName);
        if (value == nint.Zero) return "";
        var buffer = new byte[256];
        if (CFStringGetCString(value, buffer, buffer.Length, Utf8Encoding) == 0) return "";
        return Encoding.UTF8.GetString(buffer).TrimEnd('\0');
    }

    private static long GetOwnerPid(nint info)
    {
        var value = CFDictionaryGetValue(info, KeyOwnerPid);
        return value == nint.Zero ? 0 : (long)ReadNumber(value);
    }

    private static double GetWindowLayer(nint info)
    {
        var value = CFDictionaryGetValue(info, KeyLayer);
        return value == nint.Zero ? double.NaN : ReadNumber(value);
    }

    private static WindowRect GetWindowBounds(nint info)
    {
        var bounds = CFDictionaryGetValue(info, KeyBounds);
        if (bounds == nint.Zero) return default;
        return new WindowRect(
            ReadDictNumber(bounds, KeyX),
            ReadDictNumber(bounds, KeyY),
            ReadDictNumber(bounds, KeyWidth),
            ReadDictNumber(bounds, KeyHeight));
    }

    private static double ReadDictNumber(nint dict, nint key)
    {
        var value = CFDictionaryGetValue(dict, key);
        return value == nint.Zero ? 0 : ReadNumber(value);
    }

    /// <summary>读 CFNumber（层号、PID 这类字段）。类型不匹配时依次退回其它表示。</summary>
    private static double ReadNumber(nint number)
    {
        var buffer = Marshal.AllocHGlobal(8);
        try
        {
            // kCFNumberSInt64Type = 3
            if (CFNumberGetValue(number, 3, buffer) != 0) return Marshal.ReadInt64(buffer);
            // kCFNumberSInt32Type = 2
            if (CFNumberGetValue(number, 2, buffer) != 0) return Marshal.ReadInt32(buffer);
            // kCFNumberDoubleType = 5（CFNumber 的 double 也是按 8 字节 IEEE754 写出来）
            if (CFNumberGetValue(number, 5, buffer) != 0)
                return BitConverter.Int64BitsToDouble(Marshal.ReadInt64(buffer));
            return 0;
        }
        catch
        {
            return 0;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>CFString 键（用完不释放：进程级常量）。</summary>
    private static class CfKeys
    {
        public static readonly nint OwnerName = CFStringCreateWithCString(nint.Zero, "kCGWindowOwnerName", Utf8Encoding);
        public static readonly nint OwnerPid = CFStringCreateWithCString(nint.Zero, "kCGWindowOwnerPID", Utf8Encoding);
        public static readonly nint Layer = CFStringCreateWithCString(nint.Zero, "kCGWindowLayer", Utf8Encoding);
        public static readonly nint Bounds = CFStringCreateWithCString(nint.Zero, "kCGWindowBounds", Utf8Encoding);
        public static readonly nint X = CFStringCreateWithCString(nint.Zero, "X", Utf8Encoding);
        public static readonly nint Y = CFStringCreateWithCString(nint.Zero, "Y", Utf8Encoding);
        public static readonly nint Width = CFStringCreateWithCString(nint.Zero, "Width", Utf8Encoding);
        public static readonly nint Height = CFStringCreateWithCString(nint.Zero, "Height", Utf8Encoding);

        /// <summary>辅助功能属性名：AXRole（元素角色，图标是 AXIcon）。</summary>
        public static readonly nint AxRole = CFStringCreateWithCString(nint.Zero, "AXRole", Utf8Encoding);
    }

    private static nint KeyOwnerName => CfKeys.OwnerName;
    private static nint KeyOwnerPid => CfKeys.OwnerPid;
    private static nint KeyLayer => CfKeys.Layer;
    private static nint KeyBounds => CfKeys.Bounds;
    private static nint KeyX => CfKeys.X;
    private static nint KeyY => CfKeys.Y;
    private static nint KeyWidth => CfKeys.Width;
    private static nint KeyHeight => CfKeys.Height;

    // ================= 原生声明 =================

    private const uint Utf8Encoding = 0x08000100;

    [DllImport(CoreGraphics)]
    private static extern nint CGEventTapCreate(uint tap, uint place, uint options, ulong events,
        EventTapCallback callback, nint userInfo);

    [DllImport(CoreGraphics)]
    private static extern void CGEventTapEnable(nint tap, byte enable);

    [DllImport(CoreGraphics)]
    private static extern CGPoint CGEventGetLocation(nint cgEvent);

    [DllImport(CoreGraphics)]
    private static extern nint CGWindowListCopyWindowInfo(uint option, uint windowId);

    [DllImport(CoreGraphics)]
    private static extern void CGGetDisplaysWithPoint(CGPoint point, uint maxDisplays, [Out] uint[] displays,
        out uint matchingDisplayCount);

    [DllImport(CoreGraphics)]
    private static extern CGRect CGDisplayBounds(uint display);

    [DllImport(CoreFoundation)]
    private static extern nint CFMachPortCreateRunLoopSource(nint allocator, nint port, nint order);

    [DllImport(CoreFoundation)]
    private static extern void CFMachPortInvalidate(nint port);

    [DllImport(CoreFoundation)]
    private static extern nint CFRunLoopGetCurrent();

    [DllImport(CoreFoundation)]
    private static extern void CFRunLoopAddSource(nint runLoop, nint source, nint mode);

    [DllImport(CoreFoundation)]
    private static extern void CFRunLoopStop(nint runLoop);

    [DllImport(CoreFoundation)]
    private static extern void CFRunLoopWakeUp(nint runLoop);

    [DllImport(CoreFoundation)]
    private static extern void CFRunLoopRun();

    [DllImport(LibSystem)]
    private static extern nint dlsym(nint handle, [MarshalAs(UnmanagedType.LPUTF8Str)] string symbol);

    /// <summary>取屏幕坐标处的辅助功能元素（IntPtr.Zero = 系统级）。</summary>
    [DllImport(ApplicationServices)]
    private static extern int AXUIElementCopyElementAtPosition(nint systemWide, float x, float y, out nint element);

    /// <summary>读辅助功能元素的属性（属性名是 CFString）。</summary>
    [DllImport(ApplicationServices)]
    private static extern int AXUIElementCopyAttributeValue(nint element, nint attributeName, out nint value);

    /// <summary>CFString 转托管字符串。</summary>
    private static string CFStringToManagedString(nint value)
    {
        if (value == nint.Zero) return "";
        var buffer = new byte[256];
        if (CFStringGetCString(value, buffer, buffer.Length, Utf8Encoding) == 0) return "";
        return Encoding.UTF8.GetString(buffer).TrimEnd('\0');
    }

    /// <summary>RTLD_DEFAULT：Darwin 上等于 (void*)-2，表示「在默认命名空间里找符号」。</summary>
    private static readonly nint RTLD_DEFAULT = new nint(-2);

    /// <summary>
    /// kCFRunLoopCommonModes 是 CoreFoundation 导出的**全局常量变量**（CFStringRef），不是函数，
    /// C# 不能 extern 声明成方法 —— 只能用 dlsym 取符号地址再解引用出指针。
    /// 万一取不到，退回同内容的 CFString：run loop 是按模式名（CFEqual）比较的，内容一致即可。
    /// </summary>
    private static readonly nint CommonModes = ResolveCommonModes();

    private static nint ResolveCommonModes()
    {
        try
        {
            var address = dlsym(RTLD_DEFAULT, "kCFRunLoopCommonModes");
            if (address != nint.Zero)
            {
                var value = Marshal.ReadIntPtr(address);
                if (value != nint.Zero) return value;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[mac] dlsym kCFRunLoopCommonModes 失败: {ex.Message}");
        }

        try
        {
            return CFStringCreateWithCString(nint.Zero, "kCFRunLoopCommonModes", Utf8Encoding);
        }
        catch
        {
            return nint.Zero;
        }
    }

    [DllImport(CoreFoundation)]
    private static extern nint CFArrayGetCount(nint array);

    [DllImport(CoreFoundation)]
    private static extern nint CFArrayGetValueAtIndex(nint array, nint index);

    [DllImport(CoreFoundation)]
    private static extern nint CFDictionaryGetValue(nint dict, nint key);

    [DllImport(CoreFoundation)]
    private static extern void CFRelease(nint cf);

    [DllImport(CoreFoundation)]
    private static extern nint CFStringCreateWithCString(nint alloc, [MarshalAs(UnmanagedType.LPUTF8Str)] string cStr,
        uint encoding);

    [DllImport(CoreFoundation)]
    private static extern byte CFStringGetCString(nint str, [Out] byte[] buffer, nint bufferSize, uint encoding);

    [DllImport(CoreFoundation, EntryPoint = "CFNumberGetValue")]
    private static extern byte CFNumberGetValue(nint number, int type, nint valuePtr);

    /// <summary>辅助功能（Accessibility）授权：CGEventTap 的前提。</summary>
    [DllImport(ApplicationServices)]
    private static extern byte AXIsProcessTrusted();
}
