using Borealis.Common.Helpers;
using Borealis.Common.Helpers.Pinvoke;
using Borealis.Common.Services;
using Borealis.Core.Display;
using Borealis.Models;
using Borealis.Models.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace Borealis.Core.Blur
{
    public sealed class WallpaperBlurService : IWallpaperBlurService
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
        private readonly IUserSettingsService userSettings;
        private readonly IDisplayManager displayManager;
        private readonly IDesktopCore desktopCore;
        private readonly Dictionary<string, WallpaperBlurOverlay> overlays = new(StringComparer.OrdinalIgnoreCase);
        private readonly DispatcherTimer monitorTimer;
        private readonly DispatcherTimer animTimer;
        private bool isRunning;
        private bool disposed;

        public bool IsRunning => isRunning;
        public event EventHandler<WallpaperBlurStateChangedEventArgs> BlurStateChanged;

        public WallpaperBlurService(
            IUserSettingsService userSettings,
            IDisplayManager displayManager,
            IDesktopCore desktopCore)
        {
            this.userSettings = userSettings;
            this.displayManager = displayManager;
            this.desktopCore = desktopCore;

            monitorTimer = new DispatcherTimer(DispatcherPriority.Background, Application.Current.Dispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(200)
            };
            monitorTimer.Tick += MonitorTimer_Tick;

            animTimer = new DispatcherTimer(DispatcherPriority.Render, Application.Current.Dispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(16) // ~60 FPS only while fading
            };
            animTimer.Tick += AnimTimer_Tick;

            displayManager.DisplayUpdated += DisplayManager_DisplayUpdated;
            desktopCore.WallpaperChanged += DesktopCore_WallpaperChanged;
            desktopCore.WallpaperReset += DesktopCore_WallpaperReset;
        }

        public void Start()
        {
            if (disposed || App.IsExclusiveScreensaverMode)
                return;

            Application.Current.Dispatcher.BeginInvoke(() =>
            {
                if (disposed || !userSettings.Settings.WallpaperBlurEnabled)
                    return;

                EnsureOverlays();
                isRunning = true;
                EvaluateBlurState();
                monitorTimer.Start();
                Logger.Info("Wallpaper blur service started.");
            });
        }

        public void Stop()
        {
            Application.Current.Dispatcher.BeginInvoke(() =>
            {
                if (!isRunning && overlays.Count == 0)
                    return;

                StopInternal();
                Logger.Info("Wallpaper blur service stopped.");
            });
        }

        public void ApplySettings()
        {
            if (disposed || App.IsExclusiveScreensaverMode)
                return;

            Application.Current.Dispatcher.BeginInvoke(() =>
            {
                if (disposed)
                    return;

                if (!userSettings.Settings.WallpaperBlurEnabled)
                {
                    StopInternal();
                    return;
                }

                if (!isRunning)
                {
                    EnsureOverlays();
                    isRunning = true;
                    monitorTimer.Start();
                    Logger.Info("Wallpaper blur service started.");
                }
                else
                {
                    EnsureOverlays();
                }

                EvaluateBlurState();
            });
        }

        public bool IsDisplayBlurred(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId))
                return false;

            return overlays.TryGetValue(deviceId, out var overlay) && overlay.IsBlurred;
        }

        public double GetDisplayBlurIntensity(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId))
                return 0.0;

            return overlays.TryGetValue(deviceId, out var overlay) ? overlay.CurrentIntensity : 0.0;
        }

        private void StopInternal()
        {
            monitorTimer.Stop();
            animTimer.Stop();
            isRunning = false;
            foreach (var kv in overlays)
            {
                desktopCore.SetDisplayBlurPaused(kv.Key, false);
                BlurStateChanged?.Invoke(this, new WallpaperBlurStateChangedEventArgs(kv.Key, false, 0.0));
            }
            DisposeOverlays();
        }

        private void DisplayManager_DisplayUpdated(object sender, EventArgs e)
        {
            if (!isRunning)
                return;

            Application.Current.Dispatcher.BeginInvoke(() =>
            {
                if (!isRunning || disposed)
                    return;

                EnsureOverlays();
                EvaluateBlurState();
            });
        }

        private void DesktopCore_WallpaperChanged(object sender, EventArgs e)
        {
            if (!isRunning)
                return;

            Application.Current.Dispatcher.BeginInvoke(() =>
            {
                if (!isRunning || disposed)
                    return;

                foreach (var overlay in overlays.Values)
                {
                    overlay.EnsureZOrder(
                        desktopCore.DesktopShellDefView,
                        desktopCore.IsRaisedDesktopWithLayeredShellView,
                        userSettings.Settings.IsWorkerWParent);
                }
            });
        }

        private void DesktopCore_WallpaperReset(object sender, EventArgs e)
        {
            if (!isRunning)
                return;

            Application.Current.Dispatcher.BeginInvoke(() =>
            {
                if (!isRunning || disposed)
                    return;

                EnsureOverlays();
                EvaluateBlurState();
            });
        }

        private void EnsureOverlays()
        {
            var currentDisplays = displayManager.DisplayMonitors.ToList();
            var activeIds = new HashSet<string>(currentDisplays.Select(d => d.DeviceId), StringComparer.OrdinalIgnoreCase);

            // Remove stale overlays for disconnected monitors.
            var staleKeys = overlays.Keys.Where(k => !activeIds.Contains(k)).ToList();
            foreach (var key in staleKeys)
            {
                overlays[key].Dispose();
                overlays.Remove(key);
            }

            foreach (var display in currentDisplays)
            {
                if (!overlays.TryGetValue(display.DeviceId, out var overlay))
                {
                    overlay = new WallpaperBlurOverlay(display);
                    overlays[display.DeviceId] = overlay;
                }

                overlay.AttachToDesktop(
                    display,
                    desktopCore.DesktopProgman,
                    desktopCore.DesktopWorkerW,
                    desktopCore.DesktopShellDefView,
                    desktopCore.IsRaisedDesktopWithLayeredShellView,
                    userSettings.Settings.IsWorkerWParent);
            }
        }

        private void MonitorTimer_Tick(object sender, EventArgs e)
        {
            if (!isRunning || disposed)
                return;

            EvaluateBlurState();
        }

        private void EvaluateBlurState()
        {
            var settings = userSettings.Settings;
            if (!settings.WallpaperBlurEnabled || overlays.Count == 0)
                return;

            var overlayHandles = new HashSet<IntPtr>(overlays.Values.Select(o => o.Handle));
            var blurredDisplays = GetDisplaysToBlur(settings, overlayHandles);

            bool anyAnimating = false;
            foreach (var (deviceId, overlay) in overlays)
            {
                bool shouldBlur = blurredDisplays.Contains(deviceId);
                bool wasBlurred = overlay.IsBlurred;
                double prevIntensity = overlay.CurrentIntensity;

                var (wpHwnd, cropRect, thumbPath) = ResolveWallpaperSource(overlay.Display);

                var capturedDeviceId = deviceId;
                overlay.SetTarget(
                    shouldBlur,
                    settings.WallpaperBlurFade,
                    settings.WallpaperBlurFadeDuration,
                    settings.WallpaperBlurStyle,
                    settings.WallpaperBlurStrength,
                    settings.WallpaperBlurDim,
                    wpHwnd,
                    cropRect,
                    thumbPath,
                    () =>
                    {
                        if (overlay.IsBlurred)
                            desktopCore.SetDisplayBlurPaused(capturedDeviceId, true);
                    });

                if (!shouldBlur && wasBlurred)
                    desktopCore.SetDisplayBlurPaused(deviceId, false);

                if (overlay.IsAnimating)
                    anyAnimating = true;

                if (wasBlurred != shouldBlur || (!overlay.IsAnimating && Math.Abs(prevIntensity - overlay.CurrentIntensity) > 0.001))
                {
                    Logger.Info($"BlurOverlay[{overlay.Display.Index}]: blurred={shouldBlur} style={settings.WallpaperBlurStyle} strength={settings.WallpaperBlurStrength} dim={settings.WallpaperBlurDim} trigger={settings.WallpaperBlurTrigger}");
                    BlurStateChanged?.Invoke(this, new WallpaperBlurStateChangedEventArgs(
                        deviceId,
                        shouldBlur,
                        overlay.CurrentIntensity));
                }
            }

            if (anyAnimating && !animTimer.IsEnabled)
                animTimer.Start();
            else if (!anyAnimating && animTimer.IsEnabled)
                animTimer.Stop();
        }

        private void AnimTimer_Tick(object sender, EventArgs e)
        {
            if (!isRunning || disposed)
            {
                animTimer.Stop();
                return;
            }

            var settings = userSettings.Settings;
            bool anyAnimating = false;
            foreach (var (deviceId, overlay) in overlays)
            {
                if (overlay.TickAnimation(
                    settings.WallpaperBlurFadeSmoothness,
                    settings.WallpaperBlurStyle,
                    settings.WallpaperBlurStrength,
                    settings.WallpaperBlurDim))
                {
                    anyAnimating = true;
                }
                else
                {
                    BlurStateChanged?.Invoke(this, new WallpaperBlurStateChangedEventArgs(
                        deviceId,
                        overlay.IsBlurred,
                        overlay.CurrentIntensity));
                }
            }

            if (!anyAnimating)
                animTimer.Stop();
        }

        private (IntPtr Hwnd, System.Drawing.Rectangle? CropRect, string ThumbnailPath) ResolveWallpaperSource(DisplayMonitor display)
        {
            var wp = desktopCore.Wallpapers.FirstOrDefault(w => w.Screen != null && w.Screen.Equals(display));
            if (wp != null)
                return (wp.Handle, null, wp.Model?.ThumbnailPath);

            // In span mode, a single wallpaper window covers VirtualScreenBounds.
            if (userSettings.Settings.WallpaperArrangement == WallpaperArrangement.span && desktopCore.Wallpapers.Count > 0)
            {
                var spanWp = desktopCore.Wallpapers[0];
                var vsb = displayManager.VirtualScreenBounds;
                var crop = new System.Drawing.Rectangle(
                    display.Bounds.X - vsb.X,
                    display.Bounds.Y - vsb.Y,
                    display.Bounds.Width,
                    display.Bounds.Height);
                return (spanWp.Handle, crop, spanWp.Model?.ThumbnailPath);
            }

            return (IntPtr.Zero, null, null);
        }

        private HashSet<string> GetDisplaysToBlur(SettingsModel settings, HashSet<IntPtr> overlayHandles)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var matchingWindows = GetActiveWindows(settings.WallpaperBlurTrigger, overlayHandles);
            if (matchingWindows.Count == 0)
                return result;

            if (settings.WallpaperBlurScope == WallpaperBlurScope.allDisplays)
            {
                foreach (var display in displayManager.DisplayMonitors)
                    result.Add(display.DeviceId);
                return result;
            }

            foreach (var hwnd in matchingWindows)
            {
                var display = displayManager.GetDisplayMonitorFromHWnd(hwnd);
                if (display != null && !string.IsNullOrEmpty(display.DeviceId))
                    result.Add(display.DeviceId);
            }
            return result;
        }

        private List<IntPtr> GetActiveWindows(WallpaperBlurTrigger trigger, HashSet<IntPtr> overlayHandles)
        {
            if (trigger == WallpaperBlurTrigger.focusedWindow)
            {
                var fg = NativeMethods.GetForegroundWindow();
                if (IsEligibleWindow(fg, overlayHandles))
                    return [fg];
                return [];
            }

            var windows = WindowUtil.GetVisibleTopLevelWindows()
                .Where(hwnd => IsEligibleWindow(hwnd, overlayHandles))
                .ToList();

            if (trigger == WallpaperBlurTrigger.maximizedOrFullscreen)
            {
                windows = windows.Where(hwnd =>
                {
                    if (NativeMethods.IsZoomed(hwnd))
                        return true;
                    var display = displayManager.GetDisplayMonitorFromHWnd(hwnd);
                    return display != null && WindowUtil.IsDisplayCoveredByWindow(hwnd, display.WorkingArea, 0.95);
                }).ToList();
            }

            return windows;
        }

        private static bool IsEligibleWindow(IntPtr hwnd, HashSet<IntPtr> overlayHandles)
        {
            if (hwnd == IntPtr.Zero || overlayHandles.Contains(hwnd))
                return false;
            if (hwnd == NativeMethods.GetDesktopWindow() || hwnd == NativeMethods.GetShellWindow())
                return false;
            if (!WindowUtil.IsVisibleTopLevelWindows(hwnd))
                return false;
            if (WindowUtil.IsExcludedDesktopWindowClass(hwnd))
                return false;
            return true;
        }

        private void DisposeOverlays()
        {
            foreach (var overlay in overlays.Values)
                overlay.Dispose();
            overlays.Clear();
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            displayManager.DisplayUpdated -= DisplayManager_DisplayUpdated;
            desktopCore.WallpaperChanged -= DesktopCore_WallpaperChanged;
            desktopCore.WallpaperReset -= DesktopCore_WallpaperReset;
            monitorTimer.Stop();
            animTimer.Stop();
            DisposeOverlays();
        }
    }
}
