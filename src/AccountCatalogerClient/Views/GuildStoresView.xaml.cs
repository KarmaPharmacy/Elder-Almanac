using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.ViewModels;

namespace AccountCataloger.Client.Views
{
    public partial class GuildStoresView : UserControl
    {
        public GuildStoresView()
        {
            InitializeComponent();
        }

        private void OnDataGridDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is DataGrid grid && grid.SelectedItem != null && DataContext is MainViewModel vm)
                vm.OpenPreviewForObject(grid.SelectedItem);
        }

        private void OnHideItemButtonClick(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (sender is Button btn && btn.Tag != null && DataContext is MainViewModel vm)
                vm.HideItemCommand.Execute(btn.Tag);
        }

        private void OnCopyTtcUnitPriceClick(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (sender is Button btn && btn.Tag is CatalogItem item && item.TtcUnitPrice > 0)
            {
                try
                {
                    long rounded = (long)Math.Round(item.TtcUnitPrice, 0);
                    Clipboard.SetText(rounded.ToString(CultureInfo.InvariantCulture));
                }
                catch
                {
                }
            }
        }
    }
}
