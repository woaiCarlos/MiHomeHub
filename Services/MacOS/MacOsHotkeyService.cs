// Copyright (C) 2026 Feiyu
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Avalonia.Threading;
using MiHomeHub.Models;

namespace MiHomeHub.Services.MacOS;

/// <summary>
/// macOS 全局快捷键：CGEventTap（HID 层）+ CoreFoundation run loop。
///
/// Windows 那边是 WH_KEYBOARD_LL 低层钩子，macOS 没有等价物：
/// 唯一能「全局看见并吞掉」按键的办法就是 CGEventTap——把 tap 挂到 HID 层，
/// 回调里返回 NULL 就等于把这次按键吃掉（前台程序再也收不到）。
///
/// 代价：
/// 1. 需要「系统设置 → 隐私与安全性 → 辅助功能」授权。没授权时 tap 建不出来或收不到事件，
///    这里统一降级成 Available=false，界面据此提示用户去开权限，不崩、不静默失效。
/// 2. tap 的回调跑在自己的 run loop 线程上，所有对外动作一律 Post 回 UI 线程再做。
///
/// 键位对齐：绑定里存的是 Win32 虚拟键码（Ctrl/Alt/Shift/Win + 主键），这套数据是跨平台共用的，
/// 所以这里把 macOS 的 virtual keycode（Carbon 的 kVK_*）翻译成 Win32 虚拟键码再比对，
/// 修饰键也是同一套：Command↔Win、Option↔Alt、Control↔Ctrl、Shift↔Shift。
/// </summary>
internal sealed class MacOsHotkeyService : IHotkeyBackend
{
    private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string ApplicationServices = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";

    /// <summary>长按重复的判定窗口：同一键在这段时间内再次 KeyDown 视为系统自动重复，不重复触发。</summary>
    private const long RepeatWindowMs = 1200;

    /// <summary>录制超时：误开录制后不至于一直吞掉全系统按键。</summary>
    private static readonly TimeSpan CaptureTimeout = TimeSpan.FromSeconds(10);

    /// <summary>macOS 侧 modifier 掩码（CGEventFlags）。</summary>
    private const ulong FlagShift = 0x00020000;
    private const ulong FlagControl = 0x00040000;
    private const ulong FlagAlternate = 0x00080000;
    private const ulong FlagCommand = 0x00100000;

    /// <summary>CGEventSourceStateID：读当前系统级修饰键状态。</summary>
    private const int SourceStateHidSystem = 1;

    /// <summary>macOS virtual keycode：Esc。</summary>
    private const int KeyCodeEscape = 0x35;

    /// <summary>绑定命中（已在 UI 线程上投递）。</summary>
    public event Action<HotkeyBinding>? Triggered;

    /// <summary>录制完成（已在 UI 线程上投递）。</summary>
    public event Action<HotkeyCombo>? Captured;

    /// <summary>录制过程中修饰键变化（已在 UI 线程上投递）：界面据此「按一个显示一个」。</summary>
    public event Action<HotkeyModifier>? CaptureProgress;

    /// <summary>录制被取消（Esc / 超时）。</summary>
    public event Action? CaptureCancelled;

    private readonly object Gate = new();
    private readonly TapCallback _tapCallback;
    private List<HotkeyBinding> _bindings = new();
    private bool _enabled = true;
    private bool _capturing;

    /// <summary>录制期间自己记的修饰键状态。</summary>
    private HotkeyModifier _captureModifiers = HotkeyModifier.None;

    private IDisposable? _captureTimeout;

    /// <summary>同一主键最近一次按下的时刻：用来识别长按自动重复。</summary>
    private readonly Dictionary<int, long> _downAt = new();

    /// <summary>已吞掉按下事件的主键：对应的抬键也要吞，避免前台程序只收到半次按键。</summary>
    private readonly HashSet<int> _swallowed = new();

    private nint _tap;

    /// <summary>tap 当前是否在收事件。句柄可以留着复用，但关掉时不该占着监听。</summary>
    private volatile bool _tapEnabled;

    /// <summary>
    /// 界面空闲后请求装过 tap 之后才算数：用户随后在设置里开关设备级热键时能马上补装，
    /// 而启动那几秒不装（跟 Windows 那边一样，等 UI 闲下来再装）。
    /// </summary>
    private bool _hookInstallRequested;

    public MacOsHotkeyService()
    {
        // 委托必须被强引用住：交给原生后它自己不会帮我们保活
        _tapCallback = OnEvent;
    }

    /// <summary>tap 是否在监听：装不上（多半是缺辅助功能权限）时快捷键整体不可用，界面据此给提示。</summary>
    public bool Available => _tapEnabled;

    public bool Capturing
    {
        get
        {
            lock (Gate) return _capturing;
        }
    }

    public void Initialize(bool enabled, IEnumerable<HotkeyBinding> bindings)
    {
        SetBindings(enabled, bindings);
    }

    /// <summary>
    /// 建立 CGEventTap 并起一条后台线程跑 run loop（幂等）。
    /// tap 在这里同步建好，Available 才能立刻反映真实状态；run loop 晚几毫秒跑起来不影响。
    /// </summary>
    public void InstallHook()
    {
        lock (Gate)
        {
            _hookInstallRequested = true;
            if (_tapEnabled) return;

            // 没有可用的设备级热键就别装 tap：tap 需要辅助功能权限，
            // 而且它自己那条 run loop 线程是常驻的，装了没用就是白占一个核。
            // 注意：录制新组合键不受这条限制 —— 见 EnsureCaptureReady。
            if (!_enabled || !HasEnabledBinding())
            {
                DesktopLog.Write("macOS hotkey tap skip（没有启用中的设备级热键绑定）");
                return;
            }

            EnsureTap();
        }

        DesktopLog.Write($"macOS hotkey tap install → {(_tapEnabled ? "ok" : "failed")}");
        if (_tapEnabled && !IsProcessTrusted())
        {
            DesktopLog.Write("macOS hotkey tap 已建，但当前进程没有辅助功能权限，按键可能收不到");
        }
    }

    /// <summary>
    /// 为「录制组合键」准备全局监听：录制时用户按的键可能在别的窗口里，
    /// 窗口内兜底只能兜住本窗口，所以这里尽力把 tap 装上（哪怕当前一条绑定都没有）。
    /// 装不上（没有辅助功能权限）时返回 false，界面退回窗口内录制。
    /// </summary>
    public bool EnsureCaptureReady()
    {
        lock (Gate)
        {
            if (_tapEnabled) return true;

            if (!IsProcessTrusted())
            {
                DesktopLog.Write("macOS hotkey tap skip（录制需要辅助功能权限）");
                return false;
            }

            return EnsureTap();
        }
    }

    /// <summary>
    /// 建 tap（必要时）并打开它。必须在 Gate 内调用。
    /// 句柄留着复用：关掉只是 CGEventTapEnable(0)，下次再开不用重建。
    /// </summary>
    private bool EnsureTap()
    {
        if (_tap == nint.Zero)
        {
            try
            {
                var mask = Mask(CgEventType.KeyDown) | Mask(CgEventType.KeyUp) | Mask(CgEventType.FlagsChanged);
                _tap = CGEventTapCreate(
                    CgEventTapLocation.Hid,
                    CgEventTapPlacement.HeadInsert,
                    CgEventTapOptions.Default,
                    mask,
                    _tapCallback,
                    nint.Zero);
            }
            catch (Exception ex)
            {
                DesktopLog.Write($"macOS hotkey tap create failed: {ex.GetType().Name}: {ex.Message}");
                _tap = nint.Zero;
            }

            if (_tap == nint.Zero)
            {
                _tapEnabled = false;
                DesktopLog.Write("macOS hotkey tap unavailable（需要「系统设置 → 隐私与安全性 → 辅助功能」授权）");
                return false;
            }

            var thread = new Thread(RunTap)
            {
                IsBackground = true,
                Name = "MiHomeHub.MacHotkeyTap"
            };
            thread.Start();
        }

        try
        {
            CGEventTapEnable(_tap, 1);
            _tapEnabled = true;
        }
        catch (Exception ex)
        {
            _tapEnabled = false;
            DesktopLog.Write($"macOS hotkey tap enable failed: {ex.GetType().Name}: {ex.Message}");
            return false;
        }

        return true;
    }

    /// <summary>
    /// 没有启用中的绑定时把 tap 关掉：run loop 线程留着（复用），但不再收事件、不再占监听。
    /// </summary>
    private void ReleaseTapIfIdle()
    {
        lock (Gate)
        {
            if (!_tapEnabled || _tap == nint.Zero) return;
            if (_enabled && HasEnabledBinding()) return;

            try
            {
                CGEventTapEnable(_tap, 0);
            }
            catch (Exception ex)
            {
                DesktopLog.Write($"macOS hotkey tap disable failed: {ex.GetType().Name}: {ex.Message}");
                return;
            }

            _tapEnabled = false;
            DesktopLog.Write("macOS hotkey tap 已关闭（没有启用中的设备级热键绑定）");
        }
    }

    public void SetBindings(bool enabled, IEnumerable<HotkeyBinding> bindings)
    {
        bool shouldInstall;
        lock (Gate)
        {
            _enabled = enabled;
            _bindings = new List<HotkeyBinding>(bindings);
            // 用户在设置里刚打开设备级热键 → 这时补装 tap（启动期还没到 idle，先不装）
            shouldInstall = _hookInstallRequested && !_tapEnabled && enabled && HasEnabledBinding();
        }

        if (shouldInstall) InstallHook();
    }

    public void SetEnabled(bool enabled)
    {
        bool shouldInstall;
        lock (Gate)
        {
            _enabled = enabled;
            shouldInstall = _hookInstallRequested && !_tapEnabled && enabled && HasEnabledBinding();
        }

        if (shouldInstall) InstallHook();
    }

    /// <summary>当前有没有真正启用（Enabled）的绑定。</summary>
    private bool HasEnabledBinding()
    {
        foreach (var binding in _bindings)
        {
            if (binding.Enabled) return true;
        }

        return false;
    }

    /// <summary>开始录制：接下来按下的第一个非修饰键就是目标组合键，期间所有按键都不传给系统。</summary>
    public void BeginCapture()
    {
        // 录制要收的是「按下什么键」，此时还没有任何绑定，InstallHook 会跳过；
        // 这里单独把 tap 装上（装不上就退回窗口内录制）。
        var ready = EnsureCaptureReady();

        lock (Gate)
        {
            _capturing = true;
            // 录制开始前就按住的修饰键（比如先按住 Cmd 再点录制）也要算进去
            _captureModifiers = ModifiersOf(CGEventSourceFlagsState(SourceStateHidSystem));
            _downAt.Clear();
            _swallowed.Clear();
        }

        DesktopLog.Write($"hotkey capture start (mods={_captureModifiers}, globalTap={ready})");
        PostCaptureProgress();

        _captureTimeout?.Dispose();
        _captureTimeout = DispatcherTimer.RunOnce(() =>
        {
            lock (Gate)
            {
                if (!_capturing) return;
                _capturing = false;
            }

            Post(() => CaptureCancelled?.Invoke());
        }, CaptureTimeout);
    }

    public void EndCapture()
    {
        lock (Gate) _capturing = false;
        _captureTimeout?.Dispose();
        _captureTimeout = null;

        // 录完就没人用监听器了：没有启用中的绑定时把它关掉（线程留着复用）。
        ReleaseTapIfIdle();
    }

    /// <summary>后台线程：把 tap 的 mach port 挂进自己的 run loop，然后一直跑。</summary>
    private void RunTap()
    {
        try
        {
            var runLoop = CFRunLoopGetCurrent();

            var source = CFMachPortCreateRunLoopSource(nint.Zero, _tap, nint.Zero);
            if (source == nint.Zero)
            {
                DesktopLog.Write("macOS hotkey tap source 创建失败");
                return;
            }

            // 取当前 run loop 的 mode 当作注册 mode。
            // 注意：新起的线程上 run loop 还没跑过，CFRunLoopCopyCurrentMode 返回的是 NULL；
            // 把 NULL 交给 CFRunLoopAddSource，CoreFoundation 会拿它去 mode 集合里查，
            // CFHash 对 NULL 抛异常后自旋，整进程常驻吃掉一个核（实测 95% CPU）。
            // 所以这里必须兜底成默认 mode。
            var mode = CFRunLoopCopyCurrentMode(runLoop);
            var modeOwned = mode != nint.Zero; // Copy* 返回的是 +1 引用，要自己放
            if (mode == nint.Zero)
            {
                mode = DefaultRunLoopMode();
                modeOwned = false; // 全局常量不是我们持有的引用，不能 release
            }

            if (mode == nint.Zero)
            {
                DesktopLog.Write("macOS hotkey tap source 注册失败（拿不到默认 run loop mode）");
                return;
            }

            try
            {
                CFRunLoopAddSource(runLoop, source, mode);
            }
            catch (Exception ex)
            {
                DesktopLog.Write($"macOS hotkey tap add source failed: {ex.GetType().Name}: {ex.Message}");
                return;
            }
            finally
            {
                if (modeOwned && mode != nint.Zero) CFRelease(mode);
            }

            // source 挂好之后才 enable：早 enable 会漏掉最初几毫秒的按键
            CGEventTapEnable(_tap, 1);
            CFRunLoopRun();
        }
        catch (Exception ex)
        {
            DesktopLog.Write($"macOS hotkey tap loop error: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>
    /// tap 回调：返回事件指针表示放行，返回 NULL 表示吞掉这次按键。
    /// 回调跑在 tap 自己的线程上，这里只做「取键 + 比对 + 投递」，不做任何 UI / IO。
    /// </summary>
    private nint OnEvent(nint proxy, CgEventType type, nint cgEvent, nint userInfo)
    {
        try
        {
            switch (type)
            {
                case CgEventType.KeyDown:
                    return HandleKeyDown(cgEvent);
                case CgEventType.KeyUp:
                    return HandleKeyUp(cgEvent);
                case CgEventType.FlagsChanged:
                    HandleFlagsChanged();
                    return cgEvent;
                case CgEventType.TapDisabledByTimeout:
                case CgEventType.TapDisabledByUserInput:
                    // 系统把 tap 摘了：重新 enable，不然快捷键会静默失灵
                    try
                    {
                        CGEventTapEnable(_tap, 1);
                    }
                    catch
                    {
                        // 忽略：enable 失败就等下次
                    }

                    return cgEvent;
                default:
                    return cgEvent;
            }
        }
        catch
        {
            // 回调里绝不能抛异常，否则 tap 会被系统摘掉
            return cgEvent;
        }
    }

    private nint HandleKeyDown(nint cgEvent)
    {
        var keyCode = (int)CGEventGetIntegerValueField(cgEvent, CgEventField.KeyboardEventKeycode);
        var modifiers = ModifiersOf(CGEventGetFlags(cgEvent));

        if (Capturing)
        {
            if (keyCode == KeyCodeEscape)
            {
                EndCapture();
                DesktopLog.Write("hotkey capture cancelled (Esc)");
                Post(() => CaptureCancelled?.Invoke());
                return nint.Zero;
            }

            if (IsModifierKeyCode(keyCode))
            {
                lock (Gate) _captureModifiers = modifiers;
                PostCaptureProgress();
                return nint.Zero;
            }

            var virtualKey = VirtualKeyOf(keyCode);
            if (virtualKey <= 0)
            {
                // 键码表里没有的键（少见，但系统/外接键盘可能带来）只吞掉，不结束录制
                return nint.Zero;
            }

            var combo = new HotkeyCombo(modifiers, virtualKey);
            EndCapture();
            DesktopLog.Write($"hotkey captured → {HotkeyKeyMap.Describe(combo)} (mac keycode={keyCode})");
            Post(() => Captured?.Invoke(combo));
            return nint.Zero;
        }

        if (!IsEnabled()) return cgEvent;

        var binding = TryMatch(keyCode, modifiers);
        if (binding is null) return cgEvent;

        // 长按只吞键、不再重复触发：否则按住组合键会把按键漏进前台程序
        if (!IsRestarted(keyCode))
        {
            lock (Gate) _swallowed.Add(keyCode);
            Post(() => Triggered?.Invoke(binding));
        }

        return nint.Zero;
    }

    private nint HandleKeyUp(nint cgEvent)
    {
        var keyCode = (int)CGEventGetIntegerValueField(cgEvent, CgEventField.KeyboardEventKeycode);
        lock (Gate)
        {
            _downAt.Remove(keyCode);
            // 被吞掉的那次按下，抬键也吞掉，前台程序不会收到「只有抬键」的残影
            if (_swallowed.Remove(keyCode)) return nint.Zero;
        }

        return cgEvent;
    }

    /// <summary>修饰键变化：录制时用来实时刷新「已按下的键」提示。</summary>
    private void HandleFlagsChanged()
    {
        if (!Capturing) return;
        var modifiers = ModifiersOf(CGEventSourceFlagsState(SourceStateHidSystem));
        lock (Gate)
        {
            if (!_capturing) return;
            _captureModifiers = modifiers;
        }

        PostCaptureProgress();
    }

    /// <summary>同一主键的连续 KeyDown（系统自动重复）返回 true；正常按下会登记时间戳。</summary>
    private bool IsRestarted(int keyCode)
    {
        var now = Environment.TickCount64;
        lock (Gate)
        {
            if (_downAt.TryGetValue(keyCode, out var last) && now - last < RepeatWindowMs)
            {
                _downAt[keyCode] = now;
                return true;
            }

            _downAt[keyCode] = now;
            return false;
        }
    }

    /// <summary>按当前修饰键状态找一条启用中的绑定；没有就返回 null。</summary>
    private HotkeyBinding? TryMatch(int keyCode, HotkeyModifier modifiers)
    {
        lock (Gate)
        {
            if (!_enabled) return null;
            foreach (var binding in _bindings)
            {
                if (!binding.Enabled) continue;
                if (binding.VirtualKey != VirtualKeyOf(keyCode)) continue;
                if ((HotkeyModifier)binding.Modifiers != modifiers) continue;
                return binding;
            }
        }

        return null;
    }

    private bool IsEnabled()
    {
        lock (Gate) return _enabled;
    }

    /// <summary>CGEventFlags → 修饰键位：Command↔Win、Option↔Alt、Control↔Ctrl、Shift↔Shift。</summary>
    private static HotkeyModifier ModifiersOf(ulong flags)
    {
        var modifiers = HotkeyModifier.None;
        if ((flags & FlagShift) != 0) modifiers |= HotkeyModifier.Shift;
        if ((flags & FlagControl) != 0) modifiers |= HotkeyModifier.Ctrl;
        if ((flags & FlagAlternate) != 0) modifiers |= HotkeyModifier.Alt;
        if ((flags & FlagCommand) != 0) modifiers |= HotkeyModifier.Win;
        return modifiers;
    }

    /// <summary>是不是修饰键本身（这些键不作为组合键的主键）。</summary>
    private static bool IsModifierKeyCode(int keyCode) => keyCode is
        0x36 or 0x37 or   // Command
        0x38 or 0x3C or   // Shift
        0x39 or           // CapsLock
        0x3A or 0x3D or   // Option
        0x3B or 0x3E or   // Control
        0x3F;             // Fn

    private void PostCaptureProgress()
    {
        HotkeyModifier modifiers;
        lock (Gate) modifiers = _captureModifiers;
        Post(() => CaptureProgress?.Invoke(modifiers));
    }

    private static void Post(Action action) => Dispatcher.UIThread.Post(action, DispatcherPriority.Input);

    /// <summary>macOS virtual keycode（Carbon kVK_*）→ Win32 虚拟键码。</summary>
    private static int VirtualKeyOf(int keyCode) => VirtualKeyByMacKeyCode.TryGetValue(keyCode, out var vk) ? vk : 0;

    private static readonly Dictionary<int, int> VirtualKeyByMacKeyCode = new()
    {
        // 字母
        [0x00] = 0x41, // A
        [0x01] = 0x53, // S
        [0x02] = 0x44, // D
        [0x03] = 0x46, // F
        [0x04] = 0x48, // H
        [0x05] = 0x47, // G
        [0x06] = 0x5A, // Z
        [0x07] = 0x58, // X
        [0x08] = 0x43, // C
        [0x09] = 0x56, // V
        [0x0B] = 0x42, // B
        [0x0C] = 0x51, // Q
        [0x0D] = 0x57, // W
        [0x0E] = 0x45, // E
        [0x0F] = 0x52, // R
        [0x10] = 0x59, // Y
        [0x11] = 0x54, // T
        [0x1F] = 0x4F, // O
        [0x20] = 0x55, // U
        [0x22] = 0x49, // I
        [0x23] = 0x50, // P
        [0x25] = 0x4C, // L
        [0x26] = 0x4A, // J
        [0x28] = 0x4B, // K
        [0x2D] = 0x4E, // N
        [0x2E] = 0x4D, // M
        // 数字
        [0x12] = 0x31, // 1
        [0x13] = 0x32, // 2
        [0x14] = 0x33, // 3
        [0x15] = 0x34, // 4
        [0x16] = 0x36, // 6
        [0x17] = 0x35, // 5
        [0x19] = 0x39, // 9
        [0x1A] = 0x37, // 7
        [0x1C] = 0x38, // 8
        [0x1D] = 0x30, // 0
        // 符号
        [0x18] = 0xBB, // =
        [0x1B] = 0xBD, // -
        [0x1E] = 0xDD, // ]
        [0x21] = 0xDB, // [
        [0x27] = 0xDE, // '
        [0x29] = 0xBA, // ;
        [0x2A] = 0xDC, // \
        [0x2B] = 0xBC, // ,
        [0x2C] = 0xBF, // /
        [0x2F] = 0xBE, // .
        [0x32] = 0xC0, // `
        // 控制键
        [0x24] = 0x0D, // Return
        [0x30] = 0x09, // Tab
        [0x31] = 0x20, // Space
        [0x33] = 0x08, // Delete（退格）
        [0x35] = 0x1B, // Escape
        [0x39] = 0x14, // CapsLock
        [0x72] = 0x2D, // Help（Insert）
        [0x73] = 0x24, // Home
        [0x74] = 0x21, // PageUp
        [0x75] = 0x2E, // Forward Delete
        [0x77] = 0x23, // End
        [0x79] = 0x22, // PageDown
        // 方向键
        [0x7B] = 0x25, // ←
        [0x7C] = 0x27, // →
        [0x7D] = 0x28, // ↓
        [0x7E] = 0x26, // ↑
        // 功能键
        [0x7A] = 0x70, // F1
        [0x78] = 0x71, // F2
        [0x63] = 0x72, // F3
        [0x76] = 0x73, // F4
        [0x60] = 0x74, // F5
        [0x61] = 0x75, // F6
        [0x62] = 0x76, // F7
        [0x64] = 0x77, // F8
        [0x65] = 0x78, // F9
        [0x6D] = 0x79, // F10
        [0x67] = 0x7A, // F11
        [0x6F] = 0x7B, // F12
        [0x69] = 0x7C, // F13
        [0x6B] = 0x7D, // F14
        [0x71] = 0x7E, // F15
        [0x6A] = 0x7F, // F16
        [0x40] = 0x80, // F17
        [0x4F] = 0x81, // F18
        [0x50] = 0x82, // F19
        [0x5A] = 0x83, // F20
        // 修饰键（作为主键时也能对上 Win32 的左右修饰键码）
        [0x36] = 0x5C, // 右 Command
        [0x37] = 0x5B, // 左 Command
        [0x38] = 0x10, // 左 Shift
        [0x3C] = 0xA1, // 右 Shift
        [0x3A] = 0x12, // 左 Option
        [0x3D] = 0xA5, // 右 Option
        [0x3B] = 0x11, // 左 Control
        [0x3E] = 0xA3, // 右 Control
        // 小键盘
        [0x52] = 0x60, [0x53] = 0x61, [0x54] = 0x62, [0x55] = 0x63, [0x56] = 0x64,
        [0x57] = 0x65, [0x58] = 0x66, [0x59] = 0x67, [0x5B] = 0x68, [0x5C] = 0x69,
        [0x41] = 0x6E, // 小键盘 .
        [0x43] = 0x6A, // 小键盘 *
        [0x45] = 0x6B, // 小键盘 +
        [0x4B] = 0x6F, // 小键盘 /
        [0x4E] = 0x6D, // 小键盘 -
        [0x4C] = 0x0D  // 小键盘 Enter
    };

    // ===== CoreGraphics / CoreFoundation =====

    private enum CgEventTapLocation
    {
        Hid = 0,
        Session = 1,
        AnnotatedSession = 2
    }

    private enum CgEventTapPlacement
    {
        HeadInsert = 0,
        TailAppend = 1
    }

    private enum CgEventTapOptions
    {
        Default = 0,
        ListenOnly = 1
    }

    private enum CgEventType
    {
        KeyDown = 10,
        KeyUp = 11,
        FlagsChanged = 12,

        /// <summary>tap 因为超时被系统摘掉（回调超时或用户切换了输入源）——需要自己重新 enable。</summary>
        TapDisabledByTimeout = 0xFE,

        /// <summary>tap 被用户输入事件摘掉——同样要重新 enable。</summary>
        TapDisabledByUserInput = 0xFF
    }

    private enum CgEventField
    {
        KeyboardEventKeycode = 9
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint TapCallback(nint proxy, CgEventType type, nint cgEvent, nint userInfo);

    [DllImport(CoreGraphics)]
    private static extern nint CGEventTapCreate(
        CgEventTapLocation tap,
        CgEventTapPlacement place,
        CgEventTapOptions options,
        ulong eventsOfInterest,
        TapCallback callback,
        nint userInfo);

    [DllImport(CoreGraphics)]
    private static extern void CGEventTapEnable(nint tap, byte enable);

    [DllImport(CoreGraphics)]
    private static extern long CGEventGetIntegerValueField(nint cgEvent, CgEventField field);

    [DllImport(CoreGraphics)]
    private static extern ulong CGEventGetFlags(nint cgEvent);

    [DllImport(CoreGraphics)]
    private static extern ulong CGEventSourceFlagsState(int stateId);

    [DllImport(CoreFoundation)]
    private static extern nint CFRunLoopGetCurrent();

    [DllImport(CoreFoundation)]
    private static extern nint CFRunLoopCopyCurrentMode(nint runLoop);

    [DllImport(CoreFoundation)]
    private static extern void CFRunLoopAddSource(nint runLoop, nint source, nint mode);

    [DllImport(CoreFoundation)]
    private static extern nint CFMachPortCreateRunLoopSource(nint allocator, nint machPort, nint order);

    [DllImport(CoreFoundation)]
    private static extern void CFRunLoopRun();

    [DllImport(CoreFoundation)]
    private static extern void CFRelease(nint cf);

    [DllImport(CoreFoundation)]
    private static extern nint CFStringCreateWithCString(nint allocator, byte[] cStr, int encoding);

    /// <summary>kCFStringEncodingUTF8。</summary>
    private const int CFStringEncodingUtf8 = 0x08000100;

    /// <summary>
    /// 取 CoreFoundation 的默认 run loop mode（kCFRunLoopDefaultMode）。
    /// 它是一个全局 CFStringRef 常量，先用 dlsym 拿符号地址再读出指针值；
    /// 拿不到就按同样的内容新建一个（CFString 的相等与哈希都按内容算，集合查找照样命中）。
    /// </summary>
    private static nint DefaultRunLoopMode()
    {
        try
        {
            var handle = NativeLibrary.Load(CoreFoundation);
            if (NativeLibrary.TryGetExport(handle, "kCFRunLoopDefaultMode", out var symbol) &&
                symbol != nint.Zero)
            {
                var value = Marshal.ReadIntPtr(symbol);
                if (value != nint.Zero) return value;
            }
        }
        catch (Exception ex)
        {
            DesktopLog.Write($"macOS default run loop mode via dlsym failed: {ex.GetType().Name}: {ex.Message}");
        }

        try
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes("kCFRunLoopDefaultMode\0");
            return CFStringCreateWithCString(nint.Zero, bytes, CFStringEncodingUtf8);
        }
        catch
        {
            return nint.Zero;
        }
    }

    [DllImport(ApplicationServices)]
    private static extern byte AXIsProcessTrusted();

    private static ulong Mask(CgEventType type) => 1UL << (int)type;

    /// <summary>当前进程有没有辅助功能权限：没有的话 tap 建了也收不到按键。</summary>
    private static bool IsProcessTrusted()
    {
        try
        {
            return AXIsProcessTrusted() != 0;
        }
        catch
        {
            return true;
        }
    }
}
