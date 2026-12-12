using Avalonia;
using ListLink.Desktop.Api;
using ListLink.Desktop.Data;
using ListLink.Desktop.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ListLink.Desktop;

internal sealed class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var services = new ServiceCollection();
        var databasePath = DatabasePath.GetPath();
        services.AddDbContextFactory<TerminalDbContext>(options =>
            options.UseSqlite($"Data Source={databasePath};Default Timeout=15;Pooling=True"));
        services.AddSingleton<ListingService>();
        services.AddSingleton<PaymentService>();
        services.AddSingleton<CustomerService>();
        App.Services = services.BuildServiceProvider();

        using (var db = App.Services.GetRequiredService<IDbContextFactory<TerminalDbContext>>().CreateDbContext())
            DatabaseInitializer.InitializeAsync(db).GetAwaiter().GetResult();

        var enabled = Environment.GetEnvironmentVariable("LISTLINK_ENABLE_MOBILE_API");
        if (enabled is null || string.Equals(enabled, "true", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var url = Environment.GetEnvironmentVariable("LISTLINK_API_URL") ?? "http://127.0.0.1:5097";
                var key = Environment.GetEnvironmentVariable("LISTLINK_MOBILE_API_KEY");
                if (string.IsNullOrWhiteSpace(key))
                {
                    var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ListLinkDAD");
                    key = MobilePairing.LoadOrCreateKey(folder, new Uri(url));
                }
                App.MobileApi = MobileApiHost.StartAsync(databasePath, url, configuredKey: key).GetAwaiter().GetResult();
                App.MobileApiStatus = $"Mobile API: listening on {url}";
            }
            catch (Exception error)
            {
                App.MobileApiStatus = $"Mobile API unavailable: {error.GetBaseException().Message}";
            }
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        if (App.MobileApi is { } api) Task.Run(() => api.StopAsync()).GetAwaiter().GetResult();
        if (App.Services is IDisposable disposable) disposable.Dispose();
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
