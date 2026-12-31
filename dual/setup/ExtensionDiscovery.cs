using System.Security;
using System.Text.Json;

internal static class ExtensionDiscovery
{
    internal static string ChromeData => Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "Google", "Chrome", "User Data");

    internal static string[] Find(string root)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (!Directory.Exists(root)) return [];
        foreach (string profile in Directory.EnumerateDirectories(root))
        {
            string name = Path.GetFileName(profile);
            if (name != "Default" && !name.StartsWith("Profile ", StringComparison.Ordinal)) continue;
            foreach (string file in new[] { "Secure Preferences", "Preferences" })
            {
                using var doc = Read(Path.Combine(profile, file));
                var settings = Property(Property(doc?.RootElement ?? default, "extensions"), "settings");
                if (settings.ValueKind != JsonValueKind.Object) continue;
                foreach (var candidate in settings.EnumerateObject())
                {
                    if (!Registration.ValidId(candidate.Name) || ids.Contains(candidate.Name)) continue;
                    var path = Property(candidate.Value, "path");
                    if (path.ValueKind != JsonValueKind.String || path.GetString() is not { Length: > 0 } value) continue;
                    try
                    {
                        if (Path.IsPathFullyQualified(value))
                        {
                            if (IsTarget(Path.Combine(value, "manifest.json"))) ids.Add(candidate.Name);
                        }
                        else
                        {
                            string basePath = Path.Combine(profile, "Extensions", candidate.Name);
                            string install = Path.GetFullPath(Path.Combine(profile, "Extensions", value));
                            if (install.StartsWith(basePath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                                && IsTarget(Path.Combine(install, "manifest.json"))) ids.Add(candidate.Name);
                        }
                    }
                    catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException or SecurityException) { }
                }
            }
        }
        return ids.Order(StringComparer.Ordinal).ToArray();
    }

    private static JsonDocument? Read(string path)
    {
        try
        {
            using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return JsonDocument.Parse(input);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or SecurityException) { return null; }
    }

    private static bool IsTarget(string manifest)
    {
        using var doc = Read(manifest);
        var root = doc?.RootElement ?? default;
        return (Text(Property(root, "name")) is "Streaming Snap Tool" or "ライブSS撮影ツール")
            && Text(Property(Property(root, "background"), "service_worker")) == "worker.js"
            && Text(Property(Property(root, "action"), "default_popup")) == "popup.html"
            && Property(Property(root, "commands"), "capture-frame").ValueKind == JsonValueKind.Object
            && Property(root, "optional_permissions") is { ValueKind: JsonValueKind.Array } permissions
            && permissions.EnumerateArray().Any(p => Text(p) == "nativeMessaging");
    }

    private static JsonElement Property(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(name, out var value) ? value : default;
    private static string? Text(JsonElement node) => node.ValueKind == JsonValueKind.String ? node.GetString() : null;
}
