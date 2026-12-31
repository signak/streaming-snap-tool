using Microsoft.Win32;
using System.Text.Json;
using System.Text.RegularExpressions;

internal sealed class Registration(string root, string registryPath, string? storeId = null)
{
    private const string Host = "jp.streaming_snap_tool.app";
    internal const string ChromePath = @"Software\Google\Chrome\NativeMessagingHosts\" + Host;
    private static readonly RegistryView[] Views = [RegistryView.Registry32, RegistryView.Registry64];
    internal string? StoreId => storeId;
    internal bool AcceptsId(string id) => ValidId(id) && (storeId is null || id == storeId);
    internal string Exe => Path.Combine(root, "dist", "host", "StreamSnapHost.exe");
    internal string Manifest => Path.Combine(root, "dist", "native-host.json");
    internal static bool ValidId(string id) => Regex.IsMatch(id, @"\A[a-p]{32}\z");
    internal sealed record State(bool Registered, string? Other, bool MissingOther = false);

    private bool Owns(RegistryKey? key, object? value) => value is string path &&
        key!.GetValueKind("") == RegistryValueKind.String &&
        string.Equals(path, Manifest, StringComparison.OrdinalIgnoreCase);
    private static object? DefaultValue(RegistryKey? key) =>
        key?.GetValue("", null, RegistryValueOptions.DoNotExpandEnvironmentNames);

    internal State Read()
    {
        bool registered = false, conflict = false;
        string? other = null;
        bool missing = false;
        foreach (var view in Views)
        {
            using var hive = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, view);
            using var key = hive.OpenSubKey(registryPath);
            var value = DefaultValue(key);
            if (value is null) continue;
            if (Owns(key, value)) { registered = true; continue; }
            string label = value is string { Length: > 0 } path ? path : "（登録値の形式が異なります）";
            if (other is null)
            {
                other = label;
                missing = key!.GetValueKind("") == RegistryValueKind.String && InstallMissing(label);
            }
            else if (!SameManifest(key, value, other))
                conflict = true;
        }
        return new State(registered, other, missing && !registered && !conflict);
    }

    private static bool SameManifest(RegistryKey? key, object? value, string expected) =>
        value is string path && key!.GetValueKind("") == RegistryValueKind.String &&
        string.Equals(path, expected, StringComparison.OrdinalIgnoreCase);

    private static bool InstallMissing(string manifest)
    {
        if (manifest.Length < 3 || !char.IsAsciiLetter(manifest[0]) || manifest[1] != ':' ||
            manifest[2] != Path.DirectorySeparatorChar || !Path.IsPathFullyQualified(manifest)) return false;
        try
        {
            if (!string.Equals(Path.GetFullPath(manifest), manifest, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(Path.GetFileName(manifest), "native-host.json", StringComparison.OrdinalIgnoreCase) ||
                new DriveInfo(Path.GetPathRoot(manifest)!).DriveType != DriveType.Fixed) return false;
            string? dist = Path.GetDirectoryName(manifest);
            if (!string.Equals(Path.GetFileName(dist), "dist", StringComparison.OrdinalIgnoreCase) ||
                Path.GetDirectoryName(dist) is not { } install) return false;
            try { _ = File.GetAttributes(install); return false; }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return true; }
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException or System.Security.SecurityException)
        { return false; }
    }

    internal void ClearMissing(string expected)
    {
        var state = Read();
        if (!state.MissingOther || !string.Equals(state.Other, expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("登録先が変わりました。ツールを開き直してください。");
        foreach (var view in Views)
        {
            using var hive = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, view);
            using var key = hive.OpenSubKey(registryPath, writable: true);
            var value = DefaultValue(key);
            if (value is null) continue;
            if (!SameManifest(key, value, expected) || !InstallMissing(expected))
                throw new InvalidOperationException("登録先が変わりました。ツールを開き直してください。");
            key!.DeleteValue("", false);
        }
        if (Read() != new State(false, null)) throw new IOException("旧登録の解除を確認できません。");
    }

    internal string? ReadId()
    {
        if (!File.Exists(Manifest)) return null;
        using var doc = JsonDocument.Parse(File.ReadAllText(Manifest));
        var j = doc.RootElement;
        if (j.ValueKind == JsonValueKind.Object && TextIs("name", Host) && TextIs("type", "stdio") &&
            TextIs("path", Exe, StringComparison.OrdinalIgnoreCase) &&
            j.TryGetProperty("description", out var description) && description.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(description.GetString()) &&
            j.TryGetProperty("allowed_origins", out var origins) && origins.ValueKind == JsonValueKind.Array &&
            origins.GetArrayLength() == 1 && origins[0].ValueKind == JsonValueKind.String)
        {
            const string prefix = "chrome-extension://";
            string origin = origins[0].GetString()!;
            if (origin.Length == prefix.Length + 33 &&
                origin.StartsWith(prefix, StringComparison.Ordinal) && origin.EndsWith('/') &&
                ValidId(origin[prefix.Length..^1])) return origin[prefix.Length..^1];
        }
        throw new InvalidDataException("既存のホスト設定ファイルがこの展開先と一致しません。");

        bool TextIs(string name, string value, StringComparison compare = StringComparison.Ordinal) =>
            j.TryGetProperty(name, out var s) && s.ValueKind == JsonValueKind.String &&
            string.Equals(s.GetString(), value, compare);
    }

    internal void Register(string id)
    {
        if (!ValidId(id)) throw new InvalidDataException("Chromeに表示された32文字の拡張機能IDを入力してください。");
        if (!AcceptsId(id)) throw new InvalidDataException("公開版はChromeウェブストアの公式拡張機能IDのみ登録できます。");
        if (!File.Exists(Exe)) throw new InvalidDataException("ZIPをすべて展開し、展開先からツールを開いてください。");
        var state = Read();
        if (state.Other is not null) throw new InvalidOperationException("別の登録があるため上書きしません。");
        string? old = ReadId();
        if (state.Registered && old is not null && old != id)
            throw new InvalidOperationException("IDを変えるには、先に「登録を解除」を押してください。");
        if (old != id)
        {
            var data = new {name = Host, description = "Streaming Snap local app", path = Exe, type = "stdio",
                allowed_origins = new[] { $"chrome-extension://{id}/" }};
            string staging = Manifest + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var output = new FileStream(staging, FileMode.CreateNew))
                {
                    JsonSerializer.Serialize(output, data, new JsonSerializerOptions { WriteIndented = true });
                    output.Flush(true);
                }
                File.Move(staging, Manifest, overwrite: old is not null);
            }
            finally { File.Delete(staging); }
        }
        if (Read().Other is not null) throw new InvalidOperationException("別の登録があるため上書きしません。");
        using var hive = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        using var key = hive.CreateSubKey(registryPath);
        var latest = DefaultValue(key);
        if (latest is not null && !Owns(key, latest)) throw new InvalidOperationException("別の登録があるため上書きしません。");
        key.SetValue("", Manifest, RegistryValueKind.String);
        if (Read() is not { Registered: true, Other: null }) throw new IOException("登録を確認できません。");
    }

    internal void Remove()
    {
        if (Read().Other is not null) throw new InvalidOperationException("別の登録があるため解除しません。");
        foreach (var view in Views)
        {
            using var hive = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, view);
            using var key = hive.OpenSubKey(registryPath, writable: true);
            if (Owns(key, DefaultValue(key))) key!.DeleteValue("", false);
        }
        if (Read().Registered) throw new IOException("登録を解除できません。");
    }
}