using System.Windows.Controls;
using System.Windows.Input;
using AccountCataloger.Core.ViewModels;

namespace AccountCataloger.Client.Views
{
    public partial class ScribingAndSkillsView : UserControl
    {
        public ScribingAndSkillsView()
        {
            InitializeComponent();
        }

        private void OnGridDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is DataGrid grid && grid.SelectedItem != null && DataContext is MainViewModel vm)
                vm.OpenPreviewForObject(grid.SelectedItem);
        }
    }
}
