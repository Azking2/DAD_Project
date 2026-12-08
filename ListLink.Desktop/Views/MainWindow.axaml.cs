using Avalonia.Controls;
using Avalonia.Threading;
using ListLink.Desktop.Api;
using ListLink.Desktop.ViewModels;

namespace ListLink.Desktop.Views;

public partial class MainWindow : Window
{
    private void OnExitClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Close();

    public MainWindow()
    {
        InitializeComponent();
        MobileApiHost.ListingSaved += OnListingSaved;
        Closed += (_, _) => MobileApiHost.ListingSaved -= OnListingSaved;
        Opened += async (_, _) =>
        {
            if (DataContext is MainViewModel viewModel) await viewModel.InitializeAsync();
        };
    }

    private void OnListingSaved() => Dispatcher.UIThread.Post(async () =>
    {
        if (DataContext is MainViewModel model)
            await model.RefreshAllCommand.ExecuteAsync(null);
    });
}
