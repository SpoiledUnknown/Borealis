using Borealis.Common.Services;
using Borealis.Models;
using Borealis.Models.Enums;

namespace Borealis.Factories
{
    public interface IBorealisPropertyFactory
    {
        string CreateLivelyPropertyFolder(LibraryModel model, DisplayMonitor display, WallpaperArrangement arrangement, IUserSettingsService userSettings);
    }
}