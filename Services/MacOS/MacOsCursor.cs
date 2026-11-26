// Copyright (C) 2026 Feiyu
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Runtime.InteropServices;
using Avalonia;

namespace MiHomeHub.Services.MacOS;

/// <summary>
/// macOS 全局光标位置（物理像素，左上角原点，与 Avalonia 的 PixelPoint 同坐标系）。
///
/// Windows 版走 user32.GetCursorPos，直接给物理像素。
/// macOS 没有等价 API：CoreGraphics 的 CGEventGetLocation 给的是「点」且以主屏左上角为原点，
/// 因此这里再按所在显示器的 backing scale 换算成物理像素（多屏异缩放也能对上）。
/// </summary>
internal static class MacOsCursor
{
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

    private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

    [DllImport(CoreGraphics)]
    private static extern nint CGEventCreate(nint source);

    [DllImport(CoreGraphics)]
    private static extern void CGEventRelease(nint evt);

    [DllImport(CoreGraphics)]
    private static extern CGPoint CGEventGetLocation(nint evt);

    [DllImport(CoreGraphics)]
    private static extern void CGGetDisplaysWithPoint(CGPoint point, uint maxDisplays, [Out] uint[] displays, out uint matchingDisplayCount);

    [DllImport(CoreGraphics)]
    private static extern uint CGMainDisplayID();

    [DllImport(CoreGraphics)]
    private static extern uint CGDisplayPixelsWide(uint display);

    [DllImport(CoreGraphics)]
    private static extern CGRect CGDisplayBounds(uint display);

    /// <summary>取当前光标位置（物理像素）；取不到返回 false。</summary>
    public static bool TryGet(out PixelPoint point)
    {
        point = default;
        try
        {
            var evt = CGEventCreate(IntPtr.Zero);
            if (evt == IntPtr.Zero) return false;
            try
            {
                var location = CGEventGetLocation(evt);
                var scale = ScaleAt(location);
                point = new PixelPoint(
                    (int)Math.Round(location.X * scale),
                    (int)Math.Round(location.Y * scale));
                return true;
            }
            finally
            {
                CGEventRelease(evt);
            }
        }
        catch
        {
            return false;
        }
    }

    /// <summary>该点所在显示器的缩放比（Retina 为 2）；找不到就用主屏。</summary>
    private static double ScaleAt(CGPoint point)
    {
        var displays = new uint[1];
        CGGetDisplaysWithPoint(point, 1, displays, out var count);
        var display = count > 0 ? displays[0] : CGMainDisplayID();
        if (display == 0) return 1;

        var pixels = CGDisplayPixelsWide(display);
        var bounds = CGDisplayBounds(display);
        if (bounds.Width <= 0 || pixels == 0) return 1;
        return pixels / bounds.Width;
    }
}
