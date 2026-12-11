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

        if (string.Equals(Environment.GetEnvironmentVariable("LISTLINK_ENABLE_MOBILE_API"), "true", StringComparison.OrdinalIgnoreCase))
        {
            var url = Environment.GetEnvironmentVariable("LISTLINK_API_URL") ?? "http://0.0.0.0:5097";
            App.MobileApi = MobileApiHost.StartAsync(databasePath, url).GetAwaiter().GetResult();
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
