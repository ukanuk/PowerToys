// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using Microsoft.PowerToys.Settings.UI.Helpers;
using Microsoft.PowerToys.Settings.UI.Library;
using Microsoft.PowerToys.Settings.UI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Microsoft.PowerToys.Settings.UI.Views
{
    public sealed partial class MacAddressChangerPage : NavigablePage, IRefreshablePage
    {
        private MacAddressChangerViewModel ViewModel { get; set; }

        public MacAddressChangerPage()
        {
            var settingsUtils = SettingsUtils.Default;
            ViewModel = new MacAddressChangerViewModel(SettingsRepository<GeneralSettings>.GetInstance(settingsUtils), ShellPage.SendDefaultIPCMessage);
            DataContext = ViewModel;
            InitializeComponent();
            Loaded += async (_, _) => await ViewModel.RefreshAsync();
        }

        public void RefreshEnabledState()
        {
            ViewModel.RefreshEnabledState();
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            await ViewModel.RefreshAsync();
        }

        private async void Randomize_Click(object sender, RoutedEventArgs e)
        {
            await ViewModel.RandomizeSelectedAsync();
        }

        private async void RandomizeAll_Click(object sender, RoutedEventArgs e)
        {
            await ViewModel.RandomizeAllAsync();
        }

        private async void SetCustom_Click(object sender, RoutedEventArgs e)
        {
            await ViewModel.SetCustomAsync();
        }

        private async void Restore_Click(object sender, RoutedEventArgs e)
        {
            await ViewModel.RestoreSelectedAsync();
        }

        private async void RestoreAll_Click(object sender, RoutedEventArgs e)
        {
            await ViewModel.RestoreAllAsync();
        }

        private void Adapters_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ViewModel.SelectedAdapter = e.AddedItems.Count > 0 ? e.AddedItems[0] as MacAdapterRow : null;
        }
    }
}
