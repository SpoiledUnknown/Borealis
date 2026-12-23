using Borealis.Common.Helpers;
using Borealis.Common.Helpers.Pinvoke;
using Borealis.Models;
using Borealis.Models.Enums;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;

namespace Borealis.Core.Blur
{
    /// <summary>
    /// Click-through pure Win32 child overlay positioned above wallpaper windows and below desktop icons (SHELLDLL_DefView).
    /// Uses RegisterClassEx + CreateWindowEx (not WPF HwndSource, which strips WS_EX_LAYERED) so WS_EX_LAYERED +
    /// SetLayeredWindowAttributes work reliably on Windows 10 and Windows 11 raised desktops.
    /// Captures the underlying wallpaper window directly (ignoring foreground windows), applies a real 3-pass Gaussian blur,
    /// and composites smoothly via LWA_ALPHA.
    /// </summary>
    internal sealed class WallpaperBlurOverlay : IDisposable
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

        private const string WindowClassName = "BorealisBlurOverlayClass";
        private const int WM_PAINT = 0x000F;
        private const int WM_ERASEBKGND = 0x0014;
        private const int LWA_ALPHA = 0x02;
        private const uint WS_POPUP = 0x80000000;
        private const uint PW_RENDERFULLCONTENT = 0x00000002;
        private const int HALFTONE = 4;
        private const int SRCCOPY = 0x00CC0020;
        private const int BLACK_BRUSH = 4;
        private const int DownscaleWidth = 480;

        // Static class registration & pinned WndProc delegate (prevents GC collection).
        private static readonly object ClassLock = new();
        private static readonly WndProcDelegate PinnedWndProc = StaticWndProc;
        private static readonly Dictionary<IntPtr, WallpaperBlurOverlay> Instances = new();
        private static bool classRegistered;

        private IntPtr hwnd;
        private IntPtr parentHwnd;
        private int width;
        private int height;
        private bool disposed;
        private bool isVisible;
        private byte appliedAlpha = 255;

        // Cached blurred frame rendered as a GDI HBITMAP for fast StretchBlt in WM_PAINT.
        private readonly object frameLock = new();
        private IntPtr currentHBitmap;
        private int currentBmpWidth;
        private int currentBmpHeight;
        private bool hasBlurredFrame;
        private bool isCapturing;
        private int lastStyleKey;
        private WallpaperBlurStyle lastStyle = WallpaperBlurStyle.acrylic;
        private int lastStrengthPercent = 60;
        private int lastDimPercent = 25;
        private string lastCaptureMode;
        private string lastFallbackThumbPath;
        private Bitmap cachedFallbackThumb;

        public DisplayMonitor Display { get; private set; }
        public IntPtr Handle => hwnd;
        public double CurrentIntensity { get; private set; }
        public double TargetIntensity { get; private set; }
        public bool IsBlurred => TargetIntensity > 0.001;
        public bool IsAnimating => isAnimating;

        // Animation state
        private double startIntensity;
        private DateTime animStartUtc;
        private int animDurationMs;
        private bool isAnimating;

        public WallpaperBlurOverlay(DisplayMonitor display)
        {
            Display = display;
            width = Math.Max(1, display.Bounds.Width);
            height = Math.Max(1, display.Bounds.Height);
            EnsureWindowClassRegistered();
        }

        private static void EnsureWindowClassRegistered()
        {
            lock (ClassLock)
            {
                if (classRegistered)
                    return;

                var wc = new WNDCLASSEX
                {
                    cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                    lpfnWndProc = Marshal.GetFunctionPointerForDelegate(PinnedWndProc),
                    hInstance = GetModuleHandle(null),
                    lpszClassName = WindowClassName,
                    hbrBackground = GetStockObject(BLACK_BRUSH),
                };

                ushort atom = RegisterClassEx(ref wc);
                if (atom == 0)
                {
                    int err = Marshal.GetLastWin32Error();
                    // 1410 = ERROR_CLASS_ALREADY_EXISTS
                    if (err != 1410)
                        Logger.Error($"BlurOverlay: RegisterClassEx failed err={err}");
                }
                classRegistered = true;
            }
        }

        public void AttachToDesktop(
            DisplayMonitor display,
            IntPtr progman,
            IntPtr workerW,
            IntPtr shellDllDefView,
            bool isRaisedDesktopWithLayeredShellView,
            bool isWorkerWParent)
        {
            if (disposed)
                return;

            Display = display;
            var bounds = display.Bounds;
            width = Math.Max(1, bounds.Width);
            height = Math.Max(1, bounds.Height);

            IntPtr desiredParent;
            int x, y;
            int insertAfter;

            if (isRaisedDesktopWithLayeredShellView && !isWorkerWParent && progman != IntPtr.Zero)
            {
                desiredParent = progman;
                NativeMethods.GetWindowRect(progman, out var progmanRect);
                x = bounds.X - progmanRect.Left;
                y = bounds.Y - progmanRect.Top;
                insertAfter = shellDllDefView != IntPtr.Zero ? (int)shellDllDefView : (int)NativeMethods.HWNDInsertAfter.HWND_TOP;
            }
            else if (workerW != IntPtr.Zero)
            {
                desiredParent = workerW;
                NativeMethods.GetWindowRect(workerW, out var workerRect);
                x = bounds.X - workerRect.Left;
                y = bounds.Y - workerRect.Top;
                insertAfter = (int)NativeMethods.HWNDInsertAfter.HWND_TOP;
            }
            else
            {
                Logger.Warn($"BlurOverlay[{display.Index}]: No desktop parent handle available.");
                return;
            }

            if (hwnd == IntPtr.Zero || parentHwnd != desiredParent)
            {
                DestroyWin32Window();
                parentHwnd = desiredParent;

                uint exStyle = NativeMethods.WindowStyles.WS_EX_LAYERED
                             | NativeMethods.WindowStyles.WS_EX_TRANSPARENT
                             | NativeMethods.WindowStyles.WS_EX_NOACTIVATE
                             | NativeMethods.WindowStyles.WS_EX_TOOLWINDOW;

                // Create as top-level WS_POPUP with pure Win32 CreateWindowEx so WS_EX_LAYERED & LWA_ALPHA stick.
                hwnd = CreateWindowEx(
                    exStyle,
                    WindowClassName,
                    $"BorealisBlurOverlay_{display.Index}",
                    WS_POPUP,
                    -32000,
                    -32000,
                    10,
                    10,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    GetModuleHandle(null),
                    IntPtr.Zero);

                if (hwnd == IntPtr.Zero)
                {
                    Logger.Error($"BlurOverlay[{display.Index}]: CreateWindowEx failed err={Marshal.GetLastWin32Error()}");
                    return;
                }

                Instances[hwnd] = this;

                bool lwaOk = NativeMethods.SetLayeredWindowAttributes(hwnd, 0, 0, LWA_ALPHA);
                int lwaErr = lwaOk ? 0 : Marshal.GetLastWin32Error();
                appliedAlpha = 0;

                // Switch to WS_CHILD and attach to desktop parent (same order as WinDesktopCore.TryAttachToDesktop).
                long style = NativeMethods.GetWindowLongPtr(hwnd, (int)NativeMethods.GWL.GWL_STYLE).ToInt64();
                style &= ~(long)WS_POPUP;
                style |= NativeMethods.WindowStyles.WS_CHILD | NativeMethods.WindowStyles.WS_CLIPSIBLINGS;
                NativeMethods.SetWindowLongPtr(new HandleRef(null, hwnd), (int)NativeMethods.GWL.GWL_STYLE, (IntPtr)style);
                bool parentOk = WindowUtil.TrySetParent(hwnd, desiredParent);

                long finalEx = NativeMethods.GetWindowLongPtr(hwnd, (int)NativeMethods.GWL.GWL_EXSTYLE).ToInt64();
                isVisible = false;
                Logger.Info($"BlurOverlay[{display.Index}]: Created hwnd={hwnd} parent={desiredParent} parentOk={parentOk} lwaOk={lwaOk} lwaErr={lwaErr} ex=0x{finalEx:X} rect=({x},{y},{width}x{height})");
            }

            var flags = (int)(NativeMethods.SetWindowPosFlags.SWP_NOACTIVATE |
                (isVisible ? NativeMethods.SetWindowPosFlags.SWP_SHOWWINDOW : NativeMethods.SetWindowPosFlags.SWP_HIDEWINDOW));
            NativeMethods.SetWindowPos(hwnd, insertAfter, x, y, width, height, flags);
        }

        public void EnsureZOrder(IntPtr shellDllDefView, bool isRaisedDesktopWithLayeredShellView, bool isWorkerWParent)
        {
            if (disposed || hwnd == IntPtr.Zero)
                return;

            var flags = (int)(NativeMethods.SetWindowPosFlags.SWP_NOMOVE |
                NativeMethods.SetWindowPosFlags.SWP_NOSIZE |
                NativeMethods.SetWindowPosFlags.SWP_NOACTIVATE);

            int insertAfter = (isRaisedDesktopWithLayeredShellView && !isWorkerWParent && shellDllDefView != IntPtr.Zero)
                ? (int)shellDllDefView
                : (int)NativeMethods.HWNDInsertAfter.HWND_TOP;

            NativeMethods.SetWindowPos(hwnd, insertAfter, 0, 0, 0, 0, flags);
        }

        public void SetTarget(
            bool shouldBlur,
            bool useFade,
            int fadeDurationMs,
            WallpaperBlurStyle style,
            int strengthPercent,
            int dimPercent,
            IntPtr wallpaperHwnd,
            Rectangle? cropRect,
            string fallbackThumbnailPath,
            Action onReadyToPause = null)
        {
            if (disposed || hwnd == IntPtr.Zero)
                return;

            double target = shouldBlur ? 1.0 : 0.0;
            lastStyle = style;
            lastStrengthPercent = strengthPercent;
            lastDimPercent = dimPercent;
            int styleKey = HashCode.Combine((int)style, strengthPercent, dimPercent, wallpaperHwnd, fallbackThumbnailPath ?? string.Empty);
            bool styleChanged = styleKey != lastStyleKey;
            lastStyleKey = styleKey;

            if (shouldBlur)
            {
                if (style == WallpaperBlurStyle.dim)
                {
                    ClearFrame();
                    InvalidateRect(hwnd, IntPtr.Zero, false);
                    onReadyToPause?.Invoke();
                }
                else
                {
                    bool needsCapture = styleChanged || !hasBlurredFrame;
                    if (needsCapture)
                    {
                        RequestFrameCapture(wallpaperHwnd, cropRect, fallbackThumbnailPath, style, strengthPercent, dimPercent, onReadyToPause);
                    }
                    else
                    {
                        onReadyToPause?.Invoke();
                    }
                }
            }

            if (!useFade || fadeDurationMs <= 0)
            {
                TargetIntensity = target;
                CurrentIntensity = target;
                isAnimating = false;
                RenderCurrentAlpha(strengthPercent, dimPercent, style);
                return;
            }

            if (Math.Abs(TargetIntensity - target) > 0.001 || (!isAnimating && Math.Abs(CurrentIntensity - target) > 0.001))
            {
                TargetIntensity = target;
                startIntensity = CurrentIntensity;
                animStartUtc = DateTime.UtcNow;
                animDurationMs = Math.Clamp(fadeDurationMs, 50, 5000);
                isAnimating = true;
            }
            else if (!isAnimating)
            {
                RenderCurrentAlpha(strengthPercent, dimPercent, style);
            }
        }

        public bool TickAnimation(WallpaperBlurEasing easing, WallpaperBlurStyle style, int strengthPercent, int dimPercent)
        {
            if (disposed || hwnd == IntPtr.Zero || !isAnimating)
                return false;

            double elapsed = (DateTime.UtcNow - animStartUtc).TotalMilliseconds;
            double t = Math.Clamp(elapsed / Math.Max(1, animDurationMs), 0.0, 1.0);
            double eased = ApplyEasing(t, easing);

            CurrentIntensity = startIntensity + (TargetIntensity - startIntensity) * eased;
            if (t >= 1.0)
            {
                CurrentIntensity = TargetIntensity;
                isAnimating = false;
            }

            RenderCurrentAlpha(strengthPercent, dimPercent, style);
            return isAnimating;
        }

        private void RequestFrameCapture(
            IntPtr wallpaperHwnd,
            Rectangle? cropRect,
            string fallbackThumbnailPath,
            WallpaperBlurStyle style,
            int strengthPercent,
            int dimPercent,
            Action onReadyToPause)
        {
            if (isCapturing || disposed)
                return;

            isCapturing = true;
            int targetW = DownscaleWidth;
            int targetH = Math.Max(1, (int)Math.Round(targetW * (height / (double)Math.Max(1, width))));

            Task.Run(() =>
            {
                Bitmap processed = null;
                string mode = "none";
                try
                {
                    Bitmap source = null;

                    // 1. Capture live wallpaper HWND directly (ignores foreground windows above desktop).
                    if (wallpaperHwnd != IntPtr.Zero && NativeMethods.IsWindow(wallpaperHwnd))
                    {
                        source = CaptureWindowDownscaled(wallpaperHwnd, cropRect, targetW, targetH);
                        if (source != null && !IsNearlyBlack(source))
                            mode = "live";
                    }

                    // 2. If live capture unavailable or all-black (e.g. exclusive D3D / DRM), fall back to thumbnail.
                    if (mode != "live")
                    {
                        source?.Dispose();
                        source = LoadFallbackThumbnail(fallbackThumbnailPath, targetW, targetH);
                        if (source != null)
                            mode = "thumbnail";
                    }

                    if (source != null)
                    {
                        ApplyBlurAndTint(source, style, strengthPercent, dimPercent);
                        processed = source;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Debug($"BlurOverlay[{Display.Index}]: Capture failed: {ex.Message}");
                }
                finally
                {
                    isCapturing = false;
                }

                if (mode != lastCaptureMode)
                {
                    lastCaptureMode = mode;
                    Logger.Info($"BlurOverlay[{Display.Index}]: captureMode={mode} wallpaperHwnd={wallpaperHwnd}");
                }

                if (disposed || processed == null)
                {
                    processed?.Dispose();
                    if (!disposed)
                        Application.Current?.Dispatcher?.BeginInvoke(() => onReadyToPause?.Invoke());
                    return;
                }

                IntPtr newHBitmap;
                int bmpW = processed.Width;
                int bmpH = processed.Height;
                try
                {
                    newHBitmap = processed.GetHbitmap();
                }
                catch
                {
                    processed.Dispose();
                    return;
                }
                processed.Dispose();

                var disp = Application.Current?.Dispatcher;
                if (disp == null || disposed)
                {
                    DeleteObject(newHBitmap);
                    return;
                }

                disp.BeginInvoke(() =>
                {
                    if (disposed || hwnd == IntPtr.Zero)
                    {
                        DeleteObject(newHBitmap);
                        return;
                    }

                    lock (frameLock)
                    {
                        if (currentHBitmap != IntPtr.Zero)
                            DeleteObject(currentHBitmap);
                        currentHBitmap = newHBitmap;
                        currentBmpWidth = bmpW;
                        currentBmpHeight = bmpH;
                        hasBlurredFrame = true;
                    }

                    if (!isAnimating && TargetIntensity > 0.001)
                        RenderCurrentAlpha(lastStrengthPercent, lastDimPercent, lastStyle);

                    InvalidateRect(hwnd, IntPtr.Zero, false);
                    onReadyToPause?.Invoke();
                });
            });
        }

        private static Bitmap CaptureWindowDownscaled(IntPtr targetHwnd, Rectangle? cropRect, int dstW, int dstH)
        {
            if (NativeMethods.GetWindowRect(targetHwnd, out var rect) == 0)
                return null;

            int srcW = rect.Right - rect.Left;
            int srcH = rect.Bottom - rect.Top;
            if (srcW <= 1 || srcH <= 1)
                return null;

            using var fullBmp = new Bitmap(srcW, srcH, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(fullBmp))
            {
                IntPtr hdc = g.GetHdc();
                bool ok;
                try
                {
                    ok = PrintWindow(targetHwnd, hdc, PW_RENDERFULLCONTENT);
                }
                finally
                {
                    g.ReleaseHdc(hdc);
                }

                if (!ok)
                    return null;
            }

            Rectangle srcRect = cropRect.HasValue
                ? Rectangle.Intersect(cropRect.Value, new Rectangle(0, 0, srcW, srcH))
                : new Rectangle(0, 0, srcW, srcH);

            if (srcRect.Width <= 1 || srcRect.Height <= 1)
                srcRect = new Rectangle(0, 0, srcW, srcH);

            var small = new Bitmap(dstW, dstH, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(small))
            {
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(fullBmp, new Rectangle(0, 0, dstW, dstH), srcRect, GraphicsUnit.Pixel);
            }
            return small;
        }

        private Bitmap LoadFallbackThumbnail(string path, int dstW, int dstH)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return null;

            try
            {
                if (!string.Equals(lastFallbackThumbPath, path, StringComparison.OrdinalIgnoreCase) || cachedFallbackThumb == null)
                {
                    cachedFallbackThumb?.Dispose();
                    using var stream = File.OpenRead(path);
                    using var img = Image.FromStream(stream);
                    var resized = new Bitmap(dstW, dstH, PixelFormat.Format32bppPArgb);
                    using (var g = Graphics.FromImage(resized))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        g.DrawImage(img, 0, 0, dstW, dstH);
                    }
                    cachedFallbackThumb = resized;
                    lastFallbackThumbPath = path;
                }

                return (Bitmap)cachedFallbackThumb.Clone();
            }
            catch
            {
                return null;
            }
        }

        private static bool IsNearlyBlack(Bitmap bmp)
        {
            var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                int bytes = Math.Abs(data.Stride) * bmp.Height;
                var buf = new byte[bytes];
                Marshal.Copy(data.Scan0, buf, 0, bytes);

                int stride = data.Stride;
                long sum = 0;
                int samples = 0;
                for (int y = 0; y < bmp.Height; y += 8)
                {
                    int row = y * stride;
                    for (int x = 0; x < bmp.Width; x += 8)
                    {
                        int i = row + x * 4;
                        sum += buf[i] + buf[i + 1] + buf[i + 2];
                        samples++;
                    }
                }
                return samples > 0 && (sum / (double)samples) < 3.0;
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }

        private static void ApplyBlurAndTint(Bitmap bmp, WallpaperBlurStyle style, int strengthPercent, int dimPercent)
        {
            int w = bmp.Width;
            int h = bmp.Height;
            int radius = strengthPercent <= 0
                ? 0
                : Math.Clamp((int)Math.Round(Math.Pow(Math.Clamp(strengthPercent, 0, 100) / 100.0, 1.45) * 28.0), 1, 28);
            double dimFraction = Math.Clamp(dimPercent, 0, 100) / 100.0 * 0.92;

            var rect = new Rectangle(0, 0, w, h);
            var data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            try
            {
                int stride = Math.Abs(data.Stride);
                int bytes = stride * h;
                var src = new byte[bytes];
                var tmp = new byte[bytes];
                Marshal.Copy(data.Scan0, src, 0, bytes);

                // 3-pass separable box blur approximates a smooth Gaussian kernel very closely.
                if (radius > 0)
                {
                    for (int pass = 0; pass < 3; pass++)
                    {
                        BoxBlurHorizontal(src, tmp, w, h, stride, radius);
                        BoxBlurVertical(tmp, src, w, h, stride, radius);
                    }
                }

                if (style == WallpaperBlurStyle.acrylic)
                {
                    // Frosted acrylic: dim controls darkness (0 = bright frosted glass, 100 = deep dark frost) + subtle grain.
                    int tintB = 18, tintG = 16, tintR = 16;
                    double inv = 1.0 - dimFraction;
                    var rng = new Random(1337);
                    for (int y = 0; y < h; y++)
                    {
                        int row = y * stride;
                        for (int x = 0; x < w; x++)
                        {
                            int i = row + x * 4;
                            int noise = rng.Next(-3, 4);
                            src[i] = (byte)Math.Clamp((int)(src[i] * inv + tintB * dimFraction + noise), 0, 255);
                            src[i + 1] = (byte)Math.Clamp((int)(src[i + 1] * inv + tintG * dimFraction + noise), 0, 255);
                            src[i + 2] = (byte)Math.Clamp((int)(src[i + 2] * inv + tintR * dimFraction + noise), 0, 255);
                            src[i + 3] = 255;
                        }
                    }
                }
                else if (dimFraction > 0.001)
                {
                    double dimFactor = 1.0 - dimFraction;
                    for (int y = 0; y < h; y++)
                    {
                        int row = y * stride;
                        for (int x = 0; x < w; x++)
                        {
                            int i = row + x * 4;
                            src[i] = (byte)(src[i] * dimFactor);
                            src[i + 1] = (byte)(src[i + 1] * dimFactor);
                            src[i + 2] = (byte)(src[i + 2] * dimFactor);
                            src[i + 3] = 255;
                        }
                    }
                }

                Marshal.Copy(src, 0, data.Scan0, bytes);
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }

        private static void BoxBlurHorizontal(byte[] src, byte[] dst, int w, int h, int stride, int r)
        {
            double iarr = 1.0 / (r + r + 1);
            for (int y = 0; y < h; y++)
            {
                int row = y * stride;
                int bSum = src[row] * (r + 1);
                int gSum = src[row + 1] * (r + 1);
                int rSum = src[row + 2] * (r + 1);

                for (int x = 1; x <= r; x++)
                {
                    int idx = row + Math.Min(x, w - 1) * 4;
                    bSum += src[idx];
                    gSum += src[idx + 1];
                    rSum += src[idx + 2];
                }

                for (int x = 0; x < w; x++)
                {
                    int outIdx = row + x * 4;
                    dst[outIdx] = (byte)(bSum * iarr);
                    dst[outIdx + 1] = (byte)(gSum * iarr);
                    dst[outIdx + 2] = (byte)(rSum * iarr);
                    dst[outIdx + 3] = 255;

                    int addIdx = row + Math.Min(x + r + 1, w - 1) * 4;
                    int remIdx = row + Math.Max(x - r, 0) * 4;
                    bSum += src[addIdx] - src[remIdx];
                    gSum += src[addIdx + 1] - src[remIdx + 1];
                    rSum += src[addIdx + 2] - src[remIdx + 2];
                }
            }
        }

        private static void BoxBlurVertical(byte[] src, byte[] dst, int w, int h, int stride, int r)
        {
            double iarr = 1.0 / (r + r + 1);
            for (int x = 0; x < w; x++)
            {
                int col = x * 4;
                int bSum = src[col] * (r + 1);
                int gSum = src[col + 1] * (r + 1);
                int rSum = src[col + 2] * (r + 1);

                for (int y = 1; y <= r; y++)
                {
                    int idx = Math.Min(y, h - 1) * stride + col;
                    bSum += src[idx];
                    gSum += src[idx + 1];
                    rSum += src[idx + 2];
                }

                for (int y = 0; y < h; y++)
                {
                    int outIdx = y * stride + col;
                    dst[outIdx] = (byte)(bSum * iarr);
                    dst[outIdx + 1] = (byte)(gSum * iarr);
                    dst[outIdx + 2] = (byte)(rSum * iarr);
                    dst[outIdx + 3] = 255;

                    int addIdx = Math.Min(y + r + 1, h - 1) * stride + col;
                    int remIdx = Math.Max(y - r, 0) * stride + col;
                    bSum += src[addIdx] - src[remIdx];
                    gSum += src[addIdx + 1] - src[remIdx + 1];
                    rSum += src[addIdx + 2] - src[remIdx + 2];
                }
            }
        }

        private void ClearFrame()
        {
            lock (frameLock)
            {
                if (currentHBitmap != IntPtr.Zero)
                {
                    DeleteObject(currentHBitmap);
                    currentHBitmap = IntPtr.Zero;
                }
                hasBlurredFrame = false;
            }
        }

        private void RenderCurrentAlpha(int strengthPercent, int dimPercent, WallpaperBlurStyle style)
        {
            double maxAlphaFraction;
            if (style == WallpaperBlurStyle.dim || !hasBlurredFrame)
            {
                maxAlphaFraction = Math.Clamp(dimPercent, 0, 100) / 100.0 * 0.92;
            }
            else
            {
                maxAlphaFraction = 1.0;
            }

            byte alpha = (byte)Math.Clamp((int)Math.Round(CurrentIntensity * maxAlphaFraction * 255.0), 0, 255);
            SetAlpha(alpha);

            if (alpha == 0 && isVisible)
            {
                NativeMethods.ShowWindow(hwnd, (int)NativeMethods.SHOWWINDOW.SW_HIDE);
                isVisible = false;
            }
            else if (alpha > 0 && !isVisible)
            {
                NativeMethods.ShowWindow(hwnd, (int)NativeMethods.SHOWWINDOW.SW_SHOWNOACTIVATE);
                InvalidateRect(hwnd, IntPtr.Zero, false);
                isVisible = true;
            }
        }

        private void SetAlpha(byte alpha, bool force = false)
        {
            if (!force && appliedAlpha == alpha)
                return;

            appliedAlpha = alpha;
            if (!NativeMethods.SetLayeredWindowAttributes(hwnd, 0, alpha, LWA_ALPHA))
                Logger.Warn($"BlurOverlay[{Display.Index}]: SetLayeredWindowAttributes({alpha}) failed err={Marshal.GetLastWin32Error()}");
        }

        private static IntPtr StaticWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_ERASEBKGND)
                return new IntPtr(1);

            if (msg == WM_PAINT && Instances.TryGetValue(hWnd, out var instance))
            {
                instance.OnPaint(hWnd);
                return IntPtr.Zero;
            }

            return DefWindowProc(hWnd, msg, wParam, lParam);
        }

        private void OnPaint(IntPtr hWnd)
        {
            IntPtr hdc = BeginPaint(hWnd, out var ps);
            try
            {
                NativeMethods.GetClientRect(hWnd, out var clientRect);
                int dstW = Math.Max(1, clientRect.Right - clientRect.Left);
                int dstH = Math.Max(1, clientRect.Bottom - clientRect.Top);

                lock (frameLock)
                {
                    if (currentHBitmap != IntPtr.Zero && currentBmpWidth > 0 && currentBmpHeight > 0)
                    {
                        IntPtr memDc = CreateCompatibleDC(hdc);
                        IntPtr oldBmp = SelectObject(memDc, currentHBitmap);
                        try
                        {
                            SetStretchBltMode(hdc, HALFTONE);
                            SetBrushOrgEx(hdc, 0, 0, IntPtr.Zero);
                            StretchBlt(hdc, 0, 0, dstW, dstH, memDc, 0, 0, currentBmpWidth, currentBmpHeight, SRCCOPY);
                        }
                        finally
                        {
                            SelectObject(memDc, oldBmp);
                            DeleteDC(memDc);
                        }
                    }
                    else
                    {
                        FillRect(hdc, ref clientRect, GetStockObject(BLACK_BRUSH));
                    }
                }
            }
            finally
            {
                EndPaint(hWnd, ref ps);
            }
        }

        private static double ApplyEasing(double t, WallpaperBlurEasing easing)
        {
            return easing switch
            {
                WallpaperBlurEasing.linear => t,
                WallpaperBlurEasing.easeOut => 1.0 - Math.Pow(1.0 - t, 2.0),
                WallpaperBlurEasing.easeInOut => t < 0.5
                    ? 2.0 * t * t
                    : 1.0 - Math.Pow(-2.0 * t + 2.0, 2.0) / 2.0,
                WallpaperBlurEasing.cubic => 1.0 - Math.Pow(1.0 - t, 3.0),
                _ => t,
            };
        }

        private void DestroyWin32Window()
        {
            ClearFrame();
            if (hwnd != IntPtr.Zero)
            {
                Instances.Remove(hwnd);
                DestroyWindow(hwnd);
                hwnd = IntPtr.Zero;
            }
            parentHwnd = IntPtr.Zero;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            cachedFallbackThumb?.Dispose();
            cachedFallbackThumb = null;
            DestroyWin32Window();
        }

        #region Win32 P/Invokes

        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEX
        {
            public uint cbSize;
            public uint style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PAINTSTRUCT
        {
            public IntPtr hdc;
            public bool fErase;
            public NativeMethods.RECT rcPaint;
            public bool fRestore;
            public bool fIncUpdate;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
            public byte[] rgbReserved;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateWindowEx(
            uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
            int x, int y, int nWidth, int nHeight,
            IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr BeginPaint(IntPtr hwnd, out PAINTSTRUCT lpPaint);

        [DllImport("user32.dll")]
        private static extern bool EndPaint(IntPtr hwnd, ref PAINTSTRUCT lpPaint);

        [DllImport("user32.dll")]
        private static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);

        [DllImport("user32.dll")]
        private static extern int FillRect(IntPtr hDC, ref NativeMethods.RECT lprc, IntPtr hbr);

        [DllImport("gdi32.dll")]
        private static extern IntPtr GetStockObject(int fnObject);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern int SetStretchBltMode(IntPtr hdc, int mode);

        [DllImport("gdi32.dll")]
        private static extern bool SetBrushOrgEx(IntPtr hdc, int x, int y, IntPtr lppt);

        [DllImport("gdi32.dll")]
        private static extern bool StretchBlt(
            IntPtr hdcDest, int xDest, int yDest, int wDest, int hDest,
            IntPtr hdcSrc, int xSrc, int ySrc, int wSrc, int hSrc, int rop);

        #endregion
    }
}
