using System.Security;

namespace DropPocket.Core;

public static class LocalFiles
{
    // RECALL_ON_OPEN and RECALL_ON_DATA_ACCESS must not cause content hydration.
    private const FileAttributes RecallFlags = (FileAttributes)0x00040000 | (FileAttributes)0x00400000;

    public static Problem Classify(FileAttributes flags)
    {
        if ((flags & (FileAttributes.Offline | RecallFlags)) != 0) return Problem.Cloud;
        if ((flags & FileAttributes.ReparsePoint) != 0) return Problem.Link;
        if ((flags & FileAttributes.Directory) != 0) return Problem.Directory;
        if ((flags & FileAttributes.Device) != 0) return Problem.Invalid;
        return Problem.None;
    }

    public static Inspection Inspect(string path) => new Batch().Inspect(path);

    private static bool Reserved(string file)
    {
        var stem = file.Split('.', 2)[0].TrimEnd().ToUpperInvariant();
        if (stem is "CON" or "NUL" or "AUX" or "PRN" or "CONIN$" or "CONOUT$") return true;
        return stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal)
            || stem.StartsWith("LPT", StringComparison.Ordinal)) && "0123456789¹²³".Contains(stem[3]);
    }

    /// <summary>Cache directory checks only for one intake or drag, never between operations.</summary>
    internal sealed class Batch
    {
        private readonly Dictionary<string, Problem> _parents = new(StringComparer.OrdinalIgnoreCase);

        public Inspection Inspect(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return new("", Problem.Invalid);
            var candidate = raw.Replace('/', '\\');
            if (candidate.StartsWith(@"\\?\", StringComparison.Ordinal) ||
                candidate.StartsWith(@"\\.\", StringComparison.Ordinal)) return new(raw, Problem.Invalid);
            if (candidate.StartsWith(@"\\", StringComparison.Ordinal)) return new(raw, Problem.Network);
            if (candidate.Length < 3 || !char.IsAsciiLetter(candidate[0]) || candidate[1] != ':' ||
                candidate[2] != '\\' || candidate.IndexOf(':', 2) >= 0 || candidate.IndexOf('\0') >= 0)
                return new(raw, Problem.Invalid);

            try
            {
                string full = Path.GetFullPath(candidate);
                string root = full[..3];

                var segments = full[3..].Split('\\', StringSplitOptions.RemoveEmptyEntries);
                if (segments.Any(Reserved)) return new(full, Problem.Invalid);
                if (!_parents.TryGetValue(root, out Problem drive))
                {
                    drive = new DriveInfo(root).DriveType switch
                    {
                        DriveType.Network => Problem.Network,
                        DriveType.Fixed or DriveType.Removable or DriveType.CDRom or DriveType.Ram => Problem.None,
                        _ => Problem.Unavailable
                    };
                    _parents[root] = drive;
                }
                if (drive != Problem.None) return new(full, drive);
                if (full.Length == 3) return new(full, Problem.Directory);
                if (segments.Length == 0) return new(full, Problem.Invalid);

                // Check each ancestor before descending into it: a directory junction
                // or a symlink can otherwise lead off the local volume.
                string folder = root;
                for (int i = 0; i < segments.Length - 1; i++)
                {
                    folder = Path.Combine(folder, segments[i]);
                    if (!_parents.TryGetValue(folder, out var reason))
                    {
                        var type = Classify(File.GetAttributes(folder));
                        reason = type == Problem.Directory ? Problem.None : type == Problem.None ? Problem.Invalid : type;
                        _parents[folder] = reason;
                    }
                    if (reason != Problem.None) return new(full, reason);
                }
                return new(full, Classify(File.GetAttributes(full)));
            }
            catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
            { return new(raw, Problem.Missing); }
            catch (Exception error) when (error is ArgumentException or PathTooLongException or NotSupportedException)
            { return new(raw, Problem.Invalid); }
            catch (Exception error) when (error is UnauthorizedAccessException or IOException or SecurityException)
            { return new(raw, Problem.Unavailable); }
        }
    }
}
