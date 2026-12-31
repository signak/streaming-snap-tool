internal static partial class Program
{
    private static SettingsForm? openSettings;

    private static NotifyIcon CreateTray(ContextMenuStrip menu, Action settings, Action stop)
    {
        menu.Items.Add("設定", null, (_, _) => settings());
        menu.Items.Add("終了", null, (_, _) => stop());
        var tray = new NotifyIcon { Icon = SnapUi.AppIcon, Text = "ライブSS撮影ツール", ContextMenuStrip = menu };
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) settings(); };
        return tray;
    }

    private static void OpenTraySettings(Func<Settings, string?>? apply, Func<bool> closeWhen)
    {
        if (closeWhen()) return;
        if (openSettings is not null) { openSettings.Activate(); return; }
        using var form = new SettingsForm(apply);
        using var timer = new System.Windows.Forms.Timer { Interval = 100 };
        openSettings = form;
        try
        {
            timer.Tick += (_, _) => { if (closeWhen()) form.Close(); };
            timer.Start();
            form.ShowDialog();
        }
        finally { openSettings = null; }
    }

    private static int RunTray()
    {
        using var control = HostControl.TryStart(HostControl.ExePath, linked: false);
        if (control is null) return 0;
        ApplicationConfiguration.Initialize();
        using var app = new ApplicationContext();
        using var menu = new ContextMenuStrip();
        bool Linked() => HostControl.IsRunning(HostControl.ExePath, linked: true);
        bool ShouldCloseSettings() => control.StopRequested || Linked();
        using var tray = CreateTray(menu, () => OpenTraySettings(null, ShouldCloseSettings), control.RequestStop);
        using var timer = new System.Windows.Forms.Timer { Interval = 200 };
        void Update()
        {
            if (control.StopRequested) { app.ExitThread(); return; }
            bool visible = !Linked();
            if (visible != tray.Visible) tray.Visible = visible;
        }
        timer.Tick += (_, _) => Update();
        Update();
        timer.Start();
        Application.Run(app);
        return 0;
    }

    private static HostControl? StartLinkedControl()
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            var control = HostControl.TryStart(HostControl.ExePath, linked: true);
            if (control is not null) return control;
            Thread.Sleep(75);
        }
        return null;
    }
}
