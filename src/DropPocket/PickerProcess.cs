using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace DropPocket;

internal enum PickKind { Files, Folders, ReplaceFile, ReplaceFolder, CopyTo, SaveZip }

/// <summary>
/// A system dialog runs in its own STA process. It shares no window owner, input
/// queue or application state with the pocket. Only the picker mode is an argument.
/// One anonymous pipe carries the reply. Closing the other ends this picker only.
/// </summary>
internal static class PickerProcess
{
    internal const string Switch = "--picker";

    internal static string Title(PickKind kind) => kind switch
    {
        PickKind.Files => "添加到文件口袋",
        PickKind.Folders => "添加本地文件夹",
        PickKind.ReplaceFile => "重新选择来源文件",
        PickKind.ReplaceFolder => "重新选择来源文件夹",
        PickKind.CopyTo => "选择复制到的文件夹",
        PickKind.SaveZip => "保存到一个新的 ZIP 文件",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    internal static string Encode(string[] paths) => JsonSerializer.Serialize(paths);
    internal static string[] Decode(string json)
    {
        try
        {
            var paths = JsonSerializer.Deserialize<string[]>(json);
            if (paths == null || paths.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException();
            return paths;
        }
        catch (JsonException error) { throw new InvalidDataException("Invalid picker reply", error); }
    }

    internal static Task<string[]> ShowAsync(PickKind kind, CancellationToken token) =>
        StartAsync(Environment.ProcessPath ?? throw new IOException(), kind, token);

    internal static async Task<string[]> StartAsync(string app, PickKind kind,
        CancellationToken token, Action<Process>? started = null)
    {
        token.ThrowIfCancellationRequested();
        var launch = new ProcessStartInfo(app)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8
        };
        if (Path.GetFileNameWithoutExtension(app).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            launch.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "DropPocket.dll"));
        launch.ArgumentList.Add(Switch);
        launch.ArgumentList.Add(kind.ToString());
        using var child = Process.Start(launch) ?? throw new IOException("Picker unavailable");
        try
        {
            started?.Invoke(child);
            var json = await child.StandardOutput.ReadToEndAsync().WaitAsync(token).ConfigureAwait(false);
            await child.WaitForExitAsync(token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (child.ExitCode != 0) throw new IOException("Picker failed");
            return Decode(json);
        }
        finally
        {
            // Also covers an interrupted read, startup failure, or a stalled Shell dialog.
            child.StandardInput.Dispose();
            if (!child.HasExited)
            {
                using var grace = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                try { await child.WaitForExitAsync(grace.Token).ConfigureAwait(false); }
                catch (OperationCanceledException)
                {
                    // Only the process we started. Never identify a window by title or process name.
                    if (!child.HasExited) child.Kill();
                    await child.WaitForExitAsync().ConfigureAwait(false);
                }
            }
        }
    }

    internal static int Run(string mode)
    {
        if (!Enum.TryParse<PickKind>(mode, out var kind) || !Enum.IsDefined(kind)
            || !Console.IsInputRedirected || !Console.IsOutputRedirected) return 2;
        try
        {
            // A closed pipe also covers the parent exiting without a normal shutdown.
            // Keep this independent of the native dialog's UI thread and message pump.
            var watch = new Thread(() =>
            {
                try { Console.OpenStandardInput().ReadByte(); }
                catch (IOException) { }
                Environment.Exit(0);
            })
            { IsBackground = true, Name = "Picker lifetime" };
            watch.Start();
            var bytes = Encoding.UTF8.GetBytes(Encode(ShellPicker.Choose(kind)));
            using var reply = Console.OpenStandardOutput();
            reply.Write(bytes);
            reply.Flush();
            return 0;
        }
        catch (Exception) { return 1; } // No paths or exception details go to the console.
    }
}
