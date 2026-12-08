namespace ListLink.Desktop.Data;

public static class DatabasePath
{
    public static string GetPath()
    {
        var overridePath = Environment.GetEnvironmentVariable("LISTLINK_DB_PATH");
        if (!string.IsNullOrWhiteSpace(overridePath)) return Path.GetFullPath(overridePath);
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ListLinkDAD");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, "listlink.db");
    }
}
