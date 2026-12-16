using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AccountCataloger.Core.ViewModels;

namespace AccountCataloger.Client.Views
{
    public partial class CatalogTableGalleryView : UserControl
    {
        public CatalogTableGalleryView()
        {
            InitializeComponent();
        }

        private void OnGalleryViewportSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (DataContext is MainViewModel vm && e.NewSize.Width > 0)
                vm.UpdateGalleryViewportWidth(e.NewSize.Width - 18);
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
    }
}
