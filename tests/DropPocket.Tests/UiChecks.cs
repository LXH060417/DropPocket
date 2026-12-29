using DropPocket.Core;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace DropPocket.Tests;

internal static partial class Program
{
    private static void UiChecks()
    {
        Check("Window clamp respects negative coordinates and the work area", () =>
        {
            Require(ScreenBounds.Fit(-2400, 1300, 640, 740, -1920, 40, 0, 1080) == (-1920, 340, 640, 740));
            Require(ScreenBounds.Fit(630, 40, 820, 820, 0, 0, 1280, 700) == (460, 0, 820, 700));
            Require(ScreenBounds.Fit(12, 70, 500, 410, 0, 0, 1536, 824) == (12, 70, 500, 410));
        });
        Check("App starts empty, copy-only, pinned, and the pin toggles", () =>
        {
            var w = new PocketWindow();
            Require(w.Topmost && w.AllowDrop);
            Require(w.EmptyView.Visibility == Visibility.Visible && w.ListViewPane.Visibility == Visibility.Collapsed);
            Require(!w.Handle.IsEnabled && w.PrivacyText.Text.Contains("路径"));
            Click(w.PinButton);
            Require(!w.Topmost);
            Click(w.PinButton);
            Require(w.Topmost);
            w.Close();
        });
        Check("WPF input, selection, output and cancellation do not remove references", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            var data = FileTransfer.Pack(sample.Sources);
            Require(w.Receive(data, DragDropEffects.Move) == DragDropEffects.None);
            Require(w.Model.Items.Count == 0 && !string.IsNullOrWhiteSpace(w.StatusText.Text));
            Require(w.Receive(data, DragDropEffects.Copy | DragDropEffects.Move) == DragDropEffects.Copy);
            Require(w.Model.Items.Count == 2 && w.Files.Items.Count == 2);
            Require(w.ListViewPane.Visibility == Visibility.Visible && w.EmptyView.Visibility == Visibility.Collapsed);
            Require(w.Handle.IsEnabled && w.AllBox.IsChecked == true);
            w.Model.Items[0].Selected = false;
            Require(w.AllBox.IsChecked == null);
            Require(w.BuildPayload()!.GetFileDropList()[0] == sample.Sources[1]);
            Require(w.CountText.Text.Contains("1"));
            Click(w.AllBox);
            Require(w.Model.SelectedCount == 2);
            Click(w.AllBox);
            Require(w.Model.SelectedCount == 0 && !w.Handle.IsEnabled);
            Require(w.BuildPayload() == null);
            w.Model.SelectAll(true);
            Click(w.ClearButton);
            Require(w.Overlay.Visibility == Visibility.Visible);
            Click(w.CancelDialog);
            Require(w.Model.Items.Count == 2);
            Click(w.ClearButton);
            Click(w.ConfirmDialog);
            Require(w.Model.Items.Count == 0 && w.EmptyView.Visibility == Visibility.Visible);
            sample.AssertSources();
            w.Close();
        });
        Check("WPF reports invalid paths rather than exporting a partial selection", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            w.Receive(FileTransfer.Pack(sample.Sources), DragDropEffects.Copy);
            var changed = Path.Combine(sample.Root, "moved.txt");
            File.Move(sample.Sources[0], changed);
            Require(w.BuildPayload() == null && w.Model.UnavailableCount == 1);
            Require(!string.IsNullOrEmpty(w.StatusText.Text));
            w.Model.Items[0].Selected = false;
            Require(w.BuildPayload()!.GetFileDropList().Count == 1);
            File.Move(changed, sample.Sources[0]);
            Click(w.RefreshButton);
            Require(w.Model.UnavailableCount == 0);
            Click(w.HelpButton);
            Require(w.Overlay.Visibility == Visibility.Visible);
            Require(w.Receive(FileTransfer.Pack(sample.Sources), DragDropEffects.Copy) == DragDropEffects.None);
            Click(w.ConfirmDialog);
            Require(w.Overlay.Visibility != Visibility.Visible && w.Model.Items.Count == 2);
            w.Close();
            Require(w.Model.Items.Count == 0);
            sample.AssertSources();
        });
        Check("A drop containing no supported file returns None and keeps the empty page", () =>
        {
            using var sample = new Sandbox();
            var w = new PocketWindow();
            var data = FileTransfer.Pack([Path.GetPathRoot(sample.Root)!]);
            Require(w.Receive(data, DragDropEffects.Copy) == DragDropEffects.None);
            Require(w.Model.Items.Count == 0 && w.EmptyView.Visibility == Visibility.Visible);
            Require(w.StatusText.Text.Contains("根目录"));
            w.Close();
        });
        Check("Different rejected kinds can be inspected together", () =>
        {
            using var sample = new Sandbox();
            var w = new PocketWindow();
            var incoming = new DataObject(DataFormats.FileDrop, new[] { Path.GetPathRoot(sample.Root)!, @"\\remote\share\demo.txt" });
            w.Receive(incoming, DragDropEffects.Copy);
            string reasons = w.StatusBar.ToolTip as string ?? "";
            Require(reasons.Contains("根目录") && reasons.Contains("网络"));
            w.Close();
        });
        Check("A second window starts with no history", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(sample.Sources);
            w.Close();
            Require(w.Model.Items.Count == 0);
            var fresh = new PocketWindow();
            Require(fresh.Model.Items.Count == 0);
            fresh.Close();
        });
    }

    private static void Click(ButtonBase button)
    {
        Require(button.IsEnabled);
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
    }
}
