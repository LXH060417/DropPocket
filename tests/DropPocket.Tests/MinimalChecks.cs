using DropPocket.Core;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DropPocket.Tests;

internal static partial class Program
{
    private static void MinimalChecks()
    {
        Check("The first view has one way to browse, no toolbar rows and no technical footer", () =>
        {
            var w = new PocketWindow();
            Require(w.AddButton.Visibility == Visibility.Visible);
            Require(Control<Button>(w, "AddMenuButton").Visibility == Visibility.Collapsed);
            Require(w.SizeSummary.Visibility == Visibility.Collapsed && w.PrivacyText.Visibility == Visibility.Collapsed);
            Require(Control<Grid>(w, "FlyoutLayer").Visibility == Visibility.Collapsed);
            Require(w.ExportBar.Visibility == Visibility.Collapsed);
            Require(w.AllTabsButton.Visibility == Visibility.Visible);
            w.Close();
        });
        Check("The two add menus share the file/folder commands and support recovery", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            var layer = Control<Grid>(w, "FlyoutLayer");
            PickKind? choice = null;
            w.Picker = (kind, t) => { choice = kind; return Task.FromResult(kind == PickKind.Files ? sample.Sources : Array.Empty<string>()); };
            Click(Control<Button>(w, "AddOptionsButton"));
            Require(layer.Visibility == Visibility.Visible);
            Require(Control<Border>(w, "AddFlyout").Visibility == Visibility.Visible);
            Click(w.AddFirstFolder);
            Require(choice == PickKind.Folders && layer.Visibility == Visibility.Collapsed);
            Click(w.AddButton);
            Require(choice == PickKind.Files && w.Model.Items.Count == 2);
            Click(Control<Button>(w, "AddMenuButton"));
            Require(layer.Visibility == Visibility.Visible);
            Click(w.AddMore);
            Require(layer.Visibility == Visibility.Collapsed && w.Model.Items.Count == 2);
            sample.AssertSources(); w.Close();
        });
        Check("Details reveal total size on request without changing selection or the transfer", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(sample.Sources);
            w.Model.Items[0].Selected = false;
            Require(w.SizeSummary.Visibility == Visibility.Collapsed);
            var more = Control<Button>(w, "MoreButton");
            var details = Control<Button>(w, "DetailsButton");
            Click(more); Click(details);
            Require(w.SizeSummary.Visibility == Visibility.Visible);
            Require(w.SizeSummary.Text.Contains("KB") && w.CountText.Text.Contains("1"));
            Require(w.BuildPayload()!.GetFileDropList()[0] == sample.Sources[1]);
            Click(more); Click(details);
            Require(w.SizeSummary.Visibility == Visibility.Collapsed && w.Model.SelectedCount == 1);
            Click(more); Click(w.ClearButton);
            Require(w.Overlay.Visibility == Visibility.Visible);
            Click(w.CancelDialog); Require(w.Model.Items.Count == 2);
            w.Close();
            var another = new PocketWindow();
            Require(another.SizeSummary.Visibility == Visibility.Collapsed);
            another.Close();
        });
        Check("The title switches pockets and restores the original selection", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(sample.Sources);
            w.Model.Items[0].Selected = false;
            Click(w.AllTabsButton);
            var layer = Control<Grid>(w, "FlyoutLayer");
            Require(layer.Visibility == Visibility.Visible);
            Click(w.NewTabButton);
            Require(layer.Visibility == Visibility.Collapsed && w.TabLayer.Visibility == Visibility.Visible);
            w.PocketName.Text = "待发送";
            Click(w.SaveTabButton);
            Require(Control<TextBlock>(w, "ActiveName").Text == "待发送" && w.Model.Items.Count == 0);
            Click(w.AllTabsButton); Click((Button)w.TabStrip.Children[0]);
            Require(w.Model.SelectedCount == 1 && w.Model.Items.Count == 2);
            Require(layer.Visibility == Visibility.Collapsed);
            Click(w.AllTabsButton); Click(w.EditTabButton); Require(w.PocketName.Text == "默认");
            w.Close();
        });
        Check("Menu dismisses before folding, opening preferences, pinning and starting a drop", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            var more = Control<Button>(w, "MoreButton");
            var layer = Control<Grid>(w, "FlyoutLayer");
            Click(more); Click(w.PinButton); Require(!w.Topmost && layer.Visibility == Visibility.Collapsed);
            Click(more); Click(w.FoldButton); Require(w.Compact);
            w.Expand(); Click(more); Click(w.SettingsButton);
            Require(layer.Visibility == Visibility.Collapsed && w.SettingsLayer.Visibility == Visibility.Visible);
            Click(Control<Button>(w, "CancelPreferences"));
            Click(more);
            Require(w.Receive(FileTransfer.Pack(sample.Sources), DragDropEffects.Copy) == DragDropEffects.Copy);
            Require(layer.Visibility == Visibility.Collapsed && w.Model.Items.Count == 2);
            w.Close();
        });
        Check("A row menu keeps ordering and undo available without permanent icons", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(sample.Sources);
            var first = w.Model.Items[0];
            w.ShowRowOptions(first, new Point(210, 210));
            Require(!w.MoveUp.IsEnabled && w.MoveDown.IsEnabled);
            Click(w.MoveDown);
            Require(w.Model.Items[1] == first);
            w.ShowRowOptions(first, new Point(210, 210));
            Require(!w.MoveDown.IsEnabled && w.MoveUp.IsEnabled);
            Click(w.RemoveRow);
            Require(w.Model.Items.Count == 1 && w.Model.CanUndo);
            Click(w.MoreButton); Click(w.RestoreButton);
            Require(w.Model.Items[1] == first && w.Model.SelectedCount == 2);
            w.Close(); sample.AssertSources();
        });
        Check("Opening the blank add dropdown only offers the two alternatives", () =>
        {
            var w = new PocketWindow();
            Click(w.AddOptionsButton);
            Require(w.AddMore.Visibility == Visibility.Collapsed);
            Require(w.AddFirstFolder.Visibility == Visibility.Visible && w.PasteButton.Visibility == Visibility.Visible);
            w.DismissMenu(); w.Close();
        });
        Check("Middle ellipsis preserves a version suffix and never splits a composed character", () =>
        {
            const string name = "最终交付版本资料_v12.pdf";
            Require(FileNameText.Fit(name, s => s.Length <= 12).EndsWith("v12.pdf"));
            Require(FileNameText.Fit(name, s => true) == name);
            string glyph = FileNameText.Fit("👩‍💻开发与设计文件-初稿.zip", s => s.Length <= 13);
            Require(glyph.StartsWith("👩‍💻") && glyph.EndsWith(".zip") && glyph.Contains('…'));
            Require(FileNameText.Fit("A👨‍👩‍👧‍👦BCD.xlsx", s => s.Length <= 7).EnumerateRunes().All(r => r.Value != 0xfffd));
        });
        Check("Only duplicate names show a short distinguishing folder suffix, including equal leaf folders", () =>
        {
            using var sample = new Sandbox();
            string[] paths = { @"甲方\设计\样本.txt", @"乙方\设计\样本.txt", @"资料\样本.txt", @"甲方\不同.txt" };
            var files = paths.Select(s => Path.Combine(sample.Root, s)).ToArray();
            foreach (var file in files) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, "content"); }
            var p = new Pocket(); p.Collect(files);
            string Source(int i) => p.Items[i].SourceHint;
            Require(Source(0) == @"甲方\设计" && Source(1) == @"乙方\设计");
            Require(Source(2) == "资料" && Source(3) == "");
            p.Remove(p.Items[1]);
            Require(Source(0) == "设计");
            p.Remove(p.Items[1]);
            Require(Source(0) == "");
            p.Undo(); Require(Source(0) == "设计" && Source(1) == "资料");
        });
    }
}
