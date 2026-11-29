using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace InkFlow.Services
{
    internal static class Native
    {
        [DllImport("user32.dll", SetLastError = true)] internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
        [DllImport("user32.dll", SetLastError = true)] internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        private delegate bool EnumWindow(IntPtr hwnd, IntPtr data);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool EnumThreadWindows(uint thread, EnumWindow callback, IntPtr data);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [StructLayout(LayoutKind.Sequential)] internal struct RECT { public int Left, Top, Right, Bottom; }
        internal static System.Drawing.Rectangle Bounds(Window window)
        {
            RECT r; GetWindowRect(new WindowInteropHelper(window).Handle, out r);
            return System.Drawing.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        }
        internal static Point HitTestPoint(IntPtr packed)
        {
            long value = packed.ToInt64();
            return new Point(unchecked((short)value), unchecked((short)(value >> 16)));
        }
        internal static List<Rect> VisibleUiBounds(IntPtr toolbar, ISet<IntPtr> overlays)
        {
            var regions = new List<Rect>(); uint process;
            uint thread = GetWindowThreadProcessId(toolbar, out process);
            if (thread == 0) return regions;
            // Enumerate only our UI thread: native popups and tooltips have their own HWNDs.
            if (!EnumThreadWindows(thread, (handle, data) =>
            {
                RECT bounds;
                if (handle != toolbar && !overlays.Contains(handle) && IsWindowVisible(handle) && GetWindowRect(handle, out bounds) && bounds.Right > bounds.Left && bounds.Bottom > bounds.Top)
                    regions.Add(new Rect(bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top));
                return true;
            }, IntPtr.Zero)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "Could not inspect InkFlow's floating controls.");
            return regions;
        }
        internal static bool OverlayStyle(Window window, bool passThrough)
        {
            IntPtr handle = new WindowInteropHelper(window).Handle;
            long styles = GetWindowLongPtr(handle, -20).ToInt64() | 0x80 | 0x08000000;
            styles = passThrough ? styles | 0x20 : styles & ~0x20;
            SetWindowLongPtr(handle, -20, new IntPtr(styles));
            bool placed = SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x20);
            return placed && (GetWindowLongPtr(handle, -20).ToInt64() & (0x20 | 0x80 | 0x08000000)) == (styles & (0x20 | 0x80 | 0x08000000));
        }
    }
}
