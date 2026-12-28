using System.IO;

namespace DropPocket.Tests;

internal class Sandbox : IDisposable
{
    public string Root { get; }
    private readonly string _name = "DropPocket-check-" + Guid.NewGuid().ToString("N");
    private readonly string _parent;

    internal Sandbox(string? volume = null)
    {
        _parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(volume ?? Path.GetTempPath()));
        Root = Path.Combine(_parent, _name);
        if (Path.Exists(Root)) throw new IOException("Not a fresh test path");
        Directory.CreateDirectory(Root);
    }

    public string MakeFolder(string name) => Directory.CreateDirectory(Path.Combine(Root, name)).FullName;

    public void Dispose()
    {
        var actual = Path.GetFullPath(Root);
        if (actual != Path.Combine(_parent, _name) || Path.GetFileName(actual) != _name ||
            !Directory.Exists(actual) || File.GetAttributes(actual).HasFlag(FileAttributes.ReparsePoint)) return;
        Directory.Delete(actual, recursive: true);
    }
}

internal sealed class FileSample : Sandbox
{
    public string[] Sources { get; }
    public byte[][] Originals { get; } = [[1, 255, 0, 7, 32], Enumerable.Range(0, 2049).Select(x => (byte)x).ToArray()];

    public FileSample()
    {
        Sources = [
            Path.Combine(MakeFolder("A folder"), "封面 草稿.png"),
            Path.Combine(MakeFolder("B 目录"), "notes v1.txt")
        ];
        for (int i = 0; i < Sources.Length; i++) File.WriteAllBytes(Sources[i], Originals[i]);
    }

    public void AssertSources()
    {
        for (int i = 0; i < Sources.Length; i++)
            if (!File.ReadAllBytes(Sources[i]).SequenceEqual(Originals[i])) throw new IOException("Source was modified");
    }
}
