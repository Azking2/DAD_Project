using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ListLink.Desktop.ViewModels;
using ListLink.Desktop.Views;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace ListLink.Desktop;

public partial class App : Application
{
    public static IServiceProvider Services { get; set; } = null!;
    public static WebApplication? MobileApi { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainViewModel(
                    Services.GetRequiredService<ListLink.Desktop.Services.ListingService>(),
                    Services.GetRequiredService<ListLink.Desktop.Services.PaymentService>())
            };
            desktop.Exit += (_, _) => MobileApi?.StopAsync().GetAwaiter().GetResult();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
