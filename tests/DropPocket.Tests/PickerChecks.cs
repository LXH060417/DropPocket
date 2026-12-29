using System.IO;
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace DropPocket.Tests;

internal static partial class Program
{
    private static void PickerChecks()
    {
        if (Path.GetFileNameWithoutExtension(Environment.ProcessPath) != "dotnet")
        {
            Check("Anonymous pipe carries real process results and cancellation terminates only the owned child", () =>
            {
                using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(12));
                Require(PickerProcess.StartAsync(Environment.ProcessPath!, PickKind.Files, cancel.Token).GetAwaiter().GetResult()
                    .SequenceEqual(ExampleChoice));
                Require(PickerProcess.StartAsync(Environment.ProcessPath!, PickKind.CopyTo, cancel.Token).GetAwaiter().GetResult().Length == 0);
                var wait = PickerProcess.StartAsync(Environment.ProcessPath!, PickKind.SaveZip, cancel.Token);
                cancel.Cancel();
                try { wait.GetAwaiter().GetResult(); throw new InvalidOperationException("Callback after cancellation"); }
                catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
            });
        }
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        try
        {
            Check("Cancel a stalled file chooser, ignore a late result and reopen without losing selection", () =>
            {
                using var sample = new FileSample();
                var w = new PocketWindow();
                w.Model.Collect([sample.Sources[0]]);
                w.Model.Items[0].Selected = false;
                var response = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
                CancellationToken token = default;
                int opened = 0;
                w.Picker = (kind, cancel) =>
                {
                    Require(kind == PickKind.Files);
                    token = cancel;
                    opened++;
                    return response.Task;
                };
                Click(w.AddMore);
                Require(w.Picking && !w.Topmost && w.PickerLayer.Visibility == Visibility.Visible);
                Require(!w.MainPanel.IsEnabled && w.CancelPick.IsEnabled);
                Require(w.BuildPayload() == null);
                Require(w.Receive(FileTransfer.Pack([sample.Sources[1]]), DragDropEffects.Copy) == DragDropEffects.None);
                w.Fold(EdgeSide.Left);
                Require(!w.Compact);
                var again = w.PickAsync(PickKind.Files);
                Require(again.IsCompletedSuccessfully && again.Result.Length == 0 && opened == 1);
                Click(w.CancelPick);
                Until(() => !w.Picking);
                Require(token.IsCancellationRequested && w.MainPanel.IsEnabled && w.Topmost);
                Require(w.Model.Items.Count == 1 && w.Model.SelectedCount == 0);
                w.Picker = (_, _) => Task.FromResult(new[] { sample.Sources[1] });
                Click(w.AddMore);
                response.SetResult([sample.Sources[0]]);
                Until(() => w.Model.Items.Count == 2);
                Require(w.Model.SelectedCount == 1 && w.Model.Items[1].Selected);
                Require(w.PickerLayer.Visibility == Visibility.Collapsed);
                w.Close();
                sample.AssertSources();
            });
            Check("Windows cancel, chooser failure, and simultaneous save cancellation leave a usable window", () =>
            {
                using var sample = new FileSample();
                var w = new PocketWindow { Topmost = false };
                w.Picker = (_, _) => Task.FromResult(Array.Empty<string>());
                Click(w.AddButton);
                Require(!w.Picking && !w.Topmost && w.MainPanel.IsEnabled && w.Model.Items.Count == 0);
                w.Picker = (_, _) => Task.FromException<string[]>(new IOException());
                Click(w.AddFirstFolder);
                Require(!w.Picking && w.MainPanel.IsEnabled && w.StatusBar.Visibility == Visibility.Visible);
                w.Model.Collect(sample.Sources);
                Click(w.ZipButton);
                w.Picker = (_, cancel) => Task.Run(async () => { await Task.Delay(Timeout.Infinite, cancel); return Array.Empty<string>(); });
                var request = w.PickAsync(PickKind.SaveZip);
                Require(w.Picking && !w.ZipLayer.IsEnabled);
                Click(w.CancelPick);
                Until(() => request.IsCompleted);
                Require(request.IsCompletedSuccessfully && request.Result.Length == 0 && !w.Picking);
                Require(w.ZipLayer.IsEnabled && w.ZipLayer.Visibility == Visibility.Visible && !w.MainPanel.IsEnabled);
                Click(w.CancelZip);
                Require(w.MainPanel.IsEnabled && !w.Topmost && w.BuildPayload() != null);
                w.Close(); sample.AssertSources();
            });
            Check("A closing pocket signals only its own picker and cannot collect a late path", () =>
            {
                using var sample = new FileSample();
                var a = new PocketWindow();
                var b = new PocketWindow();
                var t = new TaskCompletionSource<string[]>();
                CancellationToken first = default, second = default;
                a.Picker = (_, c) => { first = c; return t.Task; };
                b.Picker = (_, c) => { second = c; return t.Task; };
                Click(a.AddButton); Click(b.AddFirstFolder);
                a.Close();
                Require(first.IsCancellationRequested && !second.IsCancellationRequested);
                Click(b.CancelPick);
                t.TrySetResult(sample.Sources);
                Until(() => !a.Picking && !b.Picking);
                Require(a.Model.Items.Count == 0 && b.Model.Items.Count == 0);
                b.Close(); sample.AssertSources();
            });
            Check("Picker protocol keeps Unicode, quotes, spaces and cancellation separate from failures", () =>
            {
                string[] paths = [@"D:\A B\简历（新）.txt", @"D:\我的口袋\稿🖊.pdf"];
                Require(PickerProcess.Decode(PickerProcess.Encode(paths)).SequenceEqual(paths));
                Require(PickerProcess.Decode(PickerProcess.Encode([])).Length == 0);
                foreach (string malformed in new[] { "", "not a reply", "null", "[null]", "{}", "[1]" })
                {
                    try { PickerProcess.Decode(malformed); throw new InvalidOperationException("Invalid reply accepted"); }
                    catch (InvalidDataException) { }
                }
            });
        }
        finally { SynchronizationContext.SetSynchronizationContext(previous); }
    }

    private static readonly string[] ExampleChoice = [@"C:\demo\插图 A.png", @"D:\文档\清单 🗂.csv"];

    private static int TestPicker(string mode)
    {
        if (!Console.IsInputRedirected || !Console.IsOutputRedirected) return 2;
        if (mode == nameof(PickKind.SaveZip))
        {
            Console.OpenStandardInput().ReadByte();
            return 0;
        }
        using var output = Console.OpenStandardOutput();
        output.Write(Encoding.UTF8.GetBytes(PickerProcess.Encode(mode == nameof(PickKind.Files) ? ExampleChoice : [])));
        return 0;
    }

    // Explicit local diagnostics. The automated run dismisses only the dialog it started.
    // No clicks, keyboard simulation, filesystem selections or clipboard interaction.
    private static void NativePickerChecks(string exe, bool interactive)
    {
        PickKind[] kinds = interactive ? [PickKind.Files] : [PickKind.Files, PickKind.Folders, PickKind.SaveZip];
        foreach (var kind in kinds)
        {
            Check("Native dialog lifecycle: " + kind, () =>
            {
                using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(interactive ? 42 : 10));
                Process? started = null;
                var pending = PickerProcess.StartAsync(exe, kind, stop.Token, p => started = p);
                Require(started != null);
                int id = started!.Id;
                using var observer = Process.GetProcessById(id);
                _ = observer.SafeHandle; // Keep the child exit code available after it closes.
                try
                {
                    Require(observer.WaitForInputIdle(7000));
                    Console.WriteLine($"PICKER {kind} {id} idle and running");
                    if (!interactive)
                    {
                        var deadline = Stopwatch.StartNew();
                        do { Thread.Sleep(80); observer.Refresh(); }
                        while (!observer.HasExited && observer.MainWindowHandle == 0 && deadline.ElapsedMilliseconds < 3000);
                        Require(!observer.HasExited && !pending.IsCompleted);
                        Require(observer.MainWindowHandle != 0 && observer.MainWindowTitle == PickerProcess.Title(kind),
                            "The picker needs an independent, reachable top-level window.");
                        stop.Cancel();
                    }
                    try
                    {
                        var output = pending.GetAwaiter().GetResult();
                        Require(interactive && output.Length == 0 && !stop.IsCancellationRequested);
                    }
                    catch (OperationCanceledException) when (!interactive && stop.IsCancellationRequested) { }
                    Require(observer.WaitForExit(4000) && observer.ExitCode == 0);
                }
                finally
                {
                    stop.Cancel();
                    if (!observer.WaitForExit(4500)) observer.Kill();
                }
            });
        }
    }
}
