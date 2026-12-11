using CommunityToolkit.Mvvm.ComponentModel;
using Borealis.Models.Enums;

namespace Borealis.Models.UserControls
{
    public partial class DialogNavigationItem : ObservableObject
    {
        [ObservableProperty]
        private string name;

        [ObservableProperty]
        private string glyph;

        [ObservableProperty]
        private bool isVisible = true;

        [ObservableProperty]
        private DialogPageType pageType;
    }
}
