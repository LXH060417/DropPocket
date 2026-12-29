using DropPocket.Core;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Interop;

namespace DropPocket.Tests;

internal static partial class Program
{
    private static void RenderChecks(string output, bool icons)
    {
        Directory.CreateDirectory(output);
        Check("WPF window, native templates and physical layout at 100%, 150% and 200%", () =>
        {
            using var sample = new Sandbox();
            var w = new PocketWindow { ShowInTaskbar = false, ShowActivated = false, Opacity = 0, IsHitTestVisible = false, Focusable = false };
            try
            {
                // A hidden, non-activating measurement surface. The application window
                // stays closed, so snapshot runs never take over the user's desktop.
                var options = new HwndSourceParameters("DropPocket layout")
                {
                    WindowStyle = unchecked((int)0x88000000), // WS_POPUP | WS_DISABLED (no WS_VISIBLE)
                    ExtendedWindowStyle = 0x08000080,         // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                    Width = 1,
                    Height = 1
                };
                using var source = new HwndSource(options);
                w.Content = null;
                var host = new ContentControl
                {
                    Content = w.Surface,
                    Resources = w.Resources,
                    Width = w.Width,
                    Height = w.Height,
                    FontFamily = w.FontFamily,
                    FontSize = w.FontSize,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    VerticalContentAlignment = VerticalAlignment.Stretch,
                    Language = w.Language,
                    UseLayoutRounding = true,
                    SnapsToDevicePixels = true,
                    Focusable = false,
                    IsHitTestVisible = false
                };
                host.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "Ink");
                TextOptions.SetTextFormattingMode(host, TextFormattingMode.Display);
                TextOptions.SetTextRenderingMode(host, TextRenderingMode.Auto);
                source.SizeToContent = SizeToContent.WidthAndHeight;
                source.RootVisual = host;
                w.UseAppearance(Appearance.Light);
                var dpi = VisualTreeHelper.GetDpi(w.Surface);
                Console.WriteLine($"Window DPI scale: {dpi.DpiScaleX:0.00} x {dpi.DpiScaleY:0.00}");
                var sizes = new (int X, int Y)[] { (320, 320), (352, 380), (432, 540), (336, 332), (354, 368), (392, 432), (410, 434), (620, 620) };
                void Snapshot(string name, double scale = 1)
                {
                    host.Width = w.Width; host.Height = w.Height;
                    host.UpdateLayout();
                    w.Surface.UpdateLayout();
                    w.Dispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(() => { }));
                    w.Surface.UpdateLayout();
                    var bounds = VisualTreeHelper.GetDescendantBounds(w.Surface);
                    Console.WriteLine($"VIEW {name} render={w.Surface.RenderSize} bounds={bounds}");
                    var target = Bitmap(w.Surface, scale);
                    WritePng(target, Path.Combine(output, name + ".png"));
                }
                foreach (var (x, y) in sizes)
                {
                    w.Width = x; w.Height = y;
                    Snapshot($"empty-{x}");
                    AssertInside(w.AddButton, w.Surface);
                    AssertInside(w.CloseButton, w.Surface);
                }
                w.Width = 352; w.Height = 380;
                Snapshot("empty", 1.5);
                var captions = Children<TextBlock>(w.MainPanel).Where(t => t.IsVisible && !string.IsNullOrWhiteSpace(t.Text)).ToArray();
                Require(captions.Length == 1 && captions[0] == w.DropPrompt);
                Require(w.AddButton.ActualWidth > w.Surface.ActualWidth * .9 && w.AddButton.ActualHeight > w.Surface.ActualHeight * .65);
                Require(w.AddMenuButton.IsVisible && !w.ActiveName.IsVisible);
                w.Fold(EdgeSide.Right);
                Snapshot("mini-empty", 2);
                Require(w.MiniArrow.IsVisible && !w.MiniCount.IsVisible);
                w.Expand();
                host.Width = w.Width; host.Height = w.Height; host.UpdateLayout();
                w.UseAppearance(Appearance.Dark);
                Snapshot("empty-dark", 1.5);
                w.UseAppearance(Appearance.Light);
                Click(w.AddMenuButton);
                Snapshot("empty-add", 1.5);
                AssertInside(w.AddFirstFolder, w.Surface);
                var escape = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, source, 0, System.Windows.Input.Key.Escape)
                { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent };
                w.RaiseEvent(escape);
                Require(escape.Handled && w.FlyoutLayer.Visibility == Visibility.Collapsed);
                if (icons)
                {
                    DrawingImage image = (DrawingImage)w.FindResource("Brand");
                    WriteIcon(image, Path.Combine(output, "DropPocket.ico"));
                }
                Click(w.HelpButton);
                Snapshot("help", 1.5);
                Click(w.KeyGuide); Snapshot("shortcuts", 1.5); AssertInside(w.KeyGuide, w.Surface);
                Click(w.ConfirmDialog);
                foreach (var name in new[] { "图片", "待发送" })
                {
                    Click(w.NewTabButton);
                    w.PocketName.Text = name;
                    Click(w.SaveTabButton);
                }
                Click((Button)w.TabStrip.Children[0]);
                Click(w.EditTabButton);
                w.PocketName.Text = "工作";
                Click(w.SaveTabButton);
                string[] sources = new[]{
                    ("项目文档","封面设计","作品封面.png"),
                    ("项目文档","方案终稿","交付说明.pdf"),
                    ("素材库","附件","素材清单.xlsx"),
                    ("图片库","摄影","作品封面.png"),
                    ("项目文档","设计文件","演示源文件.zip"),
                }.Select(t =>
                {
                    var file = Path.Combine(sample.MakeFolder(Path.Combine(t.Item1, t.Item2)), t.Item3);
                    File.WriteAllBytes(file, new byte[t.Item3.EndsWith("png", StringComparison.Ordinal) ? 1_246_208 : t.Item3.EndsWith("zip", StringComparison.Ordinal) ? 3_184_734 : 122_880]);
                    return file;
                }).ToArray();
                w.Receive(FileTransfer.Pack(sources.Take(2).ToArray()), DragDropEffects.Copy);
                Snapshot("two", 1.5);
                w.Receive(FileTransfer.Pack(sources.Skip(2).ToArray()), DragDropEffects.Copy);
                Snapshot("all", 1.5);
                w.Files.ScrollIntoView(w.Model.Items[0]);
                w.Model.Items[3].Selected = false;
                w.Model.Items[4].Selected = false;
                Snapshot("selected", 1.5);
                Require(!w.CopyButton.IsVisible && !w.ZipButton.IsVisible);
                Require(w.CountText.Text == "3 / 5" && w.HandleText.Text == "拖出");
                var footerText = Children<TextBlock>(w.ExportBar).Where(t => t.IsVisible && !string.IsNullOrWhiteSpace(t.Text)).ToArray();
                Require(footerText.Length == 2 && footerText.Contains(w.HandleText) && footerText.Contains(w.CountText));
                Click(w.Handle);
                Snapshot("actions", 1.5);
                Require(w.ExportFlyout.IsVisible && w.CopyButton.IsVisible && w.ZipButton.IsVisible);
                var cancelAction = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, source, 0, System.Windows.Input.Key.Escape)
                { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent };
                w.RaiseEvent(cancelAction);
                Require(cancelAction.Handled && w.FlyoutLayer.Visibility == Visibility.Collapsed && w.Model.SelectedCount == 3);
                w.Model.SelectAll(false);
                Snapshot("none", 1.5);
                Require(!w.Handle.IsEnabled && w.CountText.Text == "0 / 5");
                foreach (var entry in w.Model.Items.Take(3)) entry.Selected = true;
                Require(Children<TextBlock>(w.Files).Count(t => t.Name == "Filename" && t.IsVisible) == 5);
                Require(!Children<TextBlock>(w.Files).Any(t => t.Name is "Folder" or "FileSize" && t.IsVisible));
                Require(Children<TextBlock>(w.Files).Count(t => t.Name == "SourceLabel" && t.IsVisible) == 2);
                Require(Children<Button>(w.Files).All(b => b.Opacity == 0 || !b.IsVisible));
                Require(!w.TabStrip.IsVisible && !w.SummaryLine.IsVisible && !w.PrivacyText.IsVisible);
                Require(!Children<TextBlock>(w.MainPanel).Any(t => t.IsVisible && t.Text.Contains("Ctrl+")));
                Click(w.MoreButton);
                Snapshot("more", 1.5);
                Click(w.DetailsButton);
                Snapshot("details", 1.5);
                var area = System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(w.AllBox);
                Require(w.SizeSummary.TranslatePoint(new Point(0, w.SizeSummary.ActualHeight), w.ExportBar).Y <= area.Bottom + 1);
                AssertInside(w.SizeSummary, w.AllBox);
                AssertInside(w.SizeSummary, w.ExportBar);
                AssertInside(w.CountText, w.AllBox);
                AssertInside(w.SizeSummary, w.Surface);
                AssertInside((ListBoxItem)w.Files.ItemContainerGenerator.ContainerFromIndex(4), w.Files);
                Require(w.SizeSummary.TranslatePoint(new Point(0, 0), w.Surface).Y >= w.CountText.TranslatePoint(new Point(0, w.CountText.ActualHeight), w.Surface).Y - 1);
                Require(Children<TextBlock>(w.Files).Any(t => t.Name == "Folder" && t.IsVisible));
                Click(w.MoreButton); Click(w.DetailsButton);
                w.Files.ScrollIntoView(w.Model.Items[0]);
                Click(w.AllTabsButton); Snapshot("pockets", 1.5); w.DismissMenu();
                Click(w.AddMenuButton); Snapshot("add", 1.5); w.DismissMenu();
                w.ShowRowOptions(w.Model.Items[2], new Point(182, 162));
                Snapshot("row-menu", 1.5); w.DismissMenu();
                var stalled = new TaskCompletionSource<string[]>();
                w.Picker = (_, _) => stalled.Task;
                Click(w.AddMore);
                Snapshot("picker", 1.5);
                AssertInside(w.CancelPick, w.Surface);
                Click(w.CancelPick);
                Until(() => !w.Picking);
                stalled.TrySetResult([]);
                w.UseAppearance(Appearance.Dark);
                Snapshot("dark", 1.5);
                Click(w.Handle); Snapshot("actions-dark", 1.5); w.DismissMenu();
                Click(w.MoreButton); Snapshot("more-dark", 1.5); w.DismissMenu();
                Click(w.AllTabsButton); Snapshot("pockets-dark", 1.5); w.DismissMenu();
                Click(w.EditTabButton);
                Snapshot("manage", 1.5);
                AssertInside(w.SaveTabButton, w.Surface);
                Click(w.SaveTabButton);
                Click(w.Handle); Click(w.ZipButton);
                Snapshot("zip", 1.5);
                Require(!w.ZipHint.IsVisible);
                w.Preserve.IsChecked = true; Click(w.Preserve); Snapshot("zip-folders", 1.5);
                Require(w.ZipHint.IsVisible);
                AssertInside(w.SaveZip, w.Surface);
                Click(w.CancelZip);
                w.ShowSettings();
                w.DarkOption.IsChecked = true;
                Snapshot("settings", 1.5);
                AssertInside(w.SaveSettingsButton, w.Surface);
                Click(w.SaveSettingsButton);
                Require(w.SettingsLayer.Visibility == Visibility.Collapsed);
                Click(Children<Button>(w.StatusBar).Single(b => b.Visibility == Visibility.Visible));
                w.Fold(EdgeSide.Left);
                Snapshot("mini", 2);
                Require(w.Surface.ActualWidth < 100 && w.Surface.ActualHeight < 105);
                Require(w.MiniCount.Text.Contains("5"));
                AssertInside(w.MiniCount, w.Surface);
                w.Expand();
                host.Width = w.Width; host.Height = w.Height; host.UpdateLayout();
                w.UseAppearance(Appearance.Light);
                w.Surface.UpdateLayout();
                w.Dispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(() => { }));
                Require(!w.Compact && w.Handle.IsVisible);
                var fifth = w.Files.ItemContainerGenerator.ContainerFromIndex(4) as ListBoxItem;
                Require(fifth != null);
                AssertInside(fifth!, w.Files);
                var row = w.Files.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;
                Require(row != null && row.ActualHeight > 20);
                var remove = Children<Button>(row!).Single(b => b.Visibility == Visibility.Visible);
                Click(remove);
                Require(w.Model.Items.Count == 4 && w.Model.CanUndo);
                Require(w.UndoButton.Visibility == Visibility.Visible);
                Snapshot("undo", 1.5);
                Click(w.UndoButton);
                Require(w.Model.Items[0].FullPath == sources[0] && w.Model.Items.Count == 5);
                Require(w.Model.SelectedCount == 3);
                Click(Children<Button>(w.StatusBar).Single(b => b.Visibility == Visibility.Visible));
                Snapshot("restored", 1.5);
                foreach (var (x, y) in sizes)
                {
                    w.Width = x; w.Height = y;
                    w.Files.ScrollIntoView(w.Model.Items[0]);
                    Snapshot($"list-{x}", x == 410 ? 1.5 : 1);
                    AssertInside(w.AllBox, w.Surface);
                    AssertInside(w.MoreButton, w.Surface);
                    Require(!w.CopyButton.IsVisible && !w.ZipButton.IsVisible);
                    Click(w.Handle); w.Surface.UpdateLayout();
                    AssertInside(w.CopyButton, w.Surface);
                    AssertInside(w.ZipButton, w.Surface);
                    var bottom = w.ExportFlyout.TranslatePoint(new Point(0, w.ExportFlyout.ActualHeight), w.Surface);
                    Require(bottom.Y < w.Handle.TranslatePoint(new Point(0, 0), w.Surface).Y);
                    w.DismissMenu();
                    AssertInside(w.AllTabsButton, w.Surface);
                    AssertInside(w.AddMenuButton, w.Surface);
                    AssertInside(w.Handle, w.Surface);
                    Require(!w.PrivacyText.IsVisible && !w.SizeSummary.IsVisible);
                    Require(!w.ClearButton.IsVisible && !w.TabStrip.IsVisible);
                    Click(w.AllTabsButton);
                    w.Surface.UpdateLayout();
                    AssertInside(w.NewTabButton, w.Surface);
                    AssertInside(w.EditTabButton, w.Surface);
                    w.DismissMenu();
                }
                w.Width = 352; w.Height = 380;
                File.Move(sources[1], sources[1] + ".renamed");
                Require(w.BuildPayload() is null);
                Snapshot("missing", 1.5);
                w.Width = 354; w.Height = 368;
                Snapshot("missing-small", 2);
                AssertInside(w.Handle, w.Surface);
                Click(w.ClearButton);
                Snapshot("clear-small", 2);
                AssertInside(w.ConfirmDialog, w.Surface);
                Click(w.CancelDialog);
                w.Model.Clear();
                w.Receive(new DataObject("not a file"), DragDropEffects.Copy);
                Snapshot("unsupported", 1.5);
                for (int i = 4; i <= 9; i++)
                {
                    Click(w.NewTabButton);
                    w.PocketName.Text = "客户项目方案 " + i;
                    Click(w.SaveTabButton);
                }
                Click(w.AllTabsButton);
                Snapshot("overflow", 1.5);
                AssertInside(Control<Button>(w, "AllTabsButton"), w.Surface);
                Require(Control<Button>(w, "AllTabsButton").IsVisible);
                Require(!w.NewTabButton.IsEnabled);
                var lastTab = w.Model;
                Require(w.TabStrip.Children.Count == 9);
                Click((Button)w.TabStrip.Children[0]);
                Require(lastTab != w.Model);
                Click(w.AllTabsButton);
                Click((Button)w.TabStrip.Children[8]);
                w.Surface.UpdateLayout();
                Require(lastTab == w.Model);
                AssertInside(w.AddButton, w.Surface);
                w.Width = 320; w.Height = 320;
                var review = sample.MakeFolder("定稿");
                var final = Path.Combine(review, "项目展示与交付说明_客户验收完成_修订版_v12.pdf");
                File.WriteAllText(final, "proof");
                w.Model.Collect([final, review]);
                Until(() => w.Model.Items.All(e => !e.Pending));
                Snapshot("long", 2);
                Require(w.PrivacyText.IsVisible);
                var names = Children<TextBlock>(w.Files).Where(t => t.Name == "Filename" && t.IsVisible).ToArray();
                Require(names.Any(x => x.Text.Contains("…") && x.Text.EndsWith(".pdf")));
                var check = w.AllBox.TranslatePoint(new Point(w.AllBox.ActualWidth, 0), w.Surface);
                var start = w.Handle.TranslatePoint(new Point(0, 0), w.Surface);
                Require(check.X < start.X, "Footer controls overlap in the minimum window");
                Click(w.MoreButton); Snapshot("more-small", 1.5); AssertInside(w.MoreFlyout, w.Surface); AssertInside(w.HelpButton, w.MoreFlyout);
                Click(w.SettingsButton); Snapshot("settings-small", 1.5); AssertInside(w.SaveSettingsButton, w.Surface); Click(w.CancelPreferences);
                Click(w.Handle); Click(w.ZipButton); Snapshot("zip-small", 1.5); AssertInside(w.SaveZip, w.Surface); Click(w.CancelZip);
                Click(w.AllTabsButton); Click(w.EditTabButton); Snapshot("manage-small", 1.5);
                AssertInside(w.SaveTabButton, w.Surface); AssertInside(w.DeleteTabButton, w.Surface);
            }
            finally { w.Close(); }
        });
    }

    private static IEnumerable<T> Children<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typed) yield return typed;
            foreach (var nested in Children<T>(child)) yield return nested;
        }
    }

    private static void AssertInside(FrameworkElement target, FrameworkElement root)
    {
        var pos = target.TranslatePoint(new Point(0, 0), root);
        Require(target.ActualWidth > 2 && target.ActualHeight > 2 && pos.X >= -1 && pos.Y >= -1
            && pos.X + target.ActualWidth <= root.ActualWidth + 1 && pos.Y + target.ActualHeight <= root.ActualHeight + 1,
            $"Clipped {target.Name} at {pos} ({target.ActualWidth}x{target.ActualHeight})");
    }

    private static BitmapSource Bitmap(FrameworkElement root, double factor)
    {
        var visual = new DrawingVisual();
        var region = new Rect(0, 0, root.ActualWidth, root.ActualHeight);
        using (var dc = visual.RenderOpen())
            dc.DrawRectangle(new VisualBrush(root) { Viewbox = region, ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill }, null, region);
        var target = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth * factor),
            (int)Math.Ceiling(root.ActualHeight * factor), 96 * factor, 96 * factor, PixelFormats.Pbgra32);
        target.Render(visual);
        return target;
    }

    private static byte[] Png(BitmapSource bm)
    {
        using var stream = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bm));
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static void WritePng(BitmapSource bm, string path) => File.WriteAllBytes(path, Png(bm));

    private static void WriteIcon(DrawingImage image, string path)
    {
        int[] sizes = [16, 24, 32, 40, 48, 64, 128, 256];
        var images = sizes.Select(size =>
        {
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen()) dc.DrawImage(image, new Rect(0, 0, size, size));
            var bm = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bm.Render(v);
            return Png(bm);
        }).ToArray();
        using var bw = new BinaryWriter(File.Create(path));
        bw.Write((ushort)0); bw.Write((ushort)1); bw.Write((ushort)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            bw.Write((byte)sizes[i]); bw.Write((byte)sizes[i]); bw.Write((ushort)0);
            bw.Write((ushort)1); bw.Write((ushort)32);
            bw.Write(images[i].Length); bw.Write(offset);
            offset += images[i].Length;
        }
        foreach (var bytes in images) bw.Write(bytes);
    }
}
