using System.Diagnostics;
using System.IO;

namespace DropPocket.Tests;

internal static partial class Program
{
    // Exercise the real, single-file build in an empty working directory.
    // Only the child process created here is closed. No input is injected.
    private static void PortableChecks(string executable)
    {
        Check("Self-contained x64 build can open twice without an external .NET host", () =>
        {
            using var clean = new Sandbox();
            var target = Path.Combine(clean.MakeFolder("便携 测试"), "DropPocket.exe");
            File.Copy(executable, target);
            var runtime = clean.MakeFolder("runtime");
            string missing = clean.MakeFolder("no-sdk");
            string temp = clean.MakeFolder("temp");
            for (var i = 0; i < 2; i++)
            {
                var start = new ProcessStartInfo(target)
                {
                    WorkingDirectory = Path.GetDirectoryName(target)!,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true
                };
                start.Environment["PATH"] = Environment.GetFolderPath(Environment.SpecialFolder.System);
                start.Environment["DOTNET_ROOT"] = missing;
                start.Environment["DOTNET_ROOT_X64"] = missing;
                start.Environment["DOTNET_MULTILEVEL_LOOKUP"] = "0";
                start.Environment["DOTNET_BUNDLE_EXTRACT_BASE_DIR"] = runtime;
                start.Environment["TEMP"] = start.Environment["TMP"] = temp;
                start.Environment.Remove("NUGET_PACKAGES");
                using var proc = Process.Start(start) ?? throw new Exception("Cannot launch portable EXE");
                try
                {
                    Require(proc.WaitForInputIdle(18000));
                    var watch = Stopwatch.StartNew();
                    string[] native = [];
                    while (watch.Elapsed.TotalSeconds < 12)
                    {
                        proc.Refresh();
                        if (proc.HasExited) throw new Exception($"Application exited at startup: {proc.ExitCode}");
                        if (proc.MainWindowHandle != 0 && proc.MainWindowTitle.StartsWith("DropPocket", StringComparison.Ordinal))
                        {
                            try
                            {
                                native = proc.Modules.Cast<ProcessModule>().Where(m =>
                                    m.ModuleName.Equals("coreclr.dll", StringComparison.OrdinalIgnoreCase) ||
                                    m.ModuleName.StartsWith("wpfgfx", StringComparison.OrdinalIgnoreCase))
                                    .Select(m => m.FileName).ToArray();
                            }
                            // The loader can change the collection mid-enumeration on a cold start.
                            catch (System.ComponentModel.Win32Exception) when (watch.Elapsed.TotalSeconds < 10)
                            {
                                Thread.Sleep(100);
                                continue;
                            }
                            if (native.Any(n => n.Contains("wpfgfx", StringComparison.OrdinalIgnoreCase))) break;
                        }
                        Thread.Sleep(100);
                    }
                    Thread.Sleep(430);
                    proc.Refresh();
                    Require(!proc.HasExited && proc.Responding);
                    Require(native.Any(n => n.Contains("wpfgfx", StringComparison.OrdinalIgnoreCase)));
                    Require(native.All(n => n.StartsWith(runtime + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)));
                    Console.WriteLine($"PORTABLE trial {i + 1}, bundled modules {native.Length}, title {proc.MainWindowTitle}, ready");
                    Require(proc.MainWindowTitle.StartsWith("DropPocket", StringComparison.Ordinal));
                    Require(proc.CloseMainWindow());
                    Require(proc.WaitForExit(6500) && proc.ExitCode == 0);
                    Require(Directory.GetFiles(start.WorkingDirectory).Length == 1);
                }
                finally
                {
                    if (!proc.HasExited)
                    {
                        // Never search for or terminate processes by name. This is our isolated test child.
                        proc.Kill();
                        proc.WaitForExit(5000);
                    }
                }
            }
        });
    }
}
