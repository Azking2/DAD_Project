using Avalonia.Controls;
using ListLink.Desktop.Services;
using ListLink.Desktop.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Avalonia.Threading;
using ListLink.Desktop.Api;
using ListLink.Desktop.ViewModels;

namespace ListLink.Desktop.Views;

public partial class MainWindow : Window
{
    private void OnExitClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Close();

    private async void OnCorrections(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var window = new CorrectionWindow(App.Services.GetRequiredService<IDbContextFactory<TerminalDbContext>>());
        await window.ShowDialog(this);
        if (DataContext is MainViewModel vm)
        {
            await vm.RefreshAllCommand.ExecuteAsync(null);
            if (vm.IsReceivePayment && vm.SelectedDetail != null) await vm.SearchReceiptCommand.ExecuteAsync(null);
        }
    }

    private async void OnPrintReceipt(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm || vm.PaymentReceiptText is not string receipt) return;
        try { await ReceiptPrinter.PrintAsync(receipt); }
        catch (Exception error) { vm.StatusMessage = $"Printing failed: {error.Message}"; }
    }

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
