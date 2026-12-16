using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AccountCataloger.Core.ViewModels;

namespace AccountCataloger.Client.Views
{
    public partial class LightboxModal : UserControl
    {
        public LightboxModal()
        {
            InitializeComponent();
        }

        private void OnBackdropMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is MainViewModel vm)
                vm.ClosePreviewCommand.Execute(null);
        }

        private void OnDialogCardMouseDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
        }
    }
}
