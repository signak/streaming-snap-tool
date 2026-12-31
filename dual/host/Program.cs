using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;

internal static partial class Program
{
    private const int WmHotkey = 0x0312;
    private const int MaxWire = 50 * 1024 * 1024, MaxPng = 36 * 1024 * 1024;
    private static readonly Stream Input = Console.OpenStandardInput(), Output = Console.OpenStandardOutput();
    private static readonly object Gate = new();
    private static int current, number;
    private static long deadline;
    private static string? captureDirectory;

    [STAThread]
    static int Main(string[] args)
    {
        if (args is ["--tray"]) return RunTray();
        if (args is ["--check-capture-folder"]) return CheckCaptureFolder();
        if (args.Length == 1 && args[0] == "--settings")
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using var form = new SettingsForm();
            Application.Run(form);
            return 0;
        }
        if (args.Length == 1 && args[0] == "--check-settings-ui")
        {
            ApplicationConfiguration.Initialize();
            Settings? applied = null;
            var sample = new Settings("Pause", Path.Combine(Path.GetPathRoot(Path.GetTempPath())!, @"Example\Pictures\ライブSS"));
            using var form = new SettingsForm(next => { applied = next; return null; }, sample)
                { Opacity = 0, ShowInTaskbar = false };
            form.Show();
            form.PerformLayout();
            using var image = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
            form.Controls[0].DrawToBitmap(image, form.ClientRectangle);
            string? outputDir = Environment.GetEnvironmentVariable("STREAMSNAP_UI_TEST_DIR");
            if (outputDir is not null) image.Save(Path.Combine(outputDir, "host-settings.png"));
            bool input = form.CheckKeyInput();
            form.AcceptButton!.PerformClick();
            bool save = applied == sample;
            bool compact = SnapUi.CheckCompactFooter(form, outputDir, "host-settings-compact.png");
            bool shortcut = ChordFromKeys(Keys.Pause) == "Pause" &&
                ChordFromKeys(Keys.Control | Keys.Shift | Keys.F9) == "Ctrl+Shift+F9" &&
                ChordFromKeys(Keys.PrintScreen) == "PrtScr" &&
                ChordFromKeys(Keys.A) is null && ChordFromKeys(Keys.F12) is null;
            bool icon = SnapUi.AppIcon.Width >= 16;
            Send(new { type = "ui", width = image.Width, height = image.Height, shortcut, icon, input, save, compact });
            return shortcut && icon && input && save && compact ? 0 : 1;
        }
        if (args.Length == 1 && args[0] == "--check-live-settings") return CheckLiveSettings();
        bool test = args.Length == 1 && args[0] == "--protocol-test";
        bool linkedCheck = args is ["--check-linked-host"];
        bool check = args.Length == 1 && args[0] == "--check-hotkey";
        if (args.Length == 2 && args[0] == "--check-key")
        {
            if (!TryChord(args[1],out uint modifiers,out uint virtualKey)) return 2;
            Send(new { type = "key", modifiers, virtualKey });
            return 0;
        }
        if (!test && !check && !linkedCheck && (args.Length == 0 ||
            !Regex.IsMatch(args[0], @"\Achrome-extension://[a-p]{32}/\z") || !StoreIdentity.AcceptsOrigin(args[0]))) return 2;
        int activeId = 0;
        HostControl? control = null;
        try
        {
            control = test || check ? null : StartLinkedControl();
            if (!test && !check && control is null)
            {
                Send(new { type = "error", message = "Windowsホストは別のChrome接続で使用中です。" });
                return 1;
            }
            Settings settings;
            try
            {
                settings = linkedCheck
                    ? new Settings("Ctrl+Alt+Shift+F10", Path.Combine(Path.GetTempPath(), "streamsnap-link-check"))
                    : test || check ? Defaults() : LoadSettings();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                Send(new { type = "error", message = "設定が読み込めません。設定画面で見直してください。" });
                return 1;
            }
            if (!TryChord(settings.Key, out uint mods, out uint key)) return 2;
            if (!test)
            {
                if (RegisterHotKey(IntPtr.Zero, 1, mods, key)) activeId = 1;
                if (activeId == 0)
                {
                    Send(new { type = "error", message = settings.Key + " を登録できません。Windows エラー " + Marshal.GetLastWin32Error() });
                    if (check || linkedCheck) return 1;
                }
            }
            if (check) { Send(new { type = "ready" }); return 0; }
            string output = test
                ? Path.Combine(Path.GetTempPath(), "stream-snap-protocol-" + Guid.NewGuid().ToString("N"))
                : settings.OutputFolder;
            if (test)
            {
                Send(new { type = "ready", folder = output });
                ReadRequests(output, true);
                return 0;
            }
            ApplicationConfiguration.Initialize();
            if (activeId != 0) Send(new { type = "ready", key = settings.Key, folder = settings.OutputFolder });
            var reader = Task.Run(() => ReadRequests(output, false, control));
            using var menu = new ContextMenuStrip();
            using var tray = CreateTray(menu, () => OpenTraySettings(next =>
            {
                var error = ApplyLiveSettings(next, ref settings, ref activeId, SaveSettings);
                if (error is null) Send(new { type = "ready", key = settings.Key, folder = settings.OutputFolder });
                return error;
            }, () => control!.StopRequested || reader.IsCompleted), async () =>
            {
                try { await HostControl.StopAsync(HostControl.ExePath, linked: false); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                finally { control!.RequestStop(); }
            });
            tray.Visible = !linkedCheck;
            while (!reader.IsCompleted && !control!.StopRequested)
            {
                while (!control.StopRequested && PeekMessage(out var msg, IntPtr.Zero, 0, 0, 1))
                {
                    if (msg.Id == 0x0012) return 0;
                    if (msg.Id == WmHotkey && activeId != 0 && msg.WParam == (nuint)activeId) StartCapture(settings.OutputFolder);
                    else { TranslateMessage(ref msg); DispatchMessage(ref msg); }
                }
                Thread.Sleep(15);
            }
            if (reader.IsCompleted) reader.GetAwaiter().GetResult();
            lock (Gate) { } // Finish an on-disk write before exiting.
            return 0;
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(ex.GetType().Name);
            return 1;
        }
        finally
        {
            if (activeId != 0) UnregisterHotKey(IntPtr.Zero, activeId);
            control?.Dispose();
        }
    }

    private static void StartCapture(string? directory = null)
    {
        lock (Gate)
        {
            if (current != 0 && Environment.TickCount64 < deadline) return;
            captureDirectory = directory;
            current = ++number;
            deadline = Environment.TickCount64 + 30_000;
            Send(new { type = "capture", id = current });
        }
    }

    private static void ReadRequests(string directory, bool test, HostControl? control = null)
    {
        var prefix = new byte[4];
        while (true)
        {
            int first = Input.ReadByte();
            if (first < 0) return;
            prefix[0] = (byte)first;
            Input.ReadExactly(prefix.AsSpan(1));
            int length = BinaryPrimitives.ReadInt32LittleEndian(prefix);
            if (length <= 0 || length > MaxWire) throw new InvalidDataException("Native message length");
            var data = new byte[length];
            Input.ReadExactly(data);
            using var json = JsonDocument.Parse(data);
            var msg = json.RootElement;
            if (msg.ValueKind != JsonValueKind.Object || !msg.TryGetProperty("type", out var kind) ||
                kind.ValueKind != JsonValueKind.String) continue;
            if (test && kind.GetString() == "trigger") { StartCapture(); continue; }
            lock (Gate)
            {
                if (control?.StopRequested == true) return;
                if (!msg.TryGetProperty("id", out var prop) || prop.ValueKind != JsonValueKind.Number ||
                    !prop.TryGetInt32(out int id) || id != current || current == 0 || Environment.TickCount64 >= deadline) continue;
                try
                {
                    if (kind.GetString() == "captureError")
                    {
                        var reason = msg.TryGetProperty("message", out var value) && value.ValueKind == JsonValueKind.String
                            ? value.GetString() ?? "" : "";
                        Send(new { type = "error", message = reason.Length <= 200 ? reason : reason[..200] });
                    }
                    else if (kind.GetString() == "image")
                    {
                        string name = SavePng(captureDirectory ?? directory, msg);
                        Send(new { type = "saved", name });
                    }
                    else continue;
                }
                catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or FormatException or
                    KeyNotFoundException or IOException or UnauthorizedAccessException)
                {
                    Send(new { type = "error", message = "PNGを保存できません: " + ex.GetType().Name });
                }
                finally { current = 0; }
            }
        }
    }

    private static string SavePng(string directory, JsonElement msg)
    {
        var image = Convert.FromBase64String(msg.GetProperty("png").GetString() ?? "");
        int width = msg.GetProperty("width").GetInt32(), height = msg.GetProperty("height").GetInt32();
        ReadOnlySpan<byte> signature = [137,80,78,71,13,10,26,10];
        ReadOnlySpan<byte> end = [0,0,0,0,73,69,78,68,174,66,96,130];
        if (image.Length < 45 || image.Length > MaxPng || !image.AsSpan(0,8).SequenceEqual(signature) ||
            !image.AsSpan(12,4).SequenceEqual("IHDR"u8) || !image.AsSpan(^12).SequenceEqual(end) ||
            width <= 0 || width > 3840 || height <= 0 || height > 2160 ||
            BinaryPrimitives.ReadInt32BigEndian(image.AsSpan(16,4)) != width ||
            BinaryPrimitives.ReadInt32BigEndian(image.AsSpan(20,4)) != height)
            throw new InvalidDataException("PNG header / dimensions");
        using var destination = new CaptureFolder(directory);
        string name = $"stream-{DateTime.Now:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.png";
        string path = Path.Combine(destination.PathName, name), tmp = path + ".tmp";
        bool created = false;
        try
        {
            using (var output = new FileStream(tmp, FileMode.CreateNew))
            {
                CheckCapturePath(output.SafeFileHandle, tmp);
                created = true;
                output.Write(image);
                output.Flush(true);
            }
            File.Move(tmp, path);
            created = false;
        }
        finally { if (created) File.Delete(tmp); }
        return name;
    }

    private static void Send<T>(T message)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(message);
        Span<byte> prefix = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(prefix, data.Length);
        lock (Gate) { Output.Write(prefix); Output.Write(data); Output.Flush(); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public IntPtr Hwnd; public uint Id; public nuint WParam;
        public nint LParam; public uint Time; public int X, Y; public uint Private;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr wnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr wnd, int id);
    [DllImport("user32.dll", EntryPoint = "PeekMessageW")]
    private static extern bool PeekMessage(out Message msg, IntPtr wnd, uint min, uint max, uint remove);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref Message msg);
    [DllImport("user32.dll", EntryPoint = "DispatchMessageW")] private static extern IntPtr DispatchMessage(ref Message msg);
}
