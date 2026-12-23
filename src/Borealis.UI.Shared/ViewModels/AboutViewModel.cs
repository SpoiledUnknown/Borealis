using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Borealis.Common;

namespace Borealis.UI.Shared.ViewModels
{
    public partial class AboutViewModel : ObservableObject
    {
        [RelayCommand]
        private void OpenWebsite()
        {
            LinkUtil.OpenBrowser("https://github.com/SpoiledUnknown/Borealis");
        }
    }
}
