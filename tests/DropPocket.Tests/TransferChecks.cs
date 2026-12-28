using DropPocket.Core;
using System.IO;
using System.Windows;

namespace DropPocket.Tests;

internal static partial class Program
{
    private static void TransferChecks()
    {
        Check("An access-denied receiver cannot lose entries or report success", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(sample.Sources);
            w.ExportTo((payload, effect) => throw new UnauthorizedAccessException());
            Require(w.StatusText.Text.Contains("权限") && w.Model.Items.Count == 2);
            Require(!w.StatusText.Text.Contains("成功"));
            w.ExportTo((payload, effect) => DragDropEffects.None);
            Require(w.StatusText.Text.Contains("保留") && !w.StatusText.Text.Contains("成功"));
            Require(w.BuildPayload()!.GetFileDropList().Count == 2);
            w.Close();
            sample.AssertSources();
        });
        Check("Only selected paths are exported, nested drops are refused and the list can be reused", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(sample.Sources);
            w.Model.Items[0].Selected = false;
            int calls = 0;
            DragDropEffects Receiver(DataObject payload, DragDropEffects effect)
            {
                Require(effect == DragDropEffects.Copy);
                Require(payload.GetFileDropList().Count == 1 && payload.GetFileDropList()[0] == sample.Sources[1]);
                Require(w.BuildPayload() == null);
                Require(w.Receive(payload, DragDropEffects.Copy) == DragDropEffects.None);
                calls++;
                return DragDropEffects.Copy;
            }
            w.ExportTo(Receiver);
            w.ExportTo(Receiver);
            Require(calls == 2 && w.Model.Items.Count == 2 && w.Model.SelectedCount == 1);
            Require(!w.StatusText.Text.Contains("成功") && w.StatusText.Text.Contains("确认"));
            w.Model.SelectAll(false);
            w.ExportTo(Receiver);
            Require(calls == 2);
            w.Close(); sample.AssertSources();
        });
        Check("Missing references or a pending confirmation cannot send an incomplete batch", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(sample.Sources);
            int count = 0;
            DragDropEffects Receiver(DataObject data, DragDropEffects effects)
            {
                count++;
                return DragDropEffects.Copy;
            }
            Click(w.ClearButton);
            w.ExportTo(Receiver);
            Require(count == 0);
            Click(w.CancelDialog);
            w.ExportTo(Receiver);
            Require(count == 1);
            File.Move(sample.Sources[0], Path.Combine(sample.Root, "new name.png"));
            w.ExportTo(Receiver);
            Require(count == 1 && w.Model.Items[0].IsBroken);
            w.Close();
        });
        Check("Same-name indicator follows relinking and removal, not duplicated paths", () =>
        {
            using var sample = new Sandbox();
            string a = Path.Combine(sample.MakeFolder("src"), "final.txt");
            string b = Path.Combine(sample.MakeFolder("dest"), "FINAL.txt");
            string c = Path.Combine(sample.Root, "other.txt");
            foreach (var file in new[] { a, b, c }) File.WriteAllText(file, "sample");
            var p = new Pocket();
            p.Collect([a, a]);
            Require(!p.Items.Single().SameName);
            p.Collect([b]);
            Require(p.Items.All(x => x.SameName));
            Require(p.Replace(p.Items[1], c) == Problem.None);
            Require(p.Items.All(x => !x.SameName));
            p.Collect([b]);
            Require(p.Items[2].SameName);
            p.Remove(p.Items[0]);
            Require(p.Items.All(x => !x.SameName));
        });
    }
}
