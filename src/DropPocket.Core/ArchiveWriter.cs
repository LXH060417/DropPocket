using System.Diagnostics;
using System.IO.Compression;
using System.Text;

namespace DropPocket.Core;

public readonly record struct PackingProgress(string File, long Copied, long Total, int Count);
public readonly record struct PackingResult(string Destination, int Files, int Renamed, long Size);

/// <summary>Stream into a private sibling file. The final filename appears only after a complete close.</summary>
public static class ArchiveWriter
{
    private sealed record Source(string Path, bool Folder);
    private sealed record Part(TreeEntry Node, string Name);
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    public static PackingResult Create(IReadOnlyList<string> sources, string output, bool preserve,
        IProgress<PackingProgress>? progress = null, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (sources.Count == 0) throw new IOException("没有选中项目。");
        if (!output.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
            LocalFiles.Inspect(output).Problem != Problem.Missing)
            throw new IOException("请选用尚不存在的本地 ZIP 文件名。");
        string dest = Path.GetFullPath(output);
        string? directory = Path.GetDirectoryName(dest);
        if (directory is null || LocalFiles.Inspect(directory).Problem != Problem.Directory)
            throw new IOException("目标目录不存在或不受支持。");

        var roots = SourceRoots(sources, token);
        if (roots.Any(s => s.Folder && FileTree.IsChild(dest, s.Path)))
            throw new IOException("压缩包不能保存到正在打包的文件夹内。");

        var plan = Build(roots, preserve, token, out int renamed);
        long total = plan.Sum(p => p.Node.Length);
        progress?.Report(new("", 0, total, 0));
        token.ThrowIfCancellationRequested();
        string temp = Path.Combine(directory, ".droppocket-" + Guid.NewGuid().ToString("N") + ".tmp");
        bool own = false;
        try
        {
            int count = 0;
            long written = 0;
            var timer = Stopwatch.StartNew();
            byte[] buffer = new byte[128 * 1024];
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                own = true;
                using (var zip = new ZipArchive(file, ZipArchiveMode.Create, true, Encoding.UTF8))
                {
                    foreach (var part in plan)
                    {
                        token.ThrowIfCancellationRequested();
                        var node = part.Node;
                        if (LocalFiles.Inspect(node.FullPath).Problem != (node.Folder ? Problem.Directory : Problem.None))
                            throw new IOException("打包时有来源路径失效，请复查后重试。");
                        var item = zip.CreateEntry(part.Name, CompressionLevel.Optimal);
                        DateTime local = node.Modified.ToLocalTime();
                        if (local.Year >= 1980 && local.Year <= 2107) item.LastWriteTime = new DateTimeOffset(local);
                        if (node.Folder) continue;
                        using var input = new FileStream(node.FullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan);
                        if (input.Length != node.Length || File.GetLastWriteTimeUtc(node.FullPath) != node.Modified)
                            throw new IOException("打包期间有文件发生变化，请复查后重试。");
                        using var stream = item.Open();
                        int n;
                        while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            token.ThrowIfCancellationRequested();
                            stream.Write(buffer, 0, n);
                            written += n;
                            if (timer.ElapsedMilliseconds >= 90 || written == total || written == n)
                            {
                                progress?.Report(new(part.Name, written, total, count));
                                timer.Restart();
                            }
                        }
                        count++;
                    }
                }
                file.Flush();
            }
            // Catch late changes to folder membership instead of silently omitting a new file.
            foreach (var part in plan)
            {
                token.ThrowIfCancellationRequested();
                var node = part.Node;
                if (LocalFiles.Inspect(node.FullPath).Problem != (node.Folder ? Problem.Directory : Problem.None) ||
                    File.GetLastWriteTimeUtc(node.FullPath) != node.Modified)
                    throw new IOException("源文件夹或文件内容已变化，请重新打包。");
            }
            long size = new FileInfo(temp).Length;
            token.ThrowIfCancellationRequested();
            File.Move(temp, dest, overwrite: false);
            own = false;
            progress?.Report(new("", written, total, count));
            return new(dest, count, renamed, size);
        }
        finally
        {
            if (own)
            {
                try { File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    private static Source[] SourceRoots(IReadOnlyList<string> sources, CancellationToken token)
    {
        var list = new List<Source>();
        var names = new HashSet<string>(Names);
        foreach (string source in sources)
        {
            token.ThrowIfCancellationRequested();
            var inspected = LocalFiles.Inspect(source);
            if (inspected.Problem is not (Problem.None or Problem.Directory) || inspected.Path.Length <= 3)
                throw new IOException("来源不可用或不受支持。");
            var path = Path.TrimEndingDirectorySeparator(inspected.Path);
            if (names.Add(path)) list.Add(new Source(path, inspected.Problem == Problem.Directory));
        }
        var dirs = list.Where(s => s.Folder).Select(s => s.Path).ToHashSet(Names);
        return list.Where(s =>
        {
            string? parent = Path.GetDirectoryName(s.Path);
            while (parent != null)
            {
                if (dirs.Contains(parent)) return false;
                parent = Path.GetDirectoryName(parent);
            }
            return true;
        }).ToArray();
    }

    private static string PrefixBase(Source[] roots)
    {
        var parents = roots.Select(s => Path.GetDirectoryName(s.Path)!).ToArray();
        string first = parents[0];
        if (parents.All(p => Names.Equals(first, p))) return Path.GetDirectoryName(first) ?? first;
        while (first.Length > 3)
        {
            if (parents.All(p => Names.Equals(p, first) || FileTree.IsChild(p, first))) return first;
            first = Path.GetDirectoryName(first)!;
        }
        // Different drives or no useful common directory: keep each immediate parent only.
        return "";
    }

    private static List<Part> Build(Source[] roots, bool preserve, CancellationToken token, out int renamed)
    {
        var parts = new List<Part>();
        var reserved = new HashSet<string>(Names);
        var dirs = new Dictionary<string, string>(Names);
        var nextSuffix = new Dictionary<string, int>(Names);
        string shared = preserve ? PrefixBase(roots) : "";
        int collisions = 0;
        string Claim(string parent, string leaf, bool folder)
        {
            if (string.IsNullOrEmpty(leaf) || leaf is "." or ".." || leaf.IndexOfAny(['/', '\\', ':']) >= 0)
                throw new IOException("无法创建安全的相对路径。");
            string full = parent + leaf;
            if (reserved.Add(full)) return full;
            string suffix = folder ? "" : Path.GetExtension(leaf);
            string stem = full[..(full.Length - suffix.Length)];
            int n = nextSuffix.GetValueOrDefault(full, 2);
            string candidate;
            do candidate = $"{stem} ({n++}){suffix}"; while (!reserved.Add(candidate));
            nextSuffix[full] = n;
            collisions++;
            return candidate;
        }
        foreach (var root in roots)
        {
            token.ThrowIfCancellationRequested();
            var baseFolder = Path.GetDirectoryName(root.Path)!;
            var prefix = "";
            if (preserve && baseFolder.Length > 3)
            {
                var chain = new Stack<string>();
                var parent = baseFolder;
                while (parent.Length > 3 && !Names.Equals(parent, shared))
                {
                    chain.Push(parent);
                    if (shared == "") break;
                    parent = Path.GetDirectoryName(parent)!;
                }
                foreach (string dir in chain)
                {
                    if (!dirs.TryGetValue(dir, out var mapped))
                    {
                        mapped = Claim(prefix, Path.GetFileName(dir), true) + "/";
                        dirs.Add(dir, mapped);
                    }
                    prefix = mapped;
                }
            }
            foreach (var entry in FileTree.Walk(root.Path, token))
            {
                var parent = Names.Equals(entry.FullPath, root.Path) ? prefix : dirs[Path.GetDirectoryName(entry.FullPath)!];
                var safeName = Claim(parent, Path.GetFileName(entry.FullPath), entry.Folder);
                if (entry.Folder)
                {
                    safeName += "/";
                    dirs[entry.FullPath] = safeName;
                }
                parts.Add(new(entry, safeName));
            }
        }
        renamed = collisions;
        return parts;
    }
}
