using Borealis.Common.Helpers.Pinvoke;
using Borealis.Common.Services;
using Borealis.Grpc.Client;
using Borealis.Models;
using Borealis.Models.Enums;
using Borealis.UI.Shared.ViewModels;
using Borealis.UI.WinUI.Extensions;
using Borealis.UI.WinUI.Views.Pages;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.System;
using WinUIEx;

namespace Borealis.UI.WinUI
{
    public sealed partial class MainWindow : WindowEx
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly IDesktopCoreClient desktopCore;
        private readonly IUserSettingsClient userSettings;
        private readonly MainViewModel mainVm;
        private readonly LibraryViewModel libraryVm;
        private readonly AppUpdateViewModel appUpdateVm;
        private readonly IDialogService dialogService;
        private readonly ICommandsClient commands;
        private readonly IMainNavigator navigator;
        private readonly IResourceService i18n;

        public MainWindow(IDesktopCoreClient desktopCore,
            MainViewModel mainVm,
            IDialogService dialogService,
            ICommandsClient commands,
            IUserSettingsClient userSettings,
            LibraryViewModel libraryVm,
            AppUpdateViewModel appUpdateVm,
            IResourceService i18n,
            IMainNavigator navigator)
        {
            this.desktopCore = desktopCore;
            this.mainVm = mainVm;
            this.libraryVm = libraryVm;
            this.userSettings = userSettings;
            this.dialogService = dialogService;
            this.commands = commands;
            this.appUpdateVm = appUpdateVm;
            this.navigator = navigator;
            this.i18n = i18n;

            this.InitializeComponent();
            Root.DataContext = mainVm;
            navigator.RootFrame = Root;
            navigator.Frame = contentFrame;
            this.SystemBackdrop = new MicaBackdrop();

            mainVm.RequestOpenUpdates += (_, _) => DispatcherQueue.TryEnqueue(() => FlyoutBase.ShowAttachedFlyout(UpdatesButton));

            // Ref: https://learn.microsoft.com/en-us/windows/apps/develop/title-bar?tabs=wasdk
            if (AppWindowTitleBar.IsCustomizationSupported())
            {
                var titleBar = this.AppWindow.TitleBar;
                titleBar.ExtendsContentIntoTitleBar = true;
                titleBar.ButtonBackgroundColor = Colors.Transparent;
                titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
                titleBar.ButtonForegroundColor = ((SolidColorBrush)App.Current.Resources["WindowCaptionForeground"]).Color;

                AppTitleBar.Loaded += AppTitleBar_Loaded;
                AppTitleBar.SizeChanged += AppTitleBar_SizeChanged;
                this.Activated += MainWindow_Activated;
            }
            else
            {
                AppTitleBar.Visibility = Visibility.Collapsed;
                this.UseImmersiveDarkModeEx(userSettings.Settings.ApplicationTheme == AppTheme.Dark);
            }

            desktopCore.WallpaperChanged += DesktopCore_WallpaperChanged;
            _ = StdInListener();
        }

        private void DesktopCore_WallpaperChanged(object sender, EventArgs e)
        {
            _ = this.DispatcherQueue.TryEnqueue(() =>
            {
                // If its duplicate mode fire the animation more than once.
                if (userSettings.Settings.WallpaperArrangement != WallpaperArrangement.duplicate || desktopCore.Wallpapers.Count < 2)
                    activeWallpaperOffsetAnimation.Start();
            });
        }

        // This is actually WindowClosing, called before window closed.
        // Issue: https://github.com/microsoft/microsoft-ui-xaml/issues/5454
        private async void Window_Closed(object sender, WindowEventArgs args)
        {
            if (userSettings.Settings.IsFirstRun)
            {
                args.Handled = true;

                await dialogService.ShowWaitDialogAsync(new TrayMenuHelp(), 4);
                userSettings.Settings.IsFirstRun = false;
                userSettings.Save<SettingsModel>();

                this.Close();
            }
            else if (userSettings.Settings.IsUpdatedNotify)
            {
                args.Handled = true;

                userSettings.Settings.IsUpdatedNotify = false;
                userSettings.Save<SettingsModel>();

                this.Close();
            }
            else if (libraryVm.IsWorking || appUpdateVm.IsUpdateDownloading)
            {
                args.Handled = true;

                //Option 1: Show user prompt with choice to cancel.
                var result = await dialogService.ShowDialogAsync(i18n.GetString("TextConfirmCancel/Text"),
                                                            i18n.GetString("TitleDownloadProgress/Text"),
                                                            i18n.GetString("TextYes"),
                                                            i18n.GetString("TextWait/Text"),
                                                            false);
                if (result == DialogResult.primary)
                {
                    appUpdateVm.CancelCommand.Execute(null);
                    libraryVm.CancelAllDownloads();
                    libraryVm.IsBusy = true;

                    await Task.Delay(1500);
                    this.Close();
                }

                //Option 2: Keep UI client running and close after work completed.
                //contentFrame.Visibility = Visibility.Collapsed; //drop resource usage.
                //NativeMethods.ShowWindow(this.GetWindowHandleEx(), (uint)NativeMethods.SHOWWINDOW.SW_HIDE);
            }
            else if (dialogService.IsWorking)
            {
                // Wait for user to close the dialog and try again manually.
                args.Handled = true;
            }
            else
            {
                await commands.SaveRectUIAsync();
                App.ShutDown();
            }
        }

        /// <summary>
        /// std I/O redirect.
        /// </summary>
        private async Task StdInListener()
        {
            try
            {
                await Task.Run(async () =>
                {
                    while (true)
                    {
                        var msg = await Console.In.ReadLineAsync();
                        if (string.IsNullOrEmpty(msg))
                        {
                            //When the redirected stream is closed, a null line is sent to the event handler. 
                            break;
                        }
                        var args = msg.Split(' ');
                        DispatcherQueue.TryEnqueue(() =>
                        {
                            if (args[0].Equals("WM", StringComparison.OrdinalIgnoreCase))
                            {
                                if (args[1].Equals("SHOW", StringComparison.OrdinalIgnoreCase))
                                {
                                    contentFrame.Visibility = Visibility.Visible; //undo drop resource usage.
                                    NativeMethods.ShowWindow(this.GetWindowHandleEx(), (uint)NativeMethods.SHOWWINDOW.SW_SHOW);
                                }
                            }
                            else if (args[0].Equals("LM", StringComparison.OrdinalIgnoreCase))
                            {
                                if (args[1].Equals("SHOWBUSY", StringComparison.OrdinalIgnoreCase))
                                {
                                    libraryVm.IsBusy = true;
                                }
                                else if (args[1].Equals("HIDEBUSY", StringComparison.OrdinalIgnoreCase))
                                {
                                    libraryVm.IsBusy = false;
                                }
                                else if (args[1].Equals("SHOWCUSTOMISEPANEL", StringComparison.OrdinalIgnoreCase))
                                {
                                    _ = dialogService.ShowControlPanelDialogAsync();
                                }
                                else if (args[1].Equals("SHOWAPPUPDATEPAGE", StringComparison.OrdinalIgnoreCase))
                                {
                                    OpenUpdatesAndCheck();
                                }
                            }
                        });
                    }
                });
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
            }
        }

        private void AppTitleBar_Loaded(object sender, RoutedEventArgs e)
        {
            this.SetDragRegionForCustomTitleBar(RightPaddingColumn,
                LeftPaddingColumn,
                IconColumn,
                TitleColumn,
                NavTabsColumn,
                DragColumn,
                AppTitleBar);
        }

        private void AppTitleBar_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (this.AppWindow.TitleBar.ExtendsContentIntoTitleBar)
                this.SetDragRegionForCustomTitleBar(RightPaddingColumn,
                         LeftPaddingColumn,
                         IconColumn,
                         TitleColumn,
                         NavTabsColumn,
                         DragColumn,
                         AppTitleBar);
        }

        private void MainWindow_Activated(object sender, WindowActivatedEventArgs args)
        {
            TitleTextBlock.Foreground = args.WindowActivationState == WindowActivationState.Deactivated ? 
                (SolidColorBrush)App.Current.Resources["WindowCaptionForegroundDisabled"] : (SolidColorBrush)App.Current.Resources["WindowCaptionForeground"];
        }

        private bool isSettingsSidebarExpanded;
        private Storyboard settingsSidebarStoryboard;

        private void SettingsSidebarToggleButton_Click(object sender, RoutedEventArgs e)
        {
            isSettingsSidebarExpanded = !isSettingsSidebarExpanded;
            var fromWidth = SettingsSidebar.ActualWidth;
            var targetWidth = isSettingsSidebarExpanded ? 200d : 48d;

            settingsSidebarStoryboard?.Stop();
            SettingsSidebar.Width = fromWidth;

            var anim = new DoubleAnimation
            {
                From = fromWidth,
                To = targetWidth,
                Duration = new Duration(TimeSpan.FromMilliseconds(180)),
                EnableDependentAnimation = true,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            Storyboard.SetTarget(anim, SettingsSidebar);
            Storyboard.SetTargetProperty(anim, "Width");

            settingsSidebarStoryboard = new Storyboard();
            settingsSidebarStoryboard.Children.Add(anim);
            settingsSidebarStoryboard.Begin();

            ToolTipService.SetToolTip(SettingsSidebarToggleButton, isSettingsSidebarExpanded ? "Collapse navigation" : "Expand navigation");
        }

        private void SearchButton_Click(object sender, RoutedEventArgs e)
        {
            if (GlobalSearchOverlay.Visibility == Visibility.Visible)
                CloseGlobalSearch();
            else
                OpenGlobalSearch();
        }

        public void OpenUpdatesAndCheck()
        {
            NativeMethods.ShowWindow(this.GetWindowHandleEx(), (uint)NativeMethods.SHOWWINDOW.SW_SHOW);
            this.Activate();
            FlyoutBase.ShowAttachedFlyout(UpdatesButton);
            if (!appUpdateVm.IsUpdateChecking)
                appUpdateVm.CheckUpdateCommand.Execute(null);
        }

        private void UpdatesButton_Click(object sender, RoutedEventArgs e)
        {
            FlyoutBase.ShowAttachedFlyout(UpdatesButton);
        }

        private void OpenGlobalSearch()
        {
            GlobalSearchOverlay.Visibility = Visibility.Visible;
            GlobalSearchBox.Text = string.Empty;
            UpdateGlobalSearchResults(string.Empty);
            GlobalSearchBox.Focus(FocusState.Programmatic);
        }

        private void CloseGlobalSearch()
        {
            GlobalSearchOverlay.Visibility = Visibility.Collapsed;
        }

        private void GlobalSearchOverlay_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            CloseGlobalSearch();
        }

        private void GlobalSearchCard_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            e.Handled = true;
        }

        private void GlobalSearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateGlobalSearchResults(GlobalSearchBox.Text);
        }

        private void GlobalSearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Escape)
            {
                CloseGlobalSearch();
                e.Handled = true;
            }
            else if (e.Key == VirtualKey.Down && GlobalSearchResultsList.Items.Count > 0)
            {
                GlobalSearchResultsList.SelectedIndex = 0;
                GlobalSearchResultsList.Focus(FocusState.Keyboard);
                e.Handled = true;
            }
            else if (e.Key == VirtualKey.Enter)
            {
                var item = GlobalSearchResultsList.SelectedItem as GlobalSearchItem
                    ?? GlobalSearchResultsList.Items.FirstOrDefault() as GlobalSearchItem;
                if (item != null)
                {
                    ExecuteGlobalSearchItem(item);
                    e.Handled = true;
                }
            }
        }

        private void GlobalSearchResultsList_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Escape)
            {
                CloseGlobalSearch();
                e.Handled = true;
            }
            else if (e.Key == VirtualKey.Enter && GlobalSearchResultsList.SelectedItem is GlobalSearchItem item)
            {
                ExecuteGlobalSearchItem(item);
                e.Handled = true;
            }
        }

        private void GlobalSearchResultsList_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is GlobalSearchItem item)
                ExecuteGlobalSearchItem(item);
        }

        private void ExecuteGlobalSearchItem(GlobalSearchItem item)
        {
            CloseGlobalSearch();
            item.Execute?.Invoke();
        }

        private void UpdateGlobalSearchResults(string query)
        {
            var q = query?.Trim() ?? string.Empty;
            var results = new List<GlobalSearchItem>();

            // 1. Settings pages & sections
            var settingsEntries = new (string Title, string Subtitle, string Keywords, string Glyph, ContentPageType Page)[]
            {
                (i18n.GetString("TitleGeneral"), "Settings", "startup systray theme language appearance reduced motion", "\uE713", ContentPageType.settingsGeneral),
                (i18n.GetString("TitlePerformance"), "Settings", "fullscreen focus battery power remote desktop pause rules", "\uEC4A", ContentPageType.settingsPerformance),
                (i18n.GetString("TitleWallpaper/Content"), "Settings", "video player mpv vlc web browser webview2 audio visualizer input desktop picture blur acrylic dim fade", "\uE8B9", ContentPageType.settingsWallpaper),
                (i18n.GetString("TitleScreensaver/Content"), "Settings", "screensaver idle wait lock fade audio", "\uE7F4", ContentPageType.settingsScreensaver),
                (i18n.GetString("System/Text"), "Settings", "taskbar theme debug logs export repository github", "\uE770", ContentPageType.settingsSystem),
            };

            foreach (var entry in settingsEntries)
            {
                if (string.IsNullOrEmpty(q)
                    || entry.Title.Contains(q, StringComparison.InvariantCultureIgnoreCase)
                    || entry.Keywords.Contains(q, StringComparison.InvariantCultureIgnoreCase))
                {
                    var page = entry.Page;
                    results.Add(new GlobalSearchItem(entry.Title, entry.Subtitle, "Settings", entry.Glyph, () => navigator.NavigateTo(page)));
                }
            }

            // 2. Application actions
            var actionEntries = new (string Title, string Subtitle, string Keywords, string Glyph, Action Execute)[]
            {
                (i18n.GetString("AddWallpaper/Label"), "Add a new wallpaper file or URL", "add import new wallpaper url file", "\uE710", () => mainVm.OpenAddWallpaperCommand.Execute(null)),
                (i18n.GetString("DescriptionScreenLayout"), "Configure displays and placement method", "display monitor screen layout span duplicate control panel", "\uE7F4", () => mainVm.OpenControlPanelCommand.Execute(null)),
                (i18n.GetString("Theme/Label"), "Change application theme and background", "theme appearance mica acrylic dynamic", "\uE790", () => mainVm.OpenAppThemeCommand.Execute(null)),
                (i18n.GetString("TitleUpdates"), "Check for application updates", "update version github release", "\uE777", () => FlyoutBase.ShowAttachedFlyout(UpdatesButton)),
                (i18n.GetString("Help/Label"), "View help and documentation", "help wiki support", "\uE897", () => mainVm.OpenHelpCommand.Execute(null)),
                (i18n.GetString("About/Label"), "About Borealis and contributors", "about license privacy", "\uE90A", () => mainVm.OpenAboutCommand.Execute(null)),
            };

            foreach (var entry in actionEntries)
            {
                if (string.IsNullOrEmpty(q)
                    || entry.Title.Contains(q, StringComparison.InvariantCultureIgnoreCase)
                    || entry.Keywords.Contains(q, StringComparison.InvariantCultureIgnoreCase))
                {
                    results.Add(new GlobalSearchItem(entry.Title, entry.Subtitle, "Action", entry.Glyph, entry.Execute));
                }
            }

            // 3. Wallpapers in library
            foreach (var wp in libraryVm.LibraryItems)
            {
                var tags = wp.LivelyInfo?.Tags;
                bool matches = string.IsNullOrEmpty(q)
                    || wp.Title?.Contains(q, StringComparison.InvariantCultureIgnoreCase) == true
                    || wp.Desc?.Contains(q, StringComparison.InvariantCultureIgnoreCase) == true
                    || wp.Author?.Contains(q, StringComparison.InvariantCultureIgnoreCase) == true
                    || (tags != null && tags.Exists(t => t?.Contains(q, StringComparison.InvariantCultureIgnoreCase) == true));

                if (matches)
                {
                    var captured = wp;
                    results.Add(new GlobalSearchItem(
                        wp.Title,
                        wp.Author,
                        "Wallpaper",
                        "\uE8B9",
                        () =>
                        {
                            navigator.NavigateTo(ContentPageType.library);
                            libraryVm.LibraryClickCommand.Execute(captured);
                        }));
                    if (results.Count >= 40)
                        break;
                }
            }

            GlobalSearchResultsList.ItemsSource = results;
        }

        private sealed record GlobalSearchItem(string Title, string Subtitle, string Category, string Glyph, Action Execute);

        private void WebViewRequired_InfoBar_Closed(InfoBar sender, InfoBarClosedEventArgs args) => sender.IsOpen = false;
    }
}
