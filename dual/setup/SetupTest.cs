using Microsoft.Win32;
using System.Text.Json;

internal static partial class Program
{
    private static int SelfTest()
    {
        string token = Guid.NewGuid().ToString("N");
        string root = Path.Combine(Path.GetTempPath(), "streamsnap-setup-" + token);
        string path = @"Software\StreamingSnapTool.SetupTest." + token;
        var entry = new Registration(root, path);
        using var hive = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        try
        {
            string hostDir = Path.GetDirectoryName(entry.Exe)!;
            Directory.CreateDirectory(hostDir);
            File.WriteAllText(entry.Exe, "simulated host");
            using (var key = hive.CreateSubKey(path)) key.SetValue("keep", "unchanged");
            string id = new('a', 32), replacement = new('b', 32);
            bool invalid = Reject<InvalidDataException>(() => entry.Register("invalid")) && !entry.Read().Registered;
            entry.Register(id);
            entry.Register(id);
            bool registered = entry.Read().Registered && entry.ReadId() == id;
            bool rejectDifferentId = Reject<InvalidOperationException>(() => entry.Register(replacement)) && entry.ReadId() == id;
            entry.Remove();
            entry.Remove();
            bool removed = !entry.Read().Registered && entry.ReadId() == id && File.Exists(entry.Exe);
            entry.Register(replacement);
            bool registeredAgain = entry.Read().Registered && entry.ReadId() == replacement;
            entry.Remove();
            using (var key = hive.OpenSubKey(path, true)!) key.SetValue("", "foreign");
            bool conflict = Reject<InvalidOperationException>(() => entry.Register(id)) &&
                Reject<InvalidOperationException>(entry.Remove) && entry.Read().Other == "foreign" && entry.ReadId() == replacement;
            using var preservedKey = hive.OpenSubKey(path);
            bool preserved = (string?)preservedKey?.GetValue("keep") == "unchanged";
            string manifest = File.ReadAllText(entry.Manifest);
            File.WriteAllText(entry.Manifest, manifest.Replace($"chrome-extension://{replacement}/", "chrome-extension://"));
            bool rejectShortOrigin = Reject<InvalidDataException>(() => entry.ReadId());
            var missing = System.Text.Json.Nodes.JsonNode.Parse(manifest)!.AsObject();
            missing.Remove("description");
            File.WriteAllText(entry.Manifest, missing.ToJsonString());
            bool rejectMissingDescription = Reject<InvalidDataException>(() => entry.ReadId());
            File.WriteAllText(entry.Manifest, manifest);
            using (var key = hive.OpenSubKey(path, true)!) key.DeleteValue("", false);
            entry.Register(replacement);
            using var form = new SetupWindow(entry) { Opacity = 0, ShowInTaskbar = false };
            form.Show();
            form.PerformLayout();
            using var image = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
            form.Controls[0].DrawToBitmap(image, form.ClientRectangle);
            string? outputDir = Environment.GetEnvironmentVariable("STREAMSNAP_UI_TEST_DIR");
            if (outputDir is not null) image.Save(Path.Combine(outputDir, "setup-settings.png"));
            var controls = Descendants(form).ToArray();
            var idField = controls.OfType<TextBox>().Single(c => c.AccessibleName == "Chrome拡張機能ID");
            var registerButton = controls.OfType<Button>().Single(c => c.Text == "登録する");
            var removeButton = controls.OfType<Button>().Single(c => c.Text == "登録を解除");
            bool registrationGroup = idField.Parent!.Parent == registerButton.Parent!.Parent &&
                idField.Parent.Parent == removeButton.Parent!.Parent && registerButton.Visible && removeButton.Visible;
            var registerStatus = controls.OfType<Label>().Single(c => c.AccessibleName == "登録状況");
            var hostStatus = controls.OfType<Label>().Single(c => c.AccessibleName == "ホストの起動状況");
            var red = Color.FromArgb(179, 26, 34);
            bool statusGroup = registerStatus.Parent == hostStatus.Parent && registerStatus.Text == "登録: 登録済み" &&
                hostStatus.Text == "撮影ホスト: 未起動" &&
                (SystemInformation.HighContrast || (hostStatus.ForeColor == red && registerStatus.ForeColor != red));
            var start = controls.OfType<Button>().Single(c => c.Text == "起動");
            var stop = controls.OfType<Button>().Single(c => c.Text == "終了");
            var hostCard = start.Parent!.Parent!;
            var registrationCard = idField.Parent!.Parent!;
            var stateCard = hostStatus.Parent!;
            var viewport = (Panel)stateCard.Parent!.Parent!;
            var visible = viewport.RectangleToScreen(viewport.ClientRectangle);
            bool initialLayout = stateCard.Parent == registrationCard.Parent &&
                registrationCard.Parent == hostCard.Parent && hostCard == stop.Parent!.Parent &&
                stateCard.Top < registrationCard.Top && registrationCard.Top < hostCard.Top &&
                !viewport.VerticalScroll.Visible && !viewport.HorizontalScroll.Visible &&
                new[] {stateCard, registrationCard, hostCard}.All(card => visible.Contains(card.RectangleToScreen(card.ClientRectangle)));
            bool introduction = controls.OfType<Label>().Any(c =>
                c.Text == "Chromeが非アクティブの状態でも撮影ホットキーを有効にするため、連係情報をレジストリに登録・解除します。");
            bool compact = SnapUi.CheckCompactFooter(form, outputDir, "setup-settings-compact.png", minButtons: 1);
            entry.Remove();
            using var unregistered = new SetupWindow(entry);
            var noRegistration = Descendants(unregistered).OfType<Label>().Single(c => c.AccessibleName == "登録状況");
            bool missingRed = noRegistration.Text == "登録: 未登録" &&
                (SystemInformation.HighContrast || noRegistration.ForeColor == red);
            using var active = HostControl.TryStart(entry.Exe, linked: false);
            using var standby = new SetupWindow(entry);
            var standbyStatus = Descendants(standby).OfType<Label>().Single(c => c.AccessibleName == "ホストの起動状況");
            bool standbyNotRed = active is not null && standbyStatus.Text == "撮影ホスト: 待機中" &&
                (SystemInformation.HighContrast || standbyStatus.ForeColor != red);
            static IEnumerable<Control> Descendants(Control container)
            {
                foreach (Control child in container.Controls)
                {
                    yield return child;
                    foreach (var descendant in Descendants(child)) yield return descendant;
                }
            }
            bool rendered = image.Width >= 600 && form.Icon is { Width: >= 16 };
            bool closed = false;
            form.FormClosed += (_, _) => closed = true;
            form.CancelButton!.PerformClick();
            bool closeWorks = closed && form.IsDisposed;
            bool discovers = DiscoveryTest(root, id, replacement);
            string previousRoot = Path.Combine(root, "previous-install");
            string previous = Path.Combine(previousRoot, "dist", "native-host.json");
            using (var key = hive.OpenSubKey(path, true)!) key.SetValue("", previous);
            using var missingSetup = new SetupWindow(entry, () => [id]) { Opacity = 0, ShowInTaskbar = false };
            missingSetup.Show();
            var missingButtons = Descendants(missingSetup).OfType<Button>().ToArray();
            var detectedField = Descendants(missingSetup).OfType<TextBox>().Single(c => c.AccessibleName == "Chrome拡張機能ID");
            var waitForDetection = System.Diagnostics.Stopwatch.StartNew();
            while (detectedField.Text != id && waitForDetection.ElapsedMilliseconds < 2000)
            {
                Application.DoEvents();
                Thread.Sleep(10);
            }
            bool missingRecoveryUi = detectedField.Text == id && missingButtons.Single(c => c.Text == "Chromeから取得").Enabled &&
                !missingButtons.Single(c => c.Text == "登録する").Enabled &&
                missingButtons.Single(c => c.Text == "旧登録を解除").Enabled;
            missingSetup.Close();
            Directory.CreateDirectory(previousRoot);
            bool preservesExisting = !entry.Read().MissingOther &&
                Reject<InvalidOperationException>(() => entry.ClearMissing(previous)) && entry.Read().Other == previous;
            Directory.Delete(previousRoot);
            bool rejectsDifferent = Reject<InvalidOperationException>(() => entry.ClearMissing(previous + ".wrong"));
            entry.ClearMissing(previous);
            bool clearsOnlyMissing = entry.Read() == new Registration.State(false, null) &&
                (string?)preservedKey?.GetValue("keep") == "unchanged" && entry.ReadId() == replacement;
            entry.Register(id);
            bool registersAfterRecovery = entry.Read().Registered && entry.ReadId() == id;
            entry.Remove();
            var storeEntry = new Registration(root, path, id);
            bool officialIdOnly = Reject<InvalidDataException>(() => storeEntry.Register(replacement)) &&
                !storeEntry.Read().Registered;
            storeEntry.Register(id);
            officialIdOnly &= storeEntry.Read().Registered && storeEntry.ReadId() == id;
            storeEntry.Remove();
            var checks = new[] { invalid, registered, rejectDifferentId, removed, registeredAgain, conflict, preserved, rejectShortOrigin, rejectMissingDescription, rendered, closeWorks, discovers, compact, registrationGroup, statusGroup, missingRed, standbyNotRed, initialLayout, introduction, officialIdOnly, missingRecoveryUi, preservesExisting, rejectsDifferent, clearsOnlyMissing, registersAfterRecovery };
            Console.WriteLine(JsonSerializer.Serialize(new { builtWithStoreId = StoreIdentity.ExtensionId is not null, invalid, registered, rejectDifferentId, removed, registeredAgain, conflict, preserved, rejectShortOrigin, rejectMissingDescription, rendered, closeWorks, discovers, compact, registrationGroup, statusGroup, missingRed, standbyNotRed, initialLayout, introduction, officialIdOnly, missingRecoveryUi, preservesExisting, rejectsDifferent, clearsOnlyMissing, registersAfterRecovery }));
            return checks.All(ok => ok) ? 0 : 1;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally
        {
            hive.DeleteSubKey(path, false);
            File.Delete(entry.Manifest);
            File.Delete(entry.Exe);
            string host = Path.GetDirectoryName(entry.Exe)!;
            if (Directory.Exists(host)) Directory.Delete(host);
            if (Directory.Exists(Path.Combine(root, "dist"))) Directory.Delete(Path.Combine(root, "dist"));
            if (Directory.Exists(root)) Directory.Delete(root);
        }
    }

    private static bool DiscoveryTest(string root, string id, string another)
    {
        string data = Path.Combine(root, "test-chrome");
        string profile = Path.Combine(data, "Default");
        string unpacked = Path.Combine(root, "unpacked");
        string stored = Path.Combine(profile, "Extensions", another, "0.5.2_0");
        string pref = Path.Combine(profile, "Secure Preferences");
        string first = Path.Combine(unpacked, "manifest.json");
        string second = Path.Combine(stored, "manifest.json");
        const string manifest = """
            {"name":"ライブSS撮影ツール","background":{"service_worker":"worker.js"},"action":{"default_popup":"popup.html"},
             "commands":{"capture-frame":{}},"optional_permissions":["nativeMessaging"]}
            """;
        try
        {
            Directory.CreateDirectory(unpacked);
            Directory.CreateDirectory(stored);
            File.WriteAllText(first, manifest);
            File.WriteAllText(second, """{"name":"Streaming Snap Tool"}""");
            File.WriteAllText(pref, JsonSerializer.Serialize(new
            {
                extensions = new { settings = new Dictionary<string, object> {
                    [id] = new { path = unpacked }, [another] = new { path = Path.Combine(another, "0.5.2_0") } } }
            }));
            bool single = ExtensionDiscovery.Find(data).SequenceEqual([id]);
            File.WriteAllText(second, manifest.Replace("ライブSS撮影ツール", "Streaming Snap Tool", StringComparison.Ordinal));
            bool multiple = ExtensionDiscovery.Find(data).SequenceEqual([id, another]);
            File.WriteAllText(pref, "{");
            return single && multiple && ExtensionDiscovery.Find(data).Length == 0;
        }
        finally
        {
            File.Delete(pref);
            File.Delete(first);
            File.Delete(second);
            foreach (string dir in new[] { unpacked, stored, Path.GetDirectoryName(stored)!,
                Path.Combine(profile, "Extensions"), profile, data })
                if (Directory.Exists(dir)) Directory.Delete(dir);
        }
    }

    private static bool Reject<T>(Action action) where T : Exception
    {
        try { action(); return false; } catch (T) { return true; }
    }
}