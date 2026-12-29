using DropPocket.Core;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace DropPocket;

/// <summary>Keep the extension and version tail when a narrow row needs an ellipsis.</summary>
internal sealed class FileNameText : TextBlock
{
    public FileNameText()
    {
        DataContextChanged += (_, _) => UpdateLabel();
        SizeChanged += (_, e) => { if (e.WidthChanged) UpdateLabel(); };
        Loaded += (_, _) => UpdateLabel();
    }

    private void UpdateLabel()
    {
        if (DataContext is not Entry item) { Text = ""; return; }
        AutomationProperties.SetName(this, item.Name);
        if (ActualWidth < 1 || item.IsFolder) { Text = item.Name; return; }
        var face = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        var scale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        bool Fits(string candidate) => new FormattedText(candidate, CultureInfo.CurrentUICulture,
            FlowDirection, face, FontSize, Brushes.Black, null, TextOptions.GetTextFormattingMode(this), scale)
            .WidthIncludingTrailingWhitespace <= ActualWidth - 1;
        Text = Fit(item.Name, Fits);
    }

    internal static string Fit(string name, Func<string, bool> fits)
    {
        if (fits(name)) return name;
        int[] starts = StringInfo.ParseCombiningCharacters(name);
        if (starts.Length <= 2) return name;
        int suffix = Path.GetExtension(name).Length;
        int tail = Math.Min(starts.Length / 2, Math.Clamp(suffix + 3, 4, 11));
        // Prefer the complete extension in tight spaces, keeping at least the first character.
        while (tail > 1 && !fits(name[..starts[1]] + "…" + name[starts[^tail]..])) tail--;
        string end = "…" + name[starts[^tail]..];
        int lo = 1, hi = starts.Length - tail - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (fits(name[..starts[mid]] + end)) lo = mid;
            else hi = mid - 1;
        }
        return name[..starts[lo]] + end;
    }
}
