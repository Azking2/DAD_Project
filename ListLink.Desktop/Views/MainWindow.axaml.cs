using Avalonia.Controls;
using ListLink.Desktop.ViewModels;

namespace ListLink.Desktop.Views;

public partial class MainWindow : Window
{
    private void OnExitClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Close();

    public MainWindow()
    {
        InitializeComponent();
        Opened += async (_, _) =>
        {
            if (DataContext is MainViewModel viewModel) await viewModel.InitializeAsync();
        };
    }
}
