using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

internal sealed class HostControl : IDisposable
{
    private const byte StopCommand = 1;
    private readonly Mutex marker;
    private readonly NamedPipeServerStream pipe;
    private readonly CancellationTokenSource lifetime = new();
    private readonly Task server;
    private volatile bool stopRequested;

    private HostControl(string name, Mutex marker)
    {
        this.marker = marker;
        pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        server = Listen(lifetime.Token);
    }

    internal bool StopRequested => stopRequested;
    internal void RequestStop() => stopRequested = true;

    internal static string ExePath => Path.Combine(AppContext.BaseDirectory, "StreamSnapHost.exe");

    private static string Name(string exe, bool linked)
    {
        using var me = WindowsIdentity.GetCurrent();
        using var process = Process.GetCurrentProcess();
        var scope = $"{me.User}|{process.SessionId}|{Path.GetFullPath(exe).ToUpperInvariant()}";
        var token = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(scope)));
        return "StreamSnapTool-" + token + (linked ? "-chrome" : "-tray");
    }

    private static string Marker(string name) => @"Local\" + name;

    internal static HostControl? TryStart(string exe, bool linked)
    {
        string name = Name(exe, linked);
        var marker = new Mutex(false, Marker(name), out bool created);
        if (!created) { marker.Dispose(); return null; }
        try { return new HostControl(name, marker); }
        catch { marker.Dispose(); throw; }
    }

    internal static bool IsRunning(string exe, bool linked)
    {
        if (!Mutex.TryOpenExisting(Marker(Name(exe, linked)), out var marker)) return false;
        marker.Dispose();
        return true;
    }

    internal static async Task StopAsync(string exe, bool linked)
    {
        if (!IsRunning(exe, linked)) return;
        using var client = new NamedPipeClientStream(".", Name(exe, linked), PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly, TokenImpersonationLevel.Identification);
        using var timeout = new CancellationTokenSource(1250);
        try
        {
            await client.ConnectAsync(timeout.Token);
            await client.WriteAsync(new byte[] { StopCommand }, timeout.Token);
            await client.FlushAsync(timeout.Token);
            byte[] reply = new byte[1];
            if (await client.ReadAsync(reply, timeout.Token) != 1 || reply[0] != StopCommand)
                throw new IOException("Missing stop acknowledgement");
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException)
        {
            if (IsRunning(exe, linked)) throw new IOException("終了要求に応答がありません。", ex);
        }
    }

    private async Task Listen(CancellationToken token)
    {
        byte[] command = new byte[1];
        while (!token.IsCancellationRequested)
        {
            try
            {
                await pipe.WaitForConnectionAsync(token).ConfigureAwait(false);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(750);
                if (await pipe.ReadAsync(command, timeout.Token).ConfigureAwait(false) != 1 ||
                    command[0] != StopCommand) continue;
                await pipe.WriteAsync(command, timeout.Token).ConfigureAwait(false);
                await pipe.FlushAsync(timeout.Token).ConfigureAwait(false);
                RequestStop();
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException) { }
            finally { if (pipe.IsConnected) pipe.Disconnect(); }
        }
    }

    public void Dispose()
    {
        lifetime.Cancel();
        try { server.GetAwaiter().GetResult(); }
        finally { pipe.Dispose(); marker.Dispose(); lifetime.Dispose(); }
    }
}
