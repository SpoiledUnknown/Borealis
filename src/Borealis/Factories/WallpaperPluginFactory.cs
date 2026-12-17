using Borealis.Common.Helpers;
using Borealis.Common.Services;
using Borealis.Core;
using Borealis.Core.Display;
using Borealis.Core.Wallpapers;
using Borealis.Models;
using Borealis.Models.Enums;
using System;
using System.Drawing;
using System.IO;

namespace Borealis.Factories
{
    public class WallpaperPluginFactory : IWallpaperPluginFactory
    {
        private readonly IWebView2UserDataFactory webView2UserDataFactory;
        private readonly IDisplayManager displayManager;
        private readonly IBorealisPropertyFactory lpFactory;
        private readonly IUserSettingsService userSettings;

        public WallpaperPluginFactory(IBorealisPropertyFactory lpFactory,
            IWebView2UserDataFactory webViewUserDataFactory, 
            IDisplayManager displayManager,
            IUserSettingsService userSettings)
        {
            this.lpFactory = lpFactory;
            this.userSettings = userSettings;
            this.displayManager = displayManager;
            this.webView2UserDataFactory = webViewUserDataFactory;
        }

        public IWallpaper CreateDwmThumbnailWallpaper(LibraryModel model,
                                                      IntPtr thumbnailSrc,
                                                      Rectangle targetRect,
                                                      DisplayMonitor display)
        {
            return new DwmThumbnailPlayer(thumbnailSrc, model, display, targetRect);
        }

        public IWallpaper CreateWallpaper(LibraryModel model,
            DisplayMonitor display,
            WallpaperArrangement arrangement,
            bool isWindowed = false)
        {
            switch (model.LivelyInfo.Type)
            {
                case WallpaperType.web:
                case WallpaperType.webaudio:
                case WallpaperType.url:
                    switch (userSettings.Settings.WebBrowser)
                    {
                        case BorealisWebBrowser.webview2:
                        default:
                            return new WebWebView2(model.FilePath,
                                model,
                                display,
                                userSettings.Settings.WebDebugPort,
                                lpFactory.CreateLivelyPropertyFolder(model, display, arrangement, userSettings),
                                GetWebView2UserDataDir(arrangement, display, isWindowed),
                                userSettings.Settings.ApplicationTheme,
                                userSettings.Settings.AudioVolumeGlobal,
                                GetWebView2Scale(display, isWindowed),
                                userSettings.Settings.VisualizerAudioDeviceId);
                    }
                case WallpaperType.video:
                    //How many videoplayers you need? Yes.
                    switch (userSettings.Settings.VideoPlayer)
                    {
                        case BorealisMediaPlayer.wmf:
                            throw new PluginNotFoundException("wmf player not available.");
                        case BorealisMediaPlayer.libmpv:
                            throw new DepreciatedException("libmpv depreciated player selected.");
                        case BorealisMediaPlayer.libmpvExt:
                            throw new DepreciatedException("libmpvExt depreciated player selected.");
                        case BorealisMediaPlayer.libvlc:
                            throw new DepreciatedException("libvlc depreciated player selected.");
                        case BorealisMediaPlayer.libvlcExt:
                            return new VideoLibVlcPlayer(model.FilePath,
                                model,
                                display,
                                lpFactory.CreateLivelyPropertyFolder(model, display, arrangement, userSettings),
                                userSettings.Settings.ApplicationTheme,
                                userSettings.Settings.AudioVolumeGlobal,
                                userSettings.Settings.VideoPlayerHwAccel);
                        case BorealisMediaPlayer.mpv:
                            return new VideoMpvPlayer(model.FilePath,
                                model,
                                display,
                                lpFactory.CreateLivelyPropertyFolder(model, display, arrangement, userSettings),
                                userSettings.Settings.VideoPlayerHwAccel,
                                isWindowed: isWindowed,
                                userSettings.Settings.VideoTargetColorSpaceMode);
                        case BorealisMediaPlayer.vlc:
                            return new VideoVlcPlayer(model.FilePath, 
                                model, 
                                display,
                                userSettings.Settings.WallpaperScaling, 
                                userSettings.Settings.VideoPlayerHwAccel);
                    }
                    break;
                case WallpaperType.gif:
                    switch (userSettings.Settings.GifPlayer)
                    {
                        case BorealisGifPlayer.win10Img:
                        throw new PluginNotFoundException("xaml island gif player not available.");
                        case BorealisGifPlayer.libmpvExt:
                            throw new DepreciatedException("libmpvExt depreciated player selected.");
                        case BorealisGifPlayer.mpv:
                            return new VideoMpvPlayer(model.FilePath,
                                model,
                                display,
                                lpFactory.CreateLivelyPropertyFolder(model, display, arrangement, userSettings),
                                userSettings.Settings.VideoPlayerHwAccel,
                                isWindowed: isWindowed, 
                                userSettings.Settings.VideoTargetColorSpaceMode);
                        case BorealisGifPlayer.libvlcExt:
                            return new VideoLibVlcPlayer(model.FilePath,
                                model,
                                display,
                                lpFactory.CreateLivelyPropertyFolder(model, display, arrangement, userSettings),
                                userSettings.Settings.ApplicationTheme,
                                userSettings.Settings.AudioVolumeGlobal,
                                userSettings.Settings.VideoPlayerHwAccel);
                    }
                    break;
                case WallpaperType.picture:
                    switch (userSettings.Settings.PicturePlayer)
                    {
                        case BorealisPicturePlayer.picture:
                            throw new PluginNotFoundException("xaml island gif player not available.");
                        case BorealisPicturePlayer.winApi:
                        return new PictureWinApi(model.FilePath, model, display, arrangement, userSettings.Settings.WallpaperScaling);
                        case BorealisPicturePlayer.mpv:
                            return new VideoMpvPlayer(model.FilePath,
                                model,
                                display,
                                lpFactory.CreateLivelyPropertyFolder(model, display, arrangement, userSettings),
                                userSettings.Settings.VideoPlayerHwAccel,
                                isWindowed: isWindowed,
                                userSettings.Settings.VideoTargetColorSpaceMode);
                        case BorealisPicturePlayer.wmf:
                            throw new PluginNotFoundException("wmf player not available.");
                    }
                    break;
                case WallpaperType.app:
                case WallpaperType.bizhawk:
                case WallpaperType.unity:
                case WallpaperType.unityaudio:
                case WallpaperType.godot:
                    if (PackageUtil.IsRunningAsPackaged)
                    {
                        throw new MsixNotAllowedException("Program wallpaper on MSIX package not allowed.");
                    }
                    else
                    {
                        return new ExtPrograms(model.FilePath, model, display,
                          userSettings.Settings.WallpaperWaitTime);
                    }
                case WallpaperType.videostream:
                    if (userSettings.Settings.IsVideoPlayerForStreams)
                    {
                        return new VideoMpvPlayer(model.FilePath,
                            model,
                            display,
                            lpFactory.CreateLivelyPropertyFolder(model, display, arrangement, userSettings),
                            userSettings.Settings.VideoPlayerHwAccel,
                            isWindowed: isWindowed,
                            userSettings.Settings.VideoTargetColorSpaceMode);
                    }
                    else
                    {
                        return new WebWebView2(model.FilePath,
                                                model,
                                                display,
                                                userSettings.Settings.WebDebugPort,
                                                lpFactory.CreateLivelyPropertyFolder(model, display, arrangement, userSettings),
                                                GetWebView2UserDataDir(arrangement, display, isWindowed),
                                                userSettings.Settings.ApplicationTheme,
                                                userSettings.Settings.AudioVolumeGlobal,
                                                GetWebView2Scale(display, isWindowed));
                    }
            }
            throw new PluginNotFoundException("Wallpaper player not found.");
        }

        private string GetWebView2UserDataDir(WallpaperArrangement arrangement, DisplayMonitor display, bool isWindowed)
        {
            return userSettings.Settings.CefDiskCache && !isWindowed ? 
                webView2UserDataFactory.GetUserDataFolder(arrangement, display) : webView2UserDataFactory.GetTempUserDataFolder();
        }

        private double? GetWebView2Scale(DisplayMonitor display, bool isWindowed)
        {
            if (isWindowed || !displayManager.IsMultiScreen())
                return null;

            // When running as child of WorkerW/Progman, the WebView2 surface does not pick up the correct DPI. 
            return DpiUtil.TryGetDisplayScale(display.HMonitor, out double targetScale) ? targetScale : null;
        }

        #region exceptions

        public class MsixNotAllowedException : Exception
        {
            public MsixNotAllowedException()
            {
            }

            public MsixNotAllowedException(string message)
                : base(message)
            {
            }

            public MsixNotAllowedException(string message, Exception inner)
                : base(message, inner)
            {
            }
        }

        public class DepreciatedException : Exception
        {
            public DepreciatedException()
            {
            }

            public DepreciatedException(string message)
                : base(message)
            {
            }

            public DepreciatedException(string message, Exception inner)
                : base(message, inner)
            {
            }
        }

        public class PluginNotFoundException : Exception
        {
            public PluginNotFoundException()
            {
            }

            public PluginNotFoundException(string message)
                : base(message)
            {
            }

            public PluginNotFoundException(string message, Exception inner)
                : base(message, inner)
            {
            }
        }

        #endregion //exceptions
    }
}
