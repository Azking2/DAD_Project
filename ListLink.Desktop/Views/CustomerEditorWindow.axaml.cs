using Avalonia.Controls;
using Avalonia.Interactivity;
using ListLink.Desktop.Domain;

namespace ListLink.Desktop.Views;

public partial class CustomerEditorWindow : Window
{
    public CustomerEditorWindow() : this(null) { }

    public CustomerEditorWindow(Customer? customer)
    {
        InitializeComponent();
        if (customer is null)
        {
            Heading.Text = "Add customer";
            IdBox.Text = "Assigned when saved";
            CreditVerifiedBox.IsChecked = false;
            return;
        }

        Heading.Text = "Edit customer";
        IdBox.Text = customer.Id;
        NameBox.Text = customer.Name;
        AddressBox.Text = customer.Address;
        ContactBox.Text = customer.ContactNumber;
        CreditVerifiedBox.IsChecked = customer.CreditVerified;
    }

    public string? CustomerId => IdBox.Text == "Assigned when saved" ? null : IdBox.Text;
    public string CustomerName => NameBox.Text ?? "";
    public string CustomerAddress => AddressBox.Text ?? "";
    public string ContactNumber => ContactBox.Text ?? "";
    public bool CreditVerified => CreditVerifiedBox.IsChecked == true;

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);

    private void OnSave(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(CustomerName))
        {
            Feedback.Text = "Customer name is required.";
            return;
        }
        Close(true);
    }
}
