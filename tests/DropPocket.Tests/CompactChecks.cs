using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace DropPocket.Tests;

internal static partial class Program
{
    private static void CompactChecks()
    {
        Check("A single instruction replaces the empty-page title and picker captions", () =>
        {
            var w = new PocketWindow();
            Require(w.ActiveName.Visibility == Visibility.Collapsed);
            Require(w.AddMenuButton.Visibility == Visibility.Visible);
            Require(Control<TextBlock>(w, "DropPrompt").Text == "拖入或点选文件");
            Require(AutomationProperties.GetName(w.AddButton).Contains("文件"));
            Require(!string.IsNullOrEmpty(AutomationProperties.GetName(w.AllTabsButton)));
            w.Close();
        });
        Check("One selection count and one short action stay in sync without modifying files", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(sample.Sources);
            Require(w.CountText.Text == "2 / 2" && w.HandleText.Text == "拖出");
            Click(w.AllBox);
            Require(!w.Handle.IsEnabled && w.CountText.Text == "0 / 2");
            w.Model.Items[0].Selected = true;
            Require(w.AllBox.IsChecked == null && w.CountText.Text == "1 / 2");
            Require(AutomationProperties.GetName(w.Handle).Contains("1"));
            Click(w.MoreButton); Click(w.DetailsButton);
            Require(w.CountText.Text == "1 / 2" && w.SizeSummary.Visibility == Visibility.Visible);
            Click(w.MoreButton); Click(w.DetailsButton);
            Require(w.CountText.Text == "1 / 2" && w.SizeSummary.Visibility == Visibility.Collapsed);
            w.Close(); sample.AssertSources();
        });
        Check("Clicking the drag handle offers two choices, cancelling either keeps the selection", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(sample.Sources);
            w.Model.Items[0].Selected = false;
            PickKind? shown = null;
            w.Picker = (kind, _) => { shown = kind; return Task.FromResult(Array.Empty<string>()); };
            Click(w.Handle);
            Require(Control<Border>(w, "ExportFlyout").Visibility == Visibility.Visible && shown == null);
            w.DismissMenu();
            Require(w.Model.SelectedCount == 1 && w.BuildPayload()!.GetFileDropList().Count == 1);
            Click(w.Handle); Click(w.ZipButton);
            Require(w.FlyoutLayer.Visibility == Visibility.Collapsed && w.ZipLayer.Visibility == Visibility.Visible);
            Click(w.CancelZip);
            Click(w.Handle); Click(w.CopyButton);
            Require(w.FlyoutLayer.Visibility == Visibility.Collapsed && shown == PickKind.CopyTo);
            Require(w.Model.SelectedCount == 1 && !w.Picking && w.Model.Items.Count == 2);
            w.Close(); sample.AssertSources();
        });
        Check("A drag still exports directly and never leaves the click menu open", () =>
        {
            using var files = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(files.Sources);
            bool sent = false;
            w.ExportTo((data, effects) =>
            {
                Require(effects == DragDropEffects.Copy);
                Require(data.GetFileDropList().Count == 2);
                Require(w.FlyoutLayer.Visibility == Visibility.Collapsed);
                sent = true; return DragDropEffects.Copy;
            });
            Require(sent && w.FlyoutLayer.Visibility == Visibility.Collapsed);
            w.Close(); files.AssertSources();
        });
        Check("ZIP notes only warn about relevant names, directories and hidden items", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(sample.Sources);
            Click(w.Handle); Click(w.ZipButton);
            Require(w.ZipHint.Visibility == Visibility.Collapsed);
            w.Preserve.IsChecked = true; Click(w.Preserve);
            Require(w.ZipHint.Visibility == Visibility.Visible && w.ZipHint.Text.Contains("目录名"));
            Click(w.CancelZip);
            string other = Path.Combine(sample.MakeFolder("副本"), Path.GetFileName(sample.Sources[0]));
            File.Copy(sample.Sources[0], other);
            w.Model.Collect([other]);
            Click(w.Handle); Click(w.ZipButton);
            Require(w.ZipHint.Text.Contains("重名") && !w.ZipHint.Text.Contains("隐藏"));
            Click(w.CancelZip);
            w.Model.Items[^1].Selected = false;
            Click(w.Handle); Click(w.ZipButton);
            Require(w.ZipHint.Visibility == Visibility.Collapsed);
            Click(w.CancelZip);
            w.Model.Collect([sample.MakeFolder("空目录")]); Until(() => w.Model.Items.All(x => !x.Pending));
            Click(w.Handle); Click(w.ZipButton);
            Require(w.ZipHint.Text.Contains("隐藏"));
            w.Close(); sample.AssertSources();
        });
        Check("Shortcut reference is opt-in and stays out of destructive confirmations", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            Click(w.MoreButton); Click(w.HelpButton);
            Require(w.DialogText.Text.Length < 90 && !w.DialogText.Text.Contains("Ctrl+"));
            var shortcuts = Control<Button>(w, "KeyGuide");
            Click(shortcuts);
            Require(w.DialogText.Text.Contains("Ctrl+D") && w.DialogText.Text.Contains("Ctrl+S"));
            Click(shortcuts); Require(!w.DialogText.Text.Contains("Ctrl+"));
            Click(w.ConfirmDialog); w.Model.Collect(sample.Sources); Click(w.MoreButton); Click(w.ClearButton);
            Require(shortcuts.Visibility == Visibility.Collapsed && w.CancelDialog.Visibility == Visibility.Visible);
            Click(w.CancelDialog); Require(w.Model.SelectedCount == 2);
            w.Close(); sample.AssertSources();
        });
        Check("Named and multiple pockets identify themselves, even with compact headers", () =>
        {
            var w = new PocketWindow();
            Click(w.AllTabsButton); Click(w.NewTabButton);
            w.PocketName.Text = "待发送"; Click(w.SaveTabButton);
            Require(w.ActiveName.Visibility == Visibility.Visible && w.ActiveName.Text == "待发送");
            Click(w.AllTabsButton); Click((Button)w.TabStrip.Children[0]);
            Require(w.ActiveName.Visibility == Visibility.Visible && w.ActiveName.Text == "默认");
            Click(w.AllTabsButton); Click(w.EditTabButton); Click(w.DeleteTabButton); Click(w.ConfirmDialog);
            Require(w.ActiveName.Visibility == Visibility.Visible && w.ActiveName.Text == "待发送");
            w.Close();
        });
    }
}
