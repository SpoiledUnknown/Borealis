using Borealis.Common.Services;
using Borealis.Core;
using Borealis.Models;
using Borealis.Models.Enums;
using System;
using System.Drawing;

namespace Borealis.Factories
{
    public interface IWallpaperPluginFactory
    {
        IWallpaper CreateWallpaper(LibraryModel model,
            DisplayMonitor display,
            WallpaperArrangement arrangement,
            bool isWindowed = false);
        IWallpaper CreateDwmThumbnailWallpaper(
            LibraryModel model,
            IntPtr thumbnailSrc,
            Rectangle targetRect,
            DisplayMonitor display);
    }
}