using DropPocket.Core;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DropPocket.Tests;

internal static partial class Program
{
    private static void RenderChecks(string output, bool icons)
    {
        Directory.CreateDirectory(output);
        Check("WPF window, native templates and physical layout at 100%, 150% and 200%", () =>
        {
            using var sample = new Sandbox();
            var w = new PocketWindow { ShowInTaskbar = false, ShowActivated = false, Opacity = 0, IsHitTestVisible = false };
            try
            {
                w.Show();
                w.UseAppearance(Appearance.Light);
                var dpi = VisualTreeHelper.GetDpi(w.Surface);
                Console.WriteLine($"Window DPI scale: {dpi.DpiScaleX:0.00} x {dpi.DpiScaleY:0.00}");
                var sizes = new (int X, int Y)[] { (432, 540), (354, 368), (410, 434), (620, 620) };
                void Snapshot(string name, double scale = 1)
                {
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
                w.Width = 432; w.Height = 540;
                Snapshot("empty", 1.5);
                if (icons)
                {
                    DrawingImage image = (DrawingImage)w.FindResource("Brand");
                    WriteIcon(image, Path.Combine(output, "DropPocket.ico"));
                }
                Click(w.HelpButton);
                Snapshot("help", 1.5);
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
                Click(w.EditTabButton);
                Snapshot("manage", 1.5);
                AssertInside(w.SaveTabButton, w.Surface);
                Click(w.SaveTabButton);
                Click(w.ZipButton);
                Snapshot("zip", 1.5);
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
                    AssertInside(w.ClearButton, w.Surface);
                    AssertInside(w.CopyButton, w.Surface);
                    AssertInside(w.ZipButton, w.Surface);
                    AssertInside(w.NewTabButton, w.Surface);
                    AssertInside(w.EditTabButton, w.Surface);
                    AssertInside(w.Handle, w.Surface);
                    AssertInside(w.PrivacyText, w.Surface);
                }
                w.Width = 432; w.Height = 540;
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
                Snapshot("overflow", 1.5);
                AssertInside(Control<Button>(w, "AllTabsButton"), w.Surface);
                Require(Control<Button>(w, "AllTabsButton").IsVisible);
                Require(!w.NewTabButton.IsEnabled);
                var lastTab = w.Model;
                var menu = w.TabMenu();
                Require(menu.Items.Count == 9);
                ((MenuItem)menu.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Require(lastTab != w.Model);
                ((MenuItem)menu.Items[8]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Require(lastTab == w.Model);
                AssertInside(w.AddButton, w.Surface);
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
