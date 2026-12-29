namespace DropPocket.Core;

internal readonly record struct TreeEntry(string FullPath, bool Folder, long Length, DateTime Modified);

/// <summary>Iterative local-only walk shared by size calculation and ZIP creation.</summary>
internal static class FileTree
{
    internal static IEnumerable<TreeEntry> Walk(string root, CancellationToken token)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.TryPop(out var path))
        {
            token.ThrowIfCancellationRequested();
            var info = LocalFiles.Inspect(path);
            if (info.Problem == Problem.Directory)
            {
                if (info.Path.Length <= 3) throw new IOException("不能收集磁盘根目录。");
                yield return new TreeEntry(info.Path, true, 0, Directory.GetLastWriteTimeUtc(path));
                foreach (var child in Directory.EnumerateFileSystemEntries(info.Path))
                {
                    token.ThrowIfCancellationRequested();
                    pending.Push(child);
                }
            }
            else if (info.Problem == Problem.None)
            {
                var f = new FileInfo(info.Path);
                yield return new TreeEntry(info.Path, false, f.Length, f.LastWriteTimeUtc);
            }
            else throw new IOException("文件夹中有无法访问的项目、链接或云端占位文件。");
        }
    }

    public static bool IsChild(string candidate, string directory) =>
        candidate.Length > directory.Length && candidate[directory.Length] == Path.DirectorySeparatorChar &&
        candidate.StartsWith(directory, StringComparison.OrdinalIgnoreCase);

    internal static bool ReadFailure(Exception e) => e is IOException or UnauthorizedAccessException
        or System.Security.SecurityException or NotSupportedException or ArgumentException;

    internal static long? SizeOf(string folder, CancellationToken token)
    {
        try { return Walk(folder, token).Sum(x => x.Length); }
        catch (Exception e) when (ReadFailure(e) || e is OverflowException) { return null; }
    }
}