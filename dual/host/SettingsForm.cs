using System.Runtime.InteropServices;
using System.Text.Json;

internal static partial class Program
{
    private sealed class SettingsForm : Form
    {
        private readonly Button keyButton = SnapUi.Button("キーを設定");
        private readonly Label keyValue = SnapUi.KeyBadge();
        private readonly TextBox folder = new() { Dock = DockStyle.Top, AccessibleName = "保存フォルダ" };
        private readonly Label status = SnapUi.Label("");
        private string chord = "";
        private bool recording;

        internal SettingsForm(Func<Settings, string?>? apply = null, Settings? initial = null)
        {
            SnapUi.Window(this, "ライブSS撮影ツールの設定", new Size(780, 486));
            var save = SnapUi.Button("保存", primary: true);
            var close = SnapUi.Button("閉じる");
            var content = SnapUi.Page(this, SnapUi.Footer(null, close, save));
            content.Controls.Add(SnapUi.Label("撮影設定", heading: true));
            content.Controls.Add(SnapUi.Label("Windows連携で使う撮影キーと、PNGの保存先を設定します。"));
            content.Controls.Add(SnapUi.Card("\uE765", "撮影キー", "「キーを設定」を押し、使いたいキーを押します。",
                SnapUi.Row(keyValue, keyButton)));
            var browse = SnapUi.Button("参照…");
            SnapUi.Field(folder, code: true);
            content.Controls.Add(SnapUi.Card("\uE8B7", "保存フォルダ", "撮影したPNGを保存するローカルフォルダです。",
                null, SnapUi.InputRow(folder, browse)));
            status.AccessibleName = "設定の状態";
            status.Text = "変更内容は「保存」を押すと反映されます。";
            content.Controls.Add(SnapUi.Info(status));
            AcceptButton = save;
            CancelButton = close;
            close.Click += (_, _) => Close();

            try { Fill(initial ?? LoadSettings()); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                Fill(Defaults());
                status.Text = "既存の設定を読み込めません。保存するまで以前の設定は変更されません。";
            }
            keyButton.Click += (_, _) =>
            {
                if (recording) { StopRecording("キーの選択を取り消しました。"); return; }
                keyButton.Focus();
                recording = true;
                keyButton.Text = "選択を取り消す";
                status.Text = "使用したいキーを押してください。Escで取り消せます。";
            };
            keyButton.LostFocus += (_, _) =>
            {
                if (recording) StopRecording("キーの選択を取り消しました。");
            };
            keyButton.KeyUp += (_, e) =>
            {
                // Windows may deliver Print Screen only on release.
                if (recording && e.KeyCode == Keys.PrintScreen) Record(e.KeyData);
            };
            browse.Click += (_, _) =>
            {
                using var dialog = new FolderBrowserDialog { Description = "ローカルの保存フォルダを選択", SelectedPath = folder.Text };
                if (dialog.ShowDialog(this) == DialogResult.OK) folder.Text = dialog.SelectedPath;
            };
            save.Click += (_, _) =>
            {
                if (recording) return;
                var next = new Settings(chord, folder.Text.Trim());
                if (!LocalFolder(next.OutputFolder))
                {
                    status.Text = "同期用リンクやネットワーク先ではないローカルのフォルダを指定してください。";
                    folder.Focus();
                    return;
                }
                if (apply is not null)
                {
                    status.Text = apply(next) ?? ("保存しました。現在の撮影キー: " + next.Key);
                    return;
                }
                try { SaveSettings(next); status.Text = "保存しました。次回のWindows連携開始時に反映されます。"; }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                { status.Text = "設定を保存できません。アクセス権を確認してください。"; }
            };
        }

        internal bool CheckKeyInput()
        {
            if (status.Text != "変更内容は「保存」を押すと反映されます。") return false;
            keyButton.PerformClick();
            var message = new System.Windows.Forms.Message();
            bool recorded = ProcessCmdKey(ref message, Keys.Pause) && chord == "Pause" && !recording;
            keyButton.PerformClick();
            bool unsupported = ProcessCmdKey(ref message, Keys.F12) && recording && chord == "Pause";
            bool canceled = ProcessCmdKey(ref message, Keys.Escape) && !recording && chord == "Pause";
            return recorded && unsupported && canceled;
        }

        protected override bool ProcessCmdKey(ref System.Windows.Forms.Message msg, Keys keyData)
        {
            if (!recording || (keyData & Keys.KeyCode) == Keys.Tab) return base.ProcessCmdKey(ref msg, keyData);
            Record(keyData);
            return true;
        }

        private void Record(Keys keyData)
        {
            var key = keyData & Keys.KeyCode;
            if (key == Keys.Escape) { StopRecording("キーの選択を取り消しました。"); return; }
            if (key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin) return;
            if (GetKeyState(0x5b) < 0 || GetKeyState(0x5c) < 0 || ChordFromKeys(keyData) is not { } value)
            {
                status.Text = "このキーは使えません。別の組み合わせを押すか、Escで取り消してください。";
                return;
            }
            chord = keyValue.Text = value;
            StopRecording("撮影キーを選びました。「保存」を押すと反映されます。");
        }

        private void StopRecording(string message)
        {
            recording = false;
            keyButton.Text = "キーを設定";
            status.Text = message;
        }

        private void Fill(Settings settings) { keyValue.Text = chord = settings.Key; folder.Text = settings.OutputFolder; }
    }

    private static string? ChordFromKeys(Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        string? value = key switch
        {
            Keys.Pause => "Pause",
            Keys.PrintScreen => "PrtScr",
            >= Keys.F1 and <= Keys.F24 => key.ToString(),
            >= Keys.A and <= Keys.Z or >= Keys.D0 and <= Keys.D9 => ((char)key).ToString(),
            _ => null
        };
        if (value is null) return null;
        if ((keyData & Keys.Shift) != 0) value = "Shift+" + value;
        if ((keyData & Keys.Alt) != 0) value = "Alt+" + value;
        if ((keyData & Keys.Control) != 0) value = "Ctrl+" + value;
        return TryChord(value, out _, out _) ? value : null;
    }

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int virtualKey);
}
