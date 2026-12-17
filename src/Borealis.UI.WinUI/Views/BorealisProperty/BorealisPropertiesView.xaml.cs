using Borealis.UI.Shared.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Borealis.UI.WinUI.Views.BorealisProperty
{
    public sealed partial class BorealisPropertiesView : Page
    {
        private CustomiseWallpaperViewModel viewModel;

        // Default constructor for Frame.
        public BorealisPropertiesView()
        {
            this.InitializeComponent();
        }

        // Dialog constructor.
        public BorealisPropertiesView(CustomiseWallpaperViewModel viewModel) : this()
        {
            this.viewModel = viewModel;
            this.DataContext = this.viewModel;
        }

        // Frame constructor.
        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            this.viewModel = e.Parameter as CustomiseWallpaperViewModel;
            this.DataContext = this.viewModel;
        }

        //protected override void OnNavigatedFrom(NavigationEventArgs e)
        //{
        //    viewModel.OnClose();
        //}
    }
}
