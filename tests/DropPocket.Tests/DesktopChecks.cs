using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace DropPocket.Tests;

internal static partial class Program
{
    private static void DesktopChecks()
    {
        Check("Dock distance is in monitor pixels, including negative work areas", () =>
        {
            Require(DockPolicy.Pick(-1900, -1300, -1920, 0, 1.5) == EdgeSide.Left);
            Require(DockPolicy.Pick(-560, -12, -1920, 0, 1) == EdgeSide.Right);
            Require(DockPolicy.Pick(50, 550, 0, 2000, 1.5) == EdgeSide.None);
            Require(DockPolicy.Pick(100, 2000, 0, 1980, 2) == EdgeSide.Right);
        });
        Check("Folding requires an idle docked window and stops inside dialogs", () =>
        {
            var p = new Preferences();
            Require(DockPolicy.MayFold(p, EdgeSide.Left, false, false));
            Require(!DockPolicy.MayFold(p, EdgeSide.Right, true, false));
            Require(!DockPolicy.MayFold(p, EdgeSide.Left, false, true));
            Require(!DockPolicy.MayFold(p, EdgeSide.None, false, false));
            Require(!DockPolicy.MayFold(p with { AutoFold = false }, EdgeSide.Left, false, false));
            Require(!DockPolicy.MayFold(p with { Dock = false }, EdgeSide.Right, false, false));
        });
        Check("Preferences store only display switches, with a safe fallback for corrupt content", () =>
        {
            using var sample = new Sandbox();
            string path = Path.Combine(sample.Root, "prefs.json");
            var expected = new Preferences(Appearance.Dark, false, false, true, false);
            Require(expected.Write(path));
            Require(Preferences.Read(path) == expected);
            var json = File.ReadAllText(path);
            Require(!json.Contains(sample.Root) && !json.Contains("FullPath"));
            File.WriteAllText(path, "{");
            Require(Preferences.Read(path) == new Preferences());
            File.WriteAllText(path, "{\"Theme\":999}");
            Require(Preferences.Read(path).Theme == Appearance.System);
            Require(!expected.Write(sample.Root));
        });
        Check("Mini mode preserves item count, selected paths and normal window dimensions", () =>
        {
            using var files = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(files.Sources);
            w.Model.Items[1].Selected = false;
            var before = new Size(w.Width, w.Height);
            w.Fold(EdgeSide.Right);
            Require(w.Compact && w.Width < 110 && w.Height < 115);
            Require(w.Model.SelectedCount == 1 && w.Model.Items.Count == 2);
            w.Expand();
            Require(!w.Compact && new Size(w.Width, w.Height) == before);
            Require(w.BuildPayload()!.GetFileDropList().Count == 1);
            w.Close();
        });
        Check("Appearance toggles both contrast and background without resetting a pocket", () =>
        {
            var w = new PocketWindow();
            w.UseAppearance(Appearance.Light);
            var light = (SolidColorBrush)w.Surface.Background;
            w.UseAppearance(Appearance.Dark);
            var dark = (SolidColorBrush)w.Surface.Background;
            Require(dark.Color.R < 60 && light.Color.R > 210 && dark.Color != light.Color);
            Require(((SolidColorBrush)w.Foreground).Color.G > 180);
            w.ShowSettings();
            Require(((SolidColorBrush)w.FoldOption.Foreground).Color.R > 165);
            w.Close();
        });
    }
}
