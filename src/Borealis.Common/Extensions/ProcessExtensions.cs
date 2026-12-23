using Borealis.Common.Helpers.Pinvoke;
using Borealis.Models.Enums;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace Borealis.Common.Extensions
{
    public static class ProcessExtensions
    {
        /// <summary>
        /// Function to search for window of spawned program.
        /// </summary>
        public static async Task<IntPtr> WaitForProcesWindow(this Process proc, int timeOut, CancellationToken ct, bool nativeSearch = false)
        {
            if (proc == null)
                return IntPtr.Zero;

            var sw = Stopwatch.StartNew();
            await WaitForInputIdleBounded(proc, timeOut, sw, ct);

            IntPtr wHWND = IntPtr.Zero;
            //Find process window.
            while (sw.ElapsedMilliseconds < timeOut && !proc.HasExited)
            {
                ct.ThrowIfCancellationRequested();
                if (!IntPtr.Equals((wHWND = GetProcessWindow(proc, nativeSearch)), IntPtr.Zero))
                    break;
                await Task.Delay(10, ct);
            }
            return wHWND;
        }

        public static async Task<IntPtr> WaitForProcessOrGameWindow(this Process proc, WallpaperType type, int timeOut, CancellationToken ct, bool nativeSearch = false)
        {
            if (proc == null)
            {
                return IntPtr.Zero;
            }

            var sw = Stopwatch.StartNew();
            await WaitForInputIdleBounded(proc, timeOut, sw, ct);

            IntPtr wHWND = IntPtr.Zero;
            if (type == WallpaperType.godot)
            {
                while (sw.ElapsedMilliseconds < timeOut && !proc.HasExited)
                {
                    ct.ThrowIfCancellationRequested();
                    wHWND = FindWindowByProcessIdAndClass(proc.Id, "Engine");
                    if (IntPtr.Equals(wHWND, IntPtr.Zero))
                        wHWND = proc.GetProcessWindow(nativeSearch);
                    if (!IntPtr.Equals(wHWND, IntPtr.Zero))
                        break;
                    await Task.Delay(10, ct);
                }
                return wHWND;
            }

            //Find process window.
            while (sw.ElapsedMilliseconds < timeOut && !proc.HasExited)
            {
                ct.ThrowIfCancellationRequested();
                if (!IntPtr.Equals((wHWND = proc.GetProcessWindow(nativeSearch)), IntPtr.Zero))
                    break;
                await Task.Delay(10, ct);
            }

            if (IntPtr.Equals(wHWND, IntPtr.Zero))
                return IntPtr.Zero;

            //Player settings dialog of Unity (if exists.)
            IntPtr cHWND = NativeMethods.FindWindowEx(wHWND, IntPtr.Zero, "Button", "Play!");
            if (!IntPtr.Equals(cHWND, IntPtr.Zero))
            {
                //Simulate Play! button click. (Unity config window)
                NativeMethods.SendMessage(cHWND, NativeMethods.BM_CLICK, IntPtr.Zero, IntPtr.Zero);
                //Refreshing..
                wHWND = IntPtr.Zero;
                var playSw = Stopwatch.StartNew();
                await Task.Delay(10, ct);

                //Search for Unity main Window.
                while (playSw.ElapsedMilliseconds < timeOut && !proc.HasExited)
                {
                    ct.ThrowIfCancellationRequested();
                    if (!IntPtr.Equals((wHWND = proc.GetProcessWindow(nativeSearch)), IntPtr.Zero))
                    {
                        break;
                    }
                    await Task.Delay(10, ct);
                }
            }
            return wHWND;
        }

        private static async Task WaitForInputIdleBounded(Process proc, int timeOut, Stopwatch sw, CancellationToken ct)
        {
            try
            {
                proc.Refresh();
                while (sw.ElapsedMilliseconds < timeOut && !proc.HasExited)
                {
                    ct.ThrowIfCancellationRequested();
                    if (proc.WaitForInputIdle(100))
                        break;
                    await Task.Delay(10, ct);
                }
            }
            catch (InvalidOperationException)
            {
                // Process has no graphical interface or has already exited.
            }
        }

        /// <summary>
        /// Retrieve window handle of process.
        /// </summary>
        /// <param name="proc">Process to search for.</param>
        /// <param name="nativeSearch">Use win32 method to find window.</param>
        /// <returns></returns>
        public static IntPtr GetProcessWindow(this Process proc, bool nativeSearch = false)
        {
            if (proc == null)
                return IntPtr.Zero;

            if (nativeSearch)
            {
                return FindWindowByProcessId(proc.Id);
            }
            else
            {
                proc.Refresh();
                //Issue(.net core) MainWindowHandle zero: https://github.com/dotnet/runtime/issues/32690
                return proc.MainWindowHandle;
            }
        }

        private static IntPtr FindWindowByProcessId(int pid)
        {
            IntPtr HWND = IntPtr.Zero;
            NativeMethods.EnumWindows(new NativeMethods.EnumWindowsProc((tophandle, topparamhandle) =>
            {
                _ = NativeMethods.GetWindowThreadProcessId(tophandle, out int cur_pid);
                if (cur_pid == pid)
                {
                    if (NativeMethods.IsWindowVisible(tophandle))
                    {
                        HWND = tophandle;
                        return false;
                    }
                }

                return true;
            }), IntPtr.Zero);

            return HWND;
        }

        private static IntPtr FindWindowByProcessIdAndClass(int pid, string className)
        {
            IntPtr HWND = IntPtr.Zero;
            NativeMethods.EnumWindows(new NativeMethods.EnumWindowsProc((tophandle, topparamhandle) =>
            {
                _ = NativeMethods.GetWindowThreadProcessId(tophandle, out int cur_pid);
                if (cur_pid == pid && NativeMethods.IsWindowVisible(tophandle))
                {
                    var sb = new System.Text.StringBuilder(256);
                    if (NativeMethods.GetClassName(tophandle, sb, sb.Capacity) > 0 &&
                        string.Equals(sb.ToString(), className, StringComparison.Ordinal))
                    {
                        HWND = tophandle;
                        return false;
                    }
                }

                return true;
            }), IntPtr.Zero);

            return HWND;
        }
    }
}
