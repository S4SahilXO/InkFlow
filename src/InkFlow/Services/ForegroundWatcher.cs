using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace InkFlow.Services
{
    internal sealed class ForegroundWatcher : IDisposable
    {
        private delegate void WinEvent(IntPtr hook, uint type, IntPtr window, int objectId, int childId, uint thread, uint time);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEvent callback, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
        private readonly Action changed;
        private readonly WinEvent callback;
        private GCHandle callbackRoot;
        private IntPtr hook;
        public ForegroundWatcher(Action changed)
        {
            this.changed = changed; callback = OnForeground; callbackRoot = GCHandle.Alloc(callback);
            // Only app-switch notifications, delivered locally; ignore our own windows to avoid feedback.
            hook = SetWinEventHook(3, 3, IntPtr.Zero, callback, 0, 0, 2);
            if (hook == IntPtr.Zero)
            {
                int error = Marshal.GetLastWin32Error(); callbackRoot.Free();
                throw new Win32Exception(error, "Windows could not enable toolbar app-switch recovery.");
            }
        }
        private void OnForeground(IntPtr source, uint type, IntPtr window, int objectId, int childId, uint thread, uint time)
        {
            if (hook != IntPtr.Zero && type == 3 && window != IntPtr.Zero) changed();
        }
        public void Dispose()
        {
            if (hook == IntPtr.Zero) return;
            UnhookWinEvent(hook); hook = IntPtr.Zero;
            if (callbackRoot.IsAllocated) callbackRoot.Free();
        }
    }
}
