using System.Diagnostics;
using System.Text.Json;

internal static partial class Program
{
    private static async Task<int> CheckHostLifecycle()
    {
        string root = Path.Combine(Path.GetTempPath(), "streamsnap-tray-test-" + Guid.NewGuid().ToString("N"));
        string installed = Path.Combine(AppContext.BaseDirectory, "dist", "host");
        string exe = Path.Combine(root, "StreamSnapHost.exe");
        string[] files = ["StreamSnapHost.exe", "StreamSnapHost.dll", "StreamSnapHost.deps.json", "StreamSnapHost.runtimeconfig.json"];
        try
        {
            Directory.CreateDirectory(root);
            foreach (string file in files) File.Copy(Path.Combine(installed, file), Path.Combine(root, file));
            bool initiallyStopped = !HostControl.IsRunning(exe, linked: false) && !HostControl.IsRunning(exe, linked: true);
            using var tray = Launch();
            bool started = await Until(() => HostControl.IsRunning(exe, linked: false)) &&
                !HostControl.IsRunning(exe, linked: true) && !tray.HasExited;

            using var second = Launch();
            using var timeout = new CancellationTokenSource(4000);
            await second.WaitForExitAsync(timeout.Token);
            bool oneTray = second.ExitCode == 0 && !tray.HasExited;
            string foreign = Path.Combine(root, "other", "StreamSnapHost.exe");
            await HostControl.StopAsync(foreign, linked: false);
            bool isolated = HostControl.IsRunning(exe, linked: false) &&
                !HostControl.IsRunning(foreign, linked: false) && !tray.HasExited;

            bool linkedResponds, resumed;
            using (var linked = Process.Start(new ProcessStartInfo(exe, "--check-linked-host")
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root,
                RedirectStandardInput = true, RedirectStandardOutput = true
            }) ?? throw new IOException("Linked test process did not start"))
            using (var linkedTimeout = new CancellationTokenSource(4000))
            {
                byte[] prefix = new byte[4];
                await linked.StandardOutput.BaseStream.ReadExactlyAsync(prefix, linkedTimeout.Token);
                int length = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(prefix);
                if (length is < 1 or > 2048) throw new InvalidDataException("Linked handshake size");
                byte[] json = new byte[length];
                await linked.StandardOutput.BaseStream.ReadExactlyAsync(json, linkedTimeout.Token);
                using var ready = JsonDocument.Parse(json);
                bool handshake = ready.RootElement.GetProperty("type").GetString() == "ready";
                bool visibleToSetup = HostControl.IsRunning(exe, linked: true);
                await HostControl.StopAsync(exe, linked: true);
                await linked.WaitForExitAsync(linkedTimeout.Token);
                linkedResponds = handshake && visibleToSetup && linked.ExitCode == 0;
            }
            resumed = !HostControl.IsRunning(exe, linked: true) && !tray.HasExited;

            await HostControl.StopAsync(exe, linked: false);
            await tray.WaitForExitAsync(timeout.Token);
            bool stopped = tray.ExitCode == 0 && !HostControl.IsRunning(exe, linked: false);
            Console.WriteLine(JsonSerializer.Serialize(new { initiallyStopped, started, oneTray, isolated, linkedResponds, resumed, stopped }));
            return initiallyStopped && started && oneTray && isolated && linkedResponds && resumed && stopped ? 0 : 1;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally
        {
            // Only stop the test copy and clean up known files.
            foreach (bool linked in new[] { false, true })
            {
                if (!HostControl.IsRunning(exe, linked)) continue;
                try { await HostControl.StopAsync(exe, linked); await Until(() => !HostControl.IsRunning(exe, linked)); }
                catch (IOException) { }
            }
            if (!HostControl.IsRunning(exe, linked: false) && !HostControl.IsRunning(exe, linked: true) && Directory.Exists(root))
            {
                foreach (string file in files) File.Delete(Path.Combine(root, file));
                Directory.Delete(root);
            }
        }

        Process Launch() => Process.Start(new ProcessStartInfo(exe, "--tray")
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root
        }) ?? throw new IOException("Tray test process did not start");
    }

    private static async Task<bool> Until(Func<bool> condition)
    {
        for (int i = 0; i < 80; i++)
        {
            if (condition()) return true;
            await Task.Delay(50);
        }
        return false;
    }
}
