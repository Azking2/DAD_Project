using Avalonia.Controls;
using ListLink.Desktop.Services;
using ListLink.Desktop.Domain;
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

    private async void OnAddCustomer(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        var editor = new CustomerEditorWindow();
        if (!await editor.ShowDialog<bool>(this)) return;
        try
        {
            var customer = await App.Services.GetRequiredService<CustomerService>().CreateAsync(
                editor.CustomerName, editor.CustomerAddress, editor.ContactNumber, editor.CreditVerified);
            vm.CustomerQuery = "";
            await vm.SearchCustomersCommand.ExecuteAsync(null);
            vm.SelectedCustomer = vm.Customers.FirstOrDefault(x => x.Id == customer.Id);
            vm.StatusMessage = $"Added {customer.Name} ({customer.Id}). Refresh MAD's buyer list to use this customer.";
        }
        catch (Exception error) { vm.StatusMessage = $"Could not add customer: {error.Message}"; }
    }

    private async void OnEditCustomer(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm || vm.SelectedCustomer is not Customer selected) return;
        var editor = new CustomerEditorWindow(selected);
        if (!await editor.ShowDialog<bool>(this)) return;
        try
        {
            var customer = await App.Services.GetRequiredService<CustomerService>().UpdateAsync(
                selected.Id, editor.CustomerName, editor.CustomerAddress, editor.ContactNumber, editor.CreditVerified);
            vm.CustomerQuery = "";
            await vm.SearchCustomersCommand.ExecuteAsync(null);
            vm.SelectedCustomer = vm.Customers.FirstOrDefault(x => x.Id == customer.Id);
            vm.StatusMessage = $"Updated {customer.Name} ({customer.Id}). MAD will use the updated buyer details after catalog refresh.";
        }
        catch (Exception error) { vm.StatusMessage = $"Could not update customer: {error.Message}"; }
    }

    private async void OnReceiveSelectedPayment(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        var selected = vm.IsDashboard ? vm.SelectedDashboardListing : vm.SelectedListing;
        if (selected is null || selected.Balance <= 0) return;
        var confirmation = new ReceivePaymentConfirmationWindow(selected);
        if (!await confirmation.ShowDialog<bool>(this)) return;
        if ((vm.IsDashboard ? vm.SelectedDashboardListing : vm.SelectedListing)?.Id != selected.Id)
        {
            vm.StatusMessage = "The selection changed. Select the receipt again before receiving payment.";
            return;
        }
        await vm.OpenSelectedForPaymentCommand.ExecuteAsync(null);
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
