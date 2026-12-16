using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AccountCataloger.Core.ViewModels;

namespace AccountCataloger.Client.Views
{
    public partial class StickerbookAndLoreView : UserControl
    {
        public StickerbookAndLoreView()
        {
            InitializeComponent();
        }

        private void OnSetsGridDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is DataGrid grid && grid.SelectedItem != null && DataContext is MainViewModel vm)
                vm.OpenPreviewForObject(grid.SelectedItem);
        }

        private void OnViewSetBonusesClick(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (sender is Button btn && btn.Tag != null && DataContext is MainViewModel vm)
                vm.OpenPreviewForObject(btn.Tag);
        }
    }
}
