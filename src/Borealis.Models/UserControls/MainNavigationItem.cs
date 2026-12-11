using CommunityToolkit.Mvvm.ComponentModel;
using Borealis.Models.Enums;

namespace Borealis.Models.UserControls
{
    public partial class MainNavigationItem : ObservableObject
    {
        [ObservableProperty]
        private string name;

        [ObservableProperty]
        private string glyph;

        [ObservableProperty]
        private bool isAlert;

        [ObservableProperty]
        private int alert;

        [ObservableProperty]
        private ContentPageType pageType;
    }
}
