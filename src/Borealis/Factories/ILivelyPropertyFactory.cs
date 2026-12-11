using Borealis.Common.Services;
using Borealis.Models;
using Borealis.Models.Enums;

namespace Borealis.Factories
{
    public interface ILivelyPropertyFactory
    {
        string CreateLivelyPropertyFolder(LibraryModel model, DisplayMonitor display, WallpaperArrangement arrangement, IUserSettingsService userSettings);
    }
}