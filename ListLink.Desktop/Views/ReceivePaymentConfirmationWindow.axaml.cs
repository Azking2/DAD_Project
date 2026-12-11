using Avalonia.Controls;
using Avalonia.Interactivity;
using ListLink.Desktop.Services;

namespace ListLink.Desktop.Views;

public partial class ReceivePaymentConfirmationWindow : Window
{
    public ReceivePaymentConfirmationWindow()
    {
        InitializeComponent();
    }

    public ReceivePaymentConfirmationWindow(ListingRow listing)
    {
        InitializeComponent();
        ListingText.Text = $"{listing.BuyerName} · {listing.ReceiptNumber}\nOutstanding balance: ₱{listing.Balance:N2}";
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
    private void OnConfirm(object? sender, RoutedEventArgs e) => Close(true);
}
