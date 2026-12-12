using System.Security.Cryptography;
using System.Text.Json;

namespace ListLink.Desktop.Api;

public static class MobilePairing
{
    public static string LoadOrCreateKey(string folder, Uri endpoint)
    {
        if (!endpoint.IsLoopback)
            throw new InvalidOperationException("Set LISTLINK_MOBILE_API_KEY for a LAN address.");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"android-pairing-{endpoint.Port}.json");
        if (!File.Exists(path))
        {
            var temporary = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(new
                {
                    LISTLINK_API_BASE_URL = endpoint.GetLeftPart(UriPartial.Authority),
                    LISTLINK_API_KEY = Convert.ToHexString(RandomNumberGenerator.GetBytes(32))
                }));
                try { File.Move(temporary, path); }
                catch (IOException) when (File.Exists(path)) { }
            }
            finally { File.Delete(temporary); }
        }
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        if (document.RootElement.ValueKind == JsonValueKind.Object &&
            document.RootElement.TryGetProperty("LISTLINK_API_KEY", out var property) &&
            property.ValueKind == JsonValueKind.String && property.GetString() is string key &&
            !string.IsNullOrWhiteSpace(key)) return key;
        throw new InvalidDataException("Pairing file is missing its mobile key.");
    }
}
