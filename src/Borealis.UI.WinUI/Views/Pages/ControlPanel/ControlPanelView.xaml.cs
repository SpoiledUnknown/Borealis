using Borealis.Common.Services;
using Borealis.Models.Enums;
using Borealis.UI.Shared.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace Borealis.UI.WinUI.Views.Pages.ControlPanel
{
    public sealed partial class ControlPanelView : Page
    {
        private readonly IDialogNavigator dialogNavigator;

        public ControlPanelView(ControlPanelViewModel viewModel, IDialogNavigator dialogNavigator)
        {
            this.InitializeComponent();
            this.dialogNavigator = dialogNavigator;
            this.DataContext = viewModel;

            this.dialogNavigator.RootFrame = Root; 
            this.dialogNavigator.Frame = contentFrame;
        }

        private void ControlPanelView_Loaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
        {
            if (dialogNavigator.CurrentPage == null)
                dialogNavigator.NavigateTo(DialogPageType.controlPanelWallpaper);
        }
    }
}
