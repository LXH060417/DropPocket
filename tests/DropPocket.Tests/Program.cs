using System.IO;
using System.Windows;
using System.Runtime.InteropServices;
using System.Diagnostics;

namespace DropPocket.Tests;

internal static partial class Program
{
    private static int passed, failed;

    [STAThread]
    public static int Main(string[] args)
    {
        if (args is [PickerProcess.Switch, var mode]) return TestPicker(mode);
        int picker = Array.IndexOf(args, "--system-pickers");
        if (picker >= 0)
        {
            NativePickerChecks(Path.GetFullPath(args[picker + 1]), args.Contains("--interactive"));
            Console.WriteLine($"TOTAL {passed} passed, {failed} failed");
            return failed == 0 ? 0 : 1;
        }
        Check("FileDrop + Copy is the only accepted input", () =>
        {
            var data = new DataObject(DataFormats.FileDrop, new[] { @"C:\demo\one.txt" });
            Require(FileTransfer.Accepts(data, DragDropEffects.All));
            Require(FileTransfer.Accepts(data, DragDropEffects.Copy));
            Require(!FileTransfer.Accepts(data, DragDropEffects.Move));
            Require(!FileTransfer.Accepts(data, DragDropEffects.Link));
            Require(!FileTransfer.Accepts(new DataObject("example"), DragDropEffects.Copy));
            Require(FileTransfer.Read(data, DragDropEffects.Move).Length == 0);
            Require(FileTransfer.Read(data, DragDropEffects.Copy).Single() == @"C:\demo\one.txt");
        });
        Check("Multiple source paths survive both WPF and COM formats", () =>
        {
            string[] paths = [@"C:\folder A\封面.png", @"C:\folder B\章节 2.pdf"];
            var data = FileTransfer.Pack(paths);
            Require(data.GetFileDropList().Cast<string>().SequenceEqual(paths));
            Require((object)data is System.Runtime.InteropServices.ComTypes.IDataObject);
            Require(FileTransfer.Offered == DragDropEffects.Copy);
            var stream = data.GetData("Preferred DropEffect", false) as MemoryStream;
            Require(stream is not null && BitConverter.ToUInt32(stream.ToArray()) == 1);
        });
        Check("Shift cannot request a move and Escape overrides everything", () =>
        {
            Require(FileTransfer.Continue(true, DragDropKeyStates.LeftMouseButton) == DragAction.Cancel);
            Require(FileTransfer.Continue(false, DragDropKeyStates.LeftMouseButton | DragDropKeyStates.ShiftKey) == DragAction.Cancel);
            Require(FileTransfer.Continue(false, DragDropKeyStates.LeftMouseButton) == DragAction.Continue);
            Require(FileTransfer.Continue(false, DragDropKeyStates.None) == DragAction.Drop);
        });
        PocketChecks();
        UiChecks();
        DesktopChecks();
        OrganizerChecks();
        ArchiveChecks();
        WorkspaceChecks();
        MinimalChecks();
        CompactChecks();
        PickerChecks();
        RegressionChecks();
        TransferChecks();
        RefinementChecks();
        int render = Array.IndexOf(args, "--render");
        if (render >= 0) RenderChecks(args[render + 1], args.Contains("--icons"));
        if (args.Contains("--shell") && failed == 0)
            ShellChecks(args);
        int portable = Array.IndexOf(args, "--portable");
        if (portable >= 0 && failed == 0) PortableChecks(Path.GetFullPath(args[portable + 1]));
        Console.WriteLine($"TOTAL {passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    private static void Check(string name, Action body)
    {
        try
        {
            body();
            passed++;
            Console.WriteLine("PASS " + name);
        }
        catch (Exception error)
        {
            failed++;
            Console.Error.WriteLine("FAIL " + name + Environment.NewLine + error);
        }
    }

    private static void Require(bool condition, [System.Runtime.CompilerServices.CallerArgumentExpression("condition")] string detail = "")
    {
        if (!condition) throw new InvalidOperationException(detail);
    }

    private static partial void ShellChecks(string[] args);
}
