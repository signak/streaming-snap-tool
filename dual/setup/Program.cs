using System.Security;
using System.Text.Json;

internal static partial class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args is ["--self-test"]) return SelfTest();
        if (args is ["--self-test-lifecycle"]) return CheckHostLifecycle().GetAwaiter().GetResult();
        if (args.Length != 0) return 2;
        Application.Run(new SetupWindow(new Registration(AppContext.BaseDirectory, Registration.ChromePath, StoreIdentity.ExtensionId)));
        return 0;
    }

    private sealed class SetupWindow : Form
    {
        private readonly TextBox id = new() { MaxLength = 32, Dock = DockStyle.Top, AccessibleName = "Chrome拡張機能ID" };
        private readonly Label status = SnapUi.Label("");
        private readonly Label detection = SnapUi.Label("", secondary: true);
        private readonly Button register = SnapUi.Button("登録する", primary: true);
        private readonly Button remove = SnapUi.Button("登録を解除");
        private bool available;

        internal SetupWindow(Registration entry, Func<string[]>? findIds = null)
        {
            SnapUi.Window(this, "ライブSS撮影ツール | Windows連携の設定", new Size(780, 690));
            var close = SnapUi.Button("閉じる");
            var content = SnapUi.Page(this, SnapUi.Footer(null, close));
            content.Controls.Add(SnapUi.Label("Windows連携の設定", heading: true));
            content.Controls.Add(SnapUi.Label("Chromeが非アクティブの状態でも撮影ホットキーを有効にするため、連係情報をレジストリに登録・解除します。"));
            var registrationStatus = SnapUi.Label("", section: true);
            registrationStatus.AccessibleName = "登録状況";
            var hostStatus = SnapUi.Label("", section: true);
            hostStatus.AccessibleName = "ホストの起動状況";
            status.AccessibleName = "操作の案内";
            var startHost = SnapUi.Button("起動");
            var stopHost = SnapUi.Button("終了");
            content.Controls.Add(SnapUi.Card("\uE946", "連携状態",
                "登録状況と撮影ホストの現在の状態を確認できます。",
                null, registrationStatus, hostStatus, status));
            var paste = SnapUi.Button("貼り付け");
            var detect = SnapUi.Button("Chromeから取得");
            bool official = entry.StoreId is not null;
            id.ReadOnly = official;
            paste.Visible = detect.Visible = !official;
            if (official) id.Text = entry.StoreId!;
            SnapUi.Field(id, code: true);
            detection.AccessibleName = "拡張機能IDの取得状況";
            content.Controls.Add(SnapUi.Card("\uE71B", "Chrome拡張機能ID",
                official ? "公開版はChromeウェブストアの公式拡張機能のみ登録します。"
                    : "自動で取得できない場合は、拡張の「設定・使い方」からIDをコピーしてください。",
                null, SnapUi.InputRow(id, detect, paste), detection, SnapUi.Row(remove, register)));
            content.Controls.Add(SnapUi.Card("\uE768", "ホストの起動・終了",
                "未起動でも、Chromeで動画を固定するとホストが起動します。",
                SnapUi.Row(startHost, stopHost)));
            var hostTimer = new System.Windows.Forms.Timer { Interval = 350 };
            bool busy = false, detecting = false;
            string? hostError = null;
            (bool Standby, bool Linked) lastHostState = default;
            hostTimer.Tick += (_, _) => { if (!busy) RefreshHost(); };
            FormClosed += (_, _) => hostTimer.Dispose();

            startHost.Click += async (_, _) => await ChangeHost(starting: true);
            stopHost.Click += async (_, _) => await ChangeHost(starting: false);

            CancelButton = close;
            ActiveControl = detect;
            close.Click += (_, _) => Close();

            paste.Click += (_, _) => Run(() =>
            {
                var value = Clipboard.GetText().Trim();
                if (!Registration.ValidId(value))
                {
                    detection.Text = "拡張の「設定・使い方」でIDをコピーしてから貼り付けてください。";
                    return;
                }
                id.Text = value;
                detection.Text = "コピーした拡張機能IDを入力しました。";
            });
            detect.Click += async (_, _) => await Detect();
            Shown += async (_, _) => { if (!official && id.Text.Length == 0) await Detect(); };
            id.TextChanged += (_, _) => register.Enabled = available && entry.AcceptsId(id.Text.Trim());
            register.Click += (_, _) => Run(() =>
            {
                entry.Register(id.Text.Trim());
                Refresh("登録しました。拡張の「設定・使い方」で「Windows連携」を選んでください。");
            });
            remove.Click += (_, _) => Run(() =>
            {
                var state = entry.Read();
                if (state.MissingOther && state.Other is { } oldManifest)
                {
                    if (MessageBox.Show(this, "存在しない旧フォルダへの登録だけを解除します。撮影設定・画像は残ります。\n\n" + oldManifest,
                        "旧登録を解除しますか？", MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
                    entry.ClearMissing(oldManifest);
                    Refresh("旧登録を解除しました。拡張機能IDを確認して「登録する」を押してください。");
                    return;
                }
                if (MessageBox.Show(this, "このフォルダの連携登録を解除します。撮影設定・画像は残ります。\n連携中のホストはタスクトレイから終了してください。",
                    "登録を解除しますか？", MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
                entry.Remove();
                Refresh("このフォルダの登録を解除しました。");
            });
            register.Enabled = remove.Enabled = detect.Enabled = false;
            Run(() =>
            {
                var state = entry.Read();
                Refresh();
                if (state.Registered && state.Other is null && entry.ReadId() is { } registeredId)
                {
                    if (!official) id.Text = registeredId;
                    detection.Text = official && !entry.AcceptsId(registeredId)
                        ? "開発用IDで登録済みです。登録を解除してから公式IDを登録してください。"
                        : "このホストに登録済みのIDを表示しています。";
                }
            });

            RefreshHost();
            Shown += (_, _) => hostTimer.Start();

            (bool Standby, bool Linked) HostState() => (
                HostControl.IsRunning(entry.Exe, linked: false), HostControl.IsRunning(entry.Exe, linked: true));

            void RefreshHost()
            {
                var (standby, linked) = HostState();
                if ((standby, linked) != lastHostState) hostError = null;
                lastHostState = (standby, linked);
                var stateText = linked ? "Chromeと連携中" : standby ? "待機中" : "未起動";
                if (hostError is not null) stateText += "。 " + hostError;
                SnapUi.Status(hostStatus, "撮影ホスト: " + stateText, !standby && !linked || hostError is not null);
                startHost.Enabled = available && !standby && !linked;
                stopHost.Enabled = standby || linked;
            }

            async Task ChangeHost(bool starting)
            {
                if (busy) return;
                var state = HostState();
                if (starting && (!available || state.Standby || state.Linked)) return;
                busy = true;
                hostError = null;
                startHost.Enabled = stopHost.Enabled = false;
                SnapUi.Status(hostStatus, starting ? "撮影ホスト: 起動中…" : "撮影ホスト: 終了中…", false);
                string? error = null;
                try
                {
                    if (starting)
                    {
                        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(entry.Exe, "--tray")
                        {
                            WorkingDirectory = Path.GetDirectoryName(entry.Exe)!,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                        if (process is null) throw new IOException("ホストを起動できませんでした。");
                    }
                    else
                    {
                        await HostControl.StopAsync(entry.Exe, linked: false);
                        await HostControl.StopAsync(entry.Exe, linked: true);
                    }
                    var timer = System.Diagnostics.Stopwatch.StartNew();
                    while (timer.ElapsedMilliseconds < 2500)
                    {
                        var now = HostState();
                        if ((now.Standby || now.Linked) == starting) return;
                        await Task.Delay(80);
                    }
                    error = starting ? "ホストの起動を確認できませんでした。" : "ホストの終了を確認できませんでした。";
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
                {
                    error = starting ? "ホストを起動できませんでした。展開先と.NET Desktop Runtimeを確認してください。"
                        : "ホストを終了できませんでした。トレイの「終了」を試してください。";
                }
                finally
                {
                    busy = false;
                    if (!IsDisposed)
                    {
                        lastHostState = HostState();
                        hostError = error;
                        RefreshHost();
                    }
                }
            }

            async Task Detect()
            {
                if (official || detecting) return;
                detecting = true;
                detect.Enabled = false;
                var previous = id.Text;
                detection.Text = "Chromeにインストールされた拡張機能を確認しています…";
                string[] candidates = [];
                try { candidates = await Task.Run(findIds ?? (() => ExtensionDiscovery.Find(ExtensionDiscovery.ChromeData))); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
                {
                    if (!IsDisposed) detection.Text = "Chromeから取得できません。拡張の「設定・使い方」でIDをコピーしてください。";
                    return;
                }
                finally { detecting = false; if (!IsDisposed) detect.Enabled = !official; }
                if (IsDisposed) return;
                if (id.Text != previous)
                {
                    detection.Text = "取得中に入力したIDをそのまま使用します。";
                    return;
                }
                if (candidates.Length == 1)
                {
                    id.Text = candidates[0];
                    detection.Text = "ChromeからIDを取得しました。確認して「登録する」を押してください。";
                }
                else detection.Text = candidates.Length > 1
                    ? "複数のIDが見つかりました。使いたい拡張の「設定・使い方」でIDをコピーしてください。"
                    : "IDを取得できませんでした。拡張の「設定・使い方」でIDをコピーして貼り付けてください。";
            }

            void Refresh(string? prompt = null)
            {
                var state = entry.Read();
                available = state.Other is null && File.Exists(entry.Exe);
                detect.Enabled = !official && !detecting;
                register.Enabled = available && entry.AcceptsId(id.Text.Trim());
                remove.Text = state.MissingOther ? "旧登録を解除" : "登録を解除";
                remove.Enabled = state.MissingOther || state.Registered && state.Other is null;
                bool registeredHere = state.Registered && state.Other is null;
                SnapUi.Status(registrationStatus, "登録: " + (state.MissingOther ? "旧フォルダが見つかりません"
                    : state.Other is not null ? "別のフォルダで登録済み"
                    : registeredHere ? "登録済み" : "未登録"), !registeredHere || !available);
                status.Text = prompt ?? (state.MissingOther
                    ? "「旧登録を解除」してから、このフォルダで登録してください。"
                    : state.Other is not null
                    ? "登録元で解除してからお試しください。\n" + state.Other
                    : !available ? "ホストが見つかりません。ZIPをすべて展開してから開いてください。"
                    : registeredHere ? ""
                    : "拡張機能IDを確認し、「登録する」を押してください。");
            }
        }

        private void Run(Action action)
        {
            try { action(); }
            catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException) { status.Text = ex.Message; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or JsonException or System.Runtime.InteropServices.ExternalException)
            { status.Text = "操作を完了できませんでした。ZIPの展開先とアクセス権を確認してください。"; }
        }
    }
}
