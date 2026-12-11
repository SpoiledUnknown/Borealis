using Borealis.Models.Enums;
using System.Collections.Generic;

namespace Borealis.Models
{
    public class ScreenSaverLayoutModel
    {
        public WallpaperArrangement Layout { get; set; }
        public List<WallpaperLayoutModel> Wallpapers { get; set; }
    }
}
