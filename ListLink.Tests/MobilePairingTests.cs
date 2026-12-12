using System.Text.Json;
using ListLink.Desktop.Api;
using Xunit;

namespace ListLink.Tests;

public sealed class MobilePairingTests
{
    [Fact]
    public void RestartsReuseTheKeyAndExistingLauncherFilesAreCompatible()
    {
        var folder = Directory.CreateTempSubdirectory("listlink-pairing-");
        try
        {
            var endpoint = new Uri("http://127.0.0.1:5097");
            var key = MobilePairing.LoadOrCreateKey(folder.FullName, endpoint);
            Assert.False(string.IsNullOrWhiteSpace(key));
            Assert.Equal(key, MobilePairing.LoadOrCreateKey(folder.FullName, endpoint));
            var path = Path.Combine(folder.FullName, "android-pairing-5097.json");
            using var settings = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal("http://127.0.0.1:5097", settings.RootElement.GetProperty("LISTLINK_API_BASE_URL").GetString());
            File.WriteAllText(path, """{"LISTLINK_API_KEY":"launcher-key","LISTLINK_API_BASE_URL":"http://127.0.0.1:5097"}""");
            Assert.Equal("launcher-key", MobilePairing.LoadOrCreateKey(folder.FullName, endpoint));
            Assert.Throws<InvalidOperationException>(() => MobilePairing.LoadOrCreateKey(folder.FullName, new Uri("http://0.0.0.0:5097")));
        }
        finally { folder.Delete(true); }
    }
}
