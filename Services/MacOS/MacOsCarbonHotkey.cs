// Copyright (C) 2026 Feiyu
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace MiHomeHub.Services.MacOS;

/// <summary>
/// macOS 全局快捷键（Carbon <c>RegisterEventHotKey</c>）—— <b>不需要「辅助功能」权限</b>。
///
/// <para>
/// 为什么要 Carbon 而不是 CGEventTap：CGEventTap 挂在 HID 层，macOS 规定必须先在
/// 「系统设置 → 隐私与安全性 → 辅助功能」里给这个程序授权。而本项目是自签（ad-hoc）分发，
/// 每次重新编译签名都会变，系统会把新程序当成「另一个应用」→ 授权被重置 → 用户还得再点一次。
/// 桌面双击、全局热键这类功能因此一直不稳定。
/// Carbon 的热键是系统注册的全局快捷键，授权都不需要，稳定性也更好。
/// </para>
///
/// <para>
/// 代价：Carbon 只能注册<b>固定组合</b>（注册时就要知道键位），不能像 CGEventTap 那样
/// 监听任意按键去「录制」组合。所以组合要么用预设，要么用系统设置里手填。
/// </para>
///
/// <para>
/// 用法：<see cref="TryRegister"/> 注册一组组合，按下时回调 <see cref="Pressed"/>；
/// 注册失败（组合被别的程序占用 / 组合非法）返回 false，调用方据此提示用户。
/// </para>
/// </summary>
internal static class MacOsCarbonHotkey
{
    private const string Carbon = "/System/Library/Frameworks/Carbon.framework/Carbon";

    // ===== Carbon 修饰键掩码 =====
    private const uint CarbonCommand = 0x0100;
    private const uint CarbonShift = 0x0200;
    private const uint CarbonOption = 0x0800;
    private const uint CarbonControl = 0x1000;

    // ===== Carbon 事件常量 =====
    private const uint EventClassKeyboard = 0x6B657962; // 'keyb'
    private const uint EventHotKeyPressed = 5;
    private const uint ParamDirectObject = 0x2D2D2D2D; // '----'
    private const uint TypeEventHotKeyId = 0x686B6964; // 'hkid'
    private const uint HotKeySignature = 0x6B484B59; // 'kHKY'

    [StructLayout(LayoutKind.Sequential)]
    private struct EventTypeSpec
    {
        public uint EventClass;
        public uint EventKind;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EventHotKeyId
    {
        public uint Signature;
        public uint Id;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int EventHandlerProc(nint handlerCall, nint evt, nint userData);

    [DllImport(Carbon)]
    private static extern nint GetApplicationEventTarget();

    [DllImport(Carbon)]
    private static extern int InstallEventHandler(
        nint target, EventHandlerProc handler, uint numTypes,
        EventTypeSpec[] list, nint userData, out nint handlerRef);

    [DllImport(Carbon)]
    private static extern int RemoveEventHandler(nint handlerRef);

    [DllImport(Carbon)]
    private static extern int RegisterEventHotKey(
        uint hotKeyCode, uint hotKeyModifiers, EventHotKeyId id,
        nint target, uint options, out nint hotKeyRef);

    [DllImport(Carbon)]
    private static extern int UnregisterEventHotKey(nint hotKeyRef);

    [DllImport(Carbon)]
    private static extern int GetEventParameter(
        nint evt, uint name, uint desiredType, out uint actualType,
        uint size, out uint actualSize, nint data);

    // ===== 运行期状态 =====
    private static readonly object Gate = new();
    private static EventHandlerProc? _handlerProc;   // 委托必须被强引用：交给原生后它不会帮我们保活
    private static nint _handlerRef;
    private static nint _hotKeyRef;
    private static string _currentCombo = "";

    /// <summary>快捷键被按下（已在 UI 线程上投递）。参数是触发的组合字符串。</summary>
    public static event Action<string>? Pressed;

    /// <summary>当前已注册的组合（没有注册时为空串）。</summary>
    public static string CurrentCombo
    {
        get { lock (Gate) return _currentCombo; }
    }

    /// <summary>
    /// 注册一个全局快捷键（会先注销旧的）。
    /// 组合写法：<c>Alt+Cmd+D</c>、<c>Ctrl+Shift+F12</c>、<c>Cmd+1</c>……
    /// 返回 false 表示注册失败（组合非法 / 已被别的程序占用）。
    /// </summary>
    public static bool TryRegister(string combo)
    {
        Unregister();

        if (string.IsNullOrWhiteSpace(combo)) return true;
        if (!TryParse(combo, out var keyCode, out var modifiers))
        {
            DesktopLog.Write($"[mac] 全局快捷键组合无法识别: {combo}");
            return false;
        }

        lock (Gate)
        {
            try
            {
                if (_handlerRef == nint.Zero)
                {
                    _handlerProc = OnHotKey;
                    var types = new[] { new EventTypeSpec { EventClass = EventClassKeyboard, EventKind = EventHotKeyPressed } };
                    var status = InstallEventHandler(GetApplicationEventTarget(), _handlerProc, 1, types, nint.Zero, out _handlerRef);
                    if (status != 0 || _handlerRef == nint.Zero)
                    {
                        DesktopLog.Write($"[mac] 安装 Carbon 热键事件处理器失败 status={status}");
                        _handlerProc = null;
                        return false;
                    }
                }

                var id = new EventHotKeyId { Signature = HotKeySignature, Id = 1 };
                var reg = RegisterEventHotKey(keyCode, modifiers, id, GetApplicationEventTarget(), 0, out _hotKeyRef);
                if (reg != 0 || _hotKeyRef == nint.Zero)
                {
                    DesktopLog.Write($"[mac] 注册全局快捷键失败 status={reg} combo={combo}");
                    _hotKeyRef = nint.Zero;
                    return false;
                }

                _currentCombo = combo;
                DesktopLog.Write($"[mac] 已注册全局快捷键 combo={combo}（Carbon，免辅助功能权限）");
                return true;
            }
            catch (Exception ex)
            {
                DesktopLog.Write($"[mac] 注册全局快捷键异常: {ex.GetType().Name}: {ex.Message}");
                _hotKeyRef = nint.Zero;
                return false;
            }
        }
    }

    /// <summary>注销当前注册的快捷键。</summary>
    public static void Unregister()
    {
        lock (Gate)
        {
            if (_hotKeyRef != nint.Zero)
            {
                try { UnregisterEventHotKey(_hotKeyRef); } catch { /* 注销失败无所谓：进程退出时系统自己会收 */ }
                _hotKeyRef = nint.Zero;
            }

            if (_handlerRef != nint.Zero)
            {
                try { RemoveEventHandler(_handlerRef); } catch { /* 同上 */ }
                _handlerRef = nint.Zero;
            }

            _handlerProc = null;
            _currentCombo = "";
        }
    }

    private static int OnHotKey(nint handlerCall, nint evt, nint userData)
    {
        try
        {
            var combo = CurrentCombo;
            if (string.IsNullOrEmpty(combo)) return 0;

            // Carbon 回调跑在主线程的事件循环上，界面动作一律 Post 回 UI 线程再做。
            Dispatcher.UIThread.Post(() => Pressed?.Invoke(combo));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[mac] 热键回调异常: {ex.Message}");
        }

        return 0;
    }

    // ===== 组合解析 =====

    /// <summary>把 "Alt+Cmd+D" 这样的组合解析成 (Carbon 键码, Carbon 修饰键掩码)。</summary>
    public static bool TryParse(string combo, out uint keyCode, out uint modifiers)
    {
        keyCode = 0;
        modifiers = 0;
        if (string.IsNullOrWhiteSpace(combo)) return false;

        var parts = combo.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;

        // 注意：kVK_A = 0x00，键码 0 是合法值，不能用 keyCode != 0 判断「有没有找到键」。
        var keyFound = false;

        foreach (var part in parts)
        {
            switch (part.ToLowerInvariant())
            {
                case "cmd":
                case "command":
                case "super":
                case "win":
                    modifiers |= CarbonCommand;
                    continue;
                case "ctrl":
                case "control":
                    modifiers |= CarbonControl;
                    continue;
                case "alt":
                case "option":
                case "opt":
                    modifiers |= CarbonOption;
                    continue;
                case "shift":
                    modifiers |= CarbonShift;
                    continue;
            }

            if (!KeyCodes.TryGetValue(part.ToUpperInvariant(), out keyCode)) return false;
            keyFound = true;
        }

        // 光按修饰键没有意义
        return keyFound && modifiers != 0;
    }

    /// <summary>
    /// Carbon 虚拟键码（kVK_*）表：只覆盖常用键，够设置页的预设组合用。
    /// </summary>
    private static readonly Dictionary<string, uint> KeyCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["A"] = 0x00, ["S"] = 0x01, ["D"] = 0x02, ["F"] = 0x03, ["H"] = 0x04, ["G"] = 0x05,
        ["Z"] = 0x06, ["X"] = 0x07, ["C"] = 0x08, ["V"] = 0x09, ["B"] = 0x0B, ["Q"] = 0x0C,
        ["W"] = 0x0D, ["E"] = 0x0E, ["R"] = 0x0F, ["Y"] = 0x10, ["T"] = 0x11,
        ["1"] = 0x12, ["2"] = 0x13, ["3"] = 0x14, ["4"] = 0x15, ["6"] = 0x16, ["5"] = 0x17,
        ["9"] = 0x19, ["7"] = 0x1A, ["8"] = 0x1C, ["0"] = 0x1D,
        ["O"] = 0x1F, ["U"] = 0x20, ["I"] = 0x22, ["P"] = 0x23, ["L"] = 0x25, ["J"] = 0x26,
        ["K"] = 0x28, ["N"] = 0x2D, ["M"] = 0x2E,
        ["RETURN"] = 0x24, ["ENTER"] = 0x24, ["TAB"] = 0x30, ["SPACE"] = 0x31, ["ESC"] = 0x35, ["ESCAPE"] = 0x35,
        ["LEFT"] = 0x7B, ["RIGHT"] = 0x7C, ["DOWN"] = 0x7D, ["UP"] = 0x7E,
        ["F1"] = 0x7A, ["F2"] = 0x78, ["F3"] = 0x63, ["F4"] = 0x76, ["F5"] = 0x60, ["F6"] = 0x61,
        ["F7"] = 0x62, ["F8"] = 0x64, ["F9"] = 0x65, ["F10"] = 0x6D, ["F11"] = 0x67, ["F12"] = 0x6F
    };
}
