using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AccountCataloger.Core.Services;
using AccountCataloger.Core.ViewModels;
using Microsoft.Win32;

namespace AccountCataloger.Client
{
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel;

        public MainWindow()
        {
            InitializeComponent();
            _viewModel = new MainViewModel(uiDispatcher: action =>
            {
                if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
                if (Dispatcher.CheckAccess()) action();
                else Dispatcher.Invoke(action);
            });
            DataContext = _viewModel;
            Loaded += OnLoaded;
            PreviewKeyDown += OnWindowPreviewKeyDown;
            Closed += (_, _) => _viewModel.Dispose();
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!_viewModel.PreviewCard.IsOpen) return;

            if (e.Key == Key.Escape)
            {
                _viewModel.ClosePreviewCommand.Execute(null);
                e.Handled = true;
            }
            else if (e.Key == Key.Right && _viewModel.NextPreviewCommand.CanExecute(null))
            {
                _viewModel.NextPreviewCommand.Execute(null);
                e.Handled = true;
            }
            else if (e.Key == Key.Left && _viewModel.PreviousPreviewCommand.CanExecute(null))
            {
                _viewModel.PreviousPreviewCommand.Execute(null);
                e.Handled = true;
            }
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            await _viewModel.InitializeAsync();
        }

        private void OnFocusSearchExecuted(object sender, ExecutedRoutedEventArgs e)
        {
            SearchInputBox.Focus();
            SearchInputBox.SelectAll();
        }

        private async void OnBrowseSavedVarsClick(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Select ESO SavedVariables AccountCataloger.lua",
                Filter = "AccountCataloger SavedVariables (AccountCataloger.lua)|AccountCataloger.lua|Lua files (*.lua)|*.lua",
                CheckFileExists = true,
            };

            if (!string.IsNullOrEmpty(_viewModel.SavedVarsPath))
                dlg.InitialDirectory = Path.GetDirectoryName(_viewModel.SavedVarsPath);

            if (dlg.ShowDialog(this) == true)
                await _viewModel.SetSavedVariablesPathAndReloadAsync(dlg.FileName);
        }

        private void OpenButtonContextMenu(object sender)
        {
            if (sender is Button btn && btn.ContextMenu != null)
            {
                btn.ContextMenu.PlacementTarget = btn;
                btn.ContextMenu.DataContext = DataContext;
                btn.ContextMenu.IsOpen = true;
            }
        }

        private void OnExportMenuButtonClick(object sender, RoutedEventArgs e) => OpenButtonContextMenu(sender);

        private void OnMergeMenuButtonClick(object sender, RoutedEventArgs e) => OpenButtonContextMenu(sender);

        private async void OnMergeBackupLuaClick(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Merge Backup AccountCataloger SavedVariables (.lua)",
                Filter = "AccountCataloger SavedVariables (*.lua)|*.lua",
                CheckFileExists = true,
            };

            if (!string.IsNullOrEmpty(_viewModel.SavedVarsPath))
                dlg.InitialDirectory = Path.GetDirectoryName(_viewModel.SavedVarsPath);

            if (dlg.ShowDialog(this) == true)
                await _viewModel.ImportAndMergeSavedVarsAsync(dlg.FileName);
        }

        private void OnOpenExportsFolderClick(object sender, RoutedEventArgs e)
        {
            string dir = EsoPathDiscovery.DefaultExportDirectory(_viewModel.SavedVarsPath);
            Directory.CreateDirectory(dir);
            Process.Start("explorer.exe", dir);
        }
    }
}
