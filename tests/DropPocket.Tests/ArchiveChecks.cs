using System.IO;
using System.IO.Compression;
using DropPocket.Core;

namespace DropPocket.Tests;

internal static partial class Program
{
    private sealed class InlineProgress(Action<PackingProgress> action) : IProgress<PackingProgress>
    {
        public void Report(PackingProgress value) => action(value);
    }

    private static void Expect<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException("Expected " + typeof(T).Name);
    }

    private static void ArchiveChecks()
    {
        Check("ZIP keeps the bytes of each same-named file, unique names, and no full source paths", () =>
        {
            using var sample = new Sandbox();
            var a = Path.Combine(sample.MakeFolder("一号"), "清单.txt");
            var b = Path.Combine(sample.MakeFolder("二号"), "清单.txt");
            var c = Path.Combine(sample.MakeFolder("二号"), "清单 (2).txt");
            File.WriteAllText(a, "1"); File.WriteAllText(b, "2"); File.WriteAllText(c, "3");
            var output = Path.Combine(sample.Root, "结果.zip");
            var result = ArchiveWriter.Create([a, c, b], output, false);
            Require(result.Files == 3 && result.Renamed == 1);
            using var zip = ZipFile.OpenRead(output);
            Require(zip.Entries.Select(e => e.FullName).SequenceEqual(["清单.txt", "清单 (2).txt", "清单 (3).txt"]));
            foreach (var pair in new[] { ("清单.txt", "1"), ("清单 (2).txt", "3"), ("清单 (3).txt", "2") })
            {
                using var reader = new StreamReader(zip.GetEntry(pair.Item1)!.Open());
                Require(reader.ReadToEnd() == pair.Item2);
            }
            Require(File.ReadAllText(b) == "2" && File.ReadAllText(a) == "1");
        });
        Check("Structured ZIP preserves parent folders without exporting drive or common parent", () =>
        {
            using var sample = new FileSample();
            string dest = Path.Combine(sample.Root, "test.zip");
            var result = ArchiveWriter.Create(sample.Sources, dest, true);
            Require(result.Files == 2);
            using var zip = ZipFile.OpenRead(dest);
            Require(zip.GetEntry("A folder/封面 草稿.png") != null);
            Require(zip.GetEntry("B 目录/notes v1.txt") != null);
            Require(zip.Entries.All(e => !e.FullName.Contains(':') && !e.FullName.StartsWith('/') && !e.FullName.Contains("DropPocket-check")));
            sample.AssertSources();
        });
        Check("Folder ZIP includes hidden files, Unicode and empty subfolders exactly once", () =>
        {
            using var sample = new Sandbox();
            var dir = sample.MakeFolder("文件夹");
            sample.MakeFolder(@"文件夹\空");
            var child = Path.Combine(dir, "隐藏.txt");
            File.WriteAllText(child, "hi");
            File.SetAttributes(child, FileAttributes.Hidden);
            string dest = Path.Combine(sample.Root, "one.zip");
            Require(ArchiveWriter.Create([child, dir, dir], dest, false).Files == 1);
            using var zip = ZipFile.OpenRead(dest);
            Require(zip.GetEntry("文件夹/空/") != null && zip.GetEntry("文件夹/隐藏.txt") != null);
            Require(zip.Entries.Count(e => e.Name == "隐藏.txt") == 1);
        });
        Check("Archive cannot replace an existing file or be placed inside its input", () =>
        {
            using var sample = new FileSample();
            string existing = Path.Combine(sample.Root, "exists.zip");
            File.WriteAllText(existing, "untouched");
            Expect<IOException>(() => ArchiveWriter.Create(sample.Sources, existing, false));
            Expect<IOException>(() => ArchiveWriter.Create([sample.Root], Path.Combine(sample.Root, "inside.zip"), false));
            Expect<IOException>(() => ArchiveWriter.Create(sample.Sources, sample.Sources[0], false));
            Expect<IOException>(() => ArchiveWriter.Create(sample.Sources, @"\\offline.invalid\share\x.zip", false));
            Require(File.ReadAllText(existing) == "untouched" && !File.Exists(Path.Combine(sample.Root, "inside.zip")));
            sample.AssertSources();
        });
        Check("Cancellation during stream copy leaves neither ZIP nor temporary files", () =>
        {
            using var sample = new Sandbox();
            var path = Path.Combine(sample.Root, "data.bin");
            File.WriteAllBytes(path, new byte[800000]);
            using var cts = new CancellationTokenSource();
            var progress = new InlineProgress(p => { if (p.Copied > 0) cts.Cancel(); });
            Expect<OperationCanceledException>(() => ArchiveWriter.Create([path], Path.Combine(sample.Root, "x.zip"), false, progress, cts.Token));
            Require(Directory.GetFiles(sample.Root).SequenceEqual([path]));
        });
        Check("Missing and locked inputs never create a partial archive", () =>
        {
            using var sample = new FileSample();
            var dest = Path.Combine(sample.Root, "fail.zip");
            using (var exclusive = new FileStream(sample.Sources[1], FileMode.Open, FileAccess.Read, FileShare.None))
                Expect<IOException>(() => ArchiveWriter.Create(sample.Sources, dest, false));
            Require(Directory.GetFiles(sample.Root).Length == 0);
            File.Delete(sample.Sources[1]);
            Expect<IOException>(() => ArchiveWriter.Create(sample.Sources, dest, false));
            Require(Directory.GetFiles(sample.Root).Length == 0);
        });
        Check("Cancellation and successful completion both report byte progress", () =>
        {
            using var sample = new FileSample();
            var updates = new List<PackingProgress>();
            var result = ArchiveWriter.Create(sample.Sources, Path.Combine(sample.Root, "ready.zip"), false,
                new InlineProgress(updates.Add));
            Require(updates.Count >= 2 && updates[^1].Total == sample.Originals.Sum(s => s.Length));
            Require(updates[^1].Copied == updates[^1].Total && result.Size > 0);
            Require(updates.Zip(updates.Skip(1)).All(x => x.First.Copied <= x.Second.Copied));
            sample.AssertSources();
        });
    }
}
