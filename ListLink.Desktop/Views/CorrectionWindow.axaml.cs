using Avalonia.Controls;
using Avalonia.Interactivity;
using ListLink.Desktop.Data;
using ListLink.Desktop.Domain;
using ListLink.Desktop.Services;
using Microsoft.EntityFrameworkCore;

namespace ListLink.Desktop.Views;

public partial class CorrectionWindow : Window
{
    private readonly IDbContextFactory<TerminalDbContext> _factory;
    public CorrectionWindow() : this(App.Services.GetService(typeof(IDbContextFactory<TerminalDbContext>)) as IDbContextFactory<TerminalDbContext>
        ?? throw new InvalidOperationException("Database unavailable.")) { }
    public CorrectionWindow(IDbContextFactory<TerminalDbContext> factory)
    {
        _factory = factory;
        InitializeComponent();
        Opened += async (_, _) => await Reload();
    }
    private async Task Reload()
    {
        try
        {
            await using var db = await _factory.CreateDbContextAsync();
            Requests.ItemsSource = await db.Corrections.AsNoTracking().Include(c => c.Transaction).ThenInclude(s => s.Items)
                .OrderByDescending(c => c.Id).ToListAsync();
        }
        catch (Exception ex) { Feedback.Text = ex.Message; }
    }
    private async void Refresh(object? sender, RoutedEventArgs e) => await Reload();
    private async void Approve(object? sender, RoutedEventArgs e) => await Review(true);
    private async void Reject(object? sender, RoutedEventArgs e) => await Review(false);
    private async Task Review(bool approve)
    {
        if (Requests.SelectedItem is not Correction row) { Feedback.Text = "Select a request first."; return; }
        try
        {
            await using var db = await _factory.CreateDbContextAsync();
            await CorrectionService.ReviewAsync(db, row.Id, approve, Key.Text ?? "");
            Key.Text = "";
            Feedback.Text = approve ? "Correction applied and recorded." : "Rejection recorded.";
            await Reload();
        }
        catch (Exception ex) { Feedback.Text = ex.Message; }
    }
}
