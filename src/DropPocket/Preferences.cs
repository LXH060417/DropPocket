using System.IO;
using System.Text.Json;

namespace DropPocket;

internal enum Appearance { System, Light, Dark }
internal enum EdgeSide { None, Left, Right }

/// <summary>Non-content settings only. No list, pocket label, path or clipboard data.</summary>
internal sealed record Preferences(Appearance Theme = Appearance.System, bool Dock = true,
    bool AutoFold = true, bool Tray = true, bool Shortcut = true)
{
    internal static string Location => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "LXH", "DropPocket", "preferences.json");

    internal static Preferences Read(string path)
    {
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 4096) return new();
            var p = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path));
            return p is not null && Enum.IsDefined(p.Theme) ? p : new();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        { return new(); }
    }

    internal bool Write(string path)
    {
        string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        bool own = false;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var output = new FileStream(pending, FileMode.CreateNew, FileAccess.Write))
            {
                own = true;
                JsonSerializer.Serialize(output, this);
            }
            File.Move(pending, path, true);
            own = false;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
        finally
        {
            if (own) try { File.Delete(pending); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}

internal static class DockPolicy
{
    internal static EdgeSide Pick(double left, double right, double workLeft, double workRight, double scale)
    {
        var a = Math.Abs(left - workLeft);
        var b = Math.Abs(right - workRight);
        if (Math.Min(a, b) > 20 * scale) return EdgeSide.None;
        return a < b ? EdgeSide.Left : EdgeSide.Right;
    }
    internal static bool MayFold(Preferences prefs, EdgeSide edge, bool busy, bool pointerInside)
        => prefs.Dock && prefs.AutoFold && edge != EdgeSide.None && !busy && !pointerInside;
}