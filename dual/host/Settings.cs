using System.Text.Json;

internal static partial class Program
{
    private static string ConfigFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StreamingSnapTool");
    private static string ConfigPath => Path.Combine(ConfigFolder, "settings.json");
    private sealed record Settings(string Key, string OutputFolder);
    private static Settings Defaults() => new("Ctrl+Shift+F9", Path.Combine(ConfigFolder, "captures"));

    private static Settings LoadSettings()
    {
        if (!File.Exists(ConfigPath)) return Defaults();
        var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(ConfigPath))
            ?? throw new InvalidDataException("Settings");
        if (!TryChord(settings.Key, out _, out _) || !LocalFolder(settings.OutputFolder))
            throw new InvalidDataException("Settings");
        return settings;
    }

    private static bool LocalFolder(string? path)
    {
        if (path is null || path.Length < 3 || !char.IsAsciiLetter(path[0]) ||
            path[1] != ':' || path[2] != '\\' || !Path.IsPathFullyQualified(path)) return false;
        try
        {
            var normalized = Path.GetFullPath(path);
            var root = Path.GetPathRoot(normalized);
            if (root is null || new DriveInfo(root).DriveType != DriveType.Fixed) return false;
            for (DirectoryInfo? dir = new(normalized); dir is not null; dir = dir.Parent)
                if (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint) != 0) return false;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }

    internal static bool TryChord(string? value, out uint modifiers, out uint key)
    {
        modifiers = 0x4000;
        key = 0;
        var parts = value?.Split('+', StringSplitOptions.TrimEntries);
        if (parts is null || parts.Length is < 1 or > 4) return false;
        foreach (var token in parts.AsSpan(0,parts.Length-1))
        {
            uint bit = token.ToUpperInvariant() switch { "ALT"=>1u, "CTRL"=>2u, "SHIFT"=>4u, _=>0u };
            if (bit == 0 || (modifiers & bit) != 0) return false;
            modifiers |= bit;
        }
        string k = parts[^1].ToUpperInvariant();
        if (k == "PAUSE") key = 0x13;
        else if (k is "PRTSCR" or "PRINTSCREEN") key = 0x2c;
        else if (k.StartsWith('F') && uint.TryParse(k.AsSpan(1), out var f) && f is >=1 and <=24 and not 12) key = 0x6f + f;
        else if ((modifiers & 3) != 0 && k.Length == 1 && char.IsAsciiLetterOrDigit(k[0])) key = k[0];
        return key != 0;
    }

    private static void SaveSettings(Settings settings)
    {
        Directory.CreateDirectory(ConfigFolder);
        string tmp = Path.Combine(ConfigFolder, ".settings-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var file = new FileStream(tmp,FileMode.CreateNew))
            {
                JsonSerializer.Serialize(file,settings);
                file.Flush(true);
            }
            File.Move(tmp,ConfigPath,overwrite:true);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }


}