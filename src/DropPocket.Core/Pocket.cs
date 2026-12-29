using System.Collections.ObjectModel;
using System.ComponentModel;

namespace DropPocket.Core;

public enum Problem { None, Missing, Directory, Network, Cloud, Link, Invalid, Unavailable, Duplicate, ChangedKind, Incomplete }
public readonly record struct Inspection(string Path, Problem Problem = Problem.None);
public sealed record Intake(int Added, int Duplicates, Problem[] Rejected);
public sealed record Transfer(string[] Paths, int Blocked)
{
    public Entry? UncheckedDescendant { get; init; }
}

public sealed class Entry : INotifyPropertyChanged
{
    private bool _selected = true;
    private string _sourceHint = "";
    private Problem _problem;
    private long? _size;
    internal Entry(string path, bool directory)
    {
        FullPath = path;
        IsFolder = directory;
        Name = Path.GetFileName(path);
        Folder = Path.GetDirectoryName(path) ?? "";
        if (!directory) ReadLength();
    }

    public string FullPath { get; }
    public string Name { get; }
    public string Folder { get; }
    public bool IsFolder { get; }
    public long? Size
    {
        get => _size;
        internal set
        {
            if (_size == value) return;
            _size = value;
            Changed(nameof(Size)); Changed(nameof(SizeText));
        }
    }
    public string SizeText => Size.HasValue ? FormatBytes(Size.Value) : (IsBroken ? "不可用" : "统计中");
    public static string FormatBytes(long n)
    {
        if (n < 1024) return $"{n} B";
        double value = n;
        string[] units = ["KB", "MB", "GB", "TB", "PB", "EB"];
        foreach (string unit in units)
        {
            value /= 1024;
            if (value < 1024) return $"{value:0.#} {unit}";
        }
        return $"{n} B";
    }
    public bool Selected
    {
        get => _selected;
        set { if (value == _selected) return; _selected = value; Changed(nameof(Selected)); }
    }
    public Problem Problem
    {
        get => _problem;
        internal set
        {
            if (_problem == value) return;
            _problem = value;
            Changed(nameof(Problem)); Changed(nameof(IsBroken)); Changed(nameof(SizeText));
        }
    }
    public bool SameName => SourceHint.Length != 0;
    public string SourceHint
    {
        get => _sourceHint;
        internal set
        {
            if (_sourceHint == value) return;
            bool duplicate = SameName;
            _sourceHint = value;
            Changed(nameof(SourceHint));
            if (duplicate != SameName) Changed(nameof(SameName));
        }
    }
    public bool IsBroken => Problem != Problem.None;
    public bool Pending => IsFolder && !IsBroken && !Size.HasValue;
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed(string property) => PropertyChanged?.Invoke(this, new(property));

    private void ReadLength()
    {
        try { Size = new FileInfo(FullPath).Length; }
        catch (Exception e) when (FileTree.ReadFailure(e)) { Size = null; Problem = Problem.Unavailable; }
    }

    internal void Check(LocalFiles.Batch inspect, bool rescan)
    {
        var result = inspect.Inspect(FullPath);
        if (result.Problem is not (Problem.Directory or Problem.None))
        {
            Size = null; Problem = result.Problem; return;
        }
        if ((result.Problem == Problem.Directory) != IsFolder) { Size = null; Problem = Problem.ChangedKind; return; }
        if (IsFolder && !rescan && Problem == Problem.Incomplete) return;
        Problem = Problem.None;
        if (!IsFolder) ReadLength();
        else if (rescan) Size = null;
    }
}

/// <summary>One session-only list. The model never writes to the source files.</summary>
public sealed class Pocket
{
    private readonly ObservableCollection<Entry> _items = [];
    private readonly HashSet<string> _paths = new(StringComparer.OrdinalIgnoreCase);
    private (int Index, Entry File)[] _removed = [];
    private bool _batch;
    public Pocket() => Items = new ReadOnlyObservableCollection<Entry>(_items);
    public ReadOnlyObservableCollection<Entry> Items { get; }
    public int SelectedCount { get; private set; }
    public int UnavailableCount => _items.Count(x => x.IsBroken);
    public bool CanUndo => _removed.Length != 0;
    public event EventHandler? Changed;
    public long TotalBytes => Roots(_items).Sum(x => x.Size ?? 0);
    public long SelectedBytes => Roots(_items.Where(x => x.Selected)).Sum(x => x.Size ?? 0);

    // If a parent and a descendant are both selected, send the parent once.
    private static Entry[] Roots(IEnumerable<Entry> inputs)
    {
        var all = inputs.ToArray();
        var folders = all.Where(x => x.IsFolder).Select(x => x.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (folders.Count == 0) return all;
        return all.Where(x => !UnderFolder(x, folders)).ToArray();
    }

    private static bool UnderFolder(Entry entry, HashSet<string> folders)
    {
        var p = entry.Folder;
        while (!string.IsNullOrEmpty(p))
        {
            if (folders.Contains(p)) return true;
            p = Path.GetDirectoryName(p);
        }
        return false;
    }

    private void SelectionChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (sender is not Entry entry || args.PropertyName != nameof(Entry.Selected)) return;
        SelectedCount += entry.Selected ? 1 : -1;
        Notify();
    }
    private void Notify() { if (!_batch) Changed?.Invoke(this, EventArgs.Empty); }

    private void MarkNames()
    {
        // Expand the directory suffix only where the shorter one is ambiguous.
        // Keep the default list to one name per file, even for deep folder trees.
        foreach (var group in _items.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (group.Count() == 1) { group.First().SourceHint = ""; continue; }
            var unresolved = group.Select(e => (Entry: e, Parts: e.Folder.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))).ToList();
            for (int depth = 1; unresolved.Count > 0; depth++)
            {
                var groups = unresolved.GroupBy(p => string.Join(Path.DirectorySeparatorChar,
                    p.Parts.AsSpan(Math.Max(0, p.Parts.Length - depth))), StringComparer.OrdinalIgnoreCase);
                var remaining = new List<(Entry Entry, string[] Parts)>();
                foreach (var set in groups)
                {
                    if (set.Count() == 1) set.First().Entry.SourceHint = set.Key;
                    else if (set.All(x => x.Parts.Length <= depth))
                        foreach (var item in set) item.Entry.SourceHint = item.Entry.Folder;
                    else remaining.AddRange(set);
                }
                unresolved = remaining;
            }
        }
    }

    private void Attach(Entry entry)
    {
        _paths.Add(entry.FullPath);
        if (entry.Selected) SelectedCount++;
        entry.PropertyChanged += SelectionChanged;
    }

    private void Detach(Entry entry)
    {
        _paths.Remove(entry.FullPath);
        if (entry.Selected) SelectedCount--;
        entry.PropertyChanged -= SelectionChanged;
    }

    private static Problem CheckKind(Inspection f)
    {
        if (f.Problem != Problem.Directory) return f.Problem;
        return f.Path.Length > 3 ? Problem.None : Problem.Directory;
    }

    public Intake Collect(IEnumerable<string> files)
    {
        var inspect = new LocalFiles.Batch();
        int added = 0, duplicates = 0;
        List<Problem> rejected = [];
        foreach (string path in files)
        {
            var file = inspect.Inspect(path);
            var problem = CheckKind(file);
            if (problem != Problem.None) { rejected.Add(problem); continue; }
            string canonical = Path.TrimEndingDirectorySeparator(file.Path);
            if (_paths.Contains(canonical)) { duplicates++; continue; }
            var entry = new Entry(canonical, file.Problem == Problem.Directory);
            if (entry.IsBroken) { rejected.Add(entry.Problem); continue; }
            Attach(entry);
            _items.Add(entry);
            added++;
        }
        if (added > 0) MarkNames();
        if (duplicates > 0 && _items.Any(x => x.IsBroken)) Recheck(_items.Where(x => x.IsBroken), true);
        Notify();
        return new(added, duplicates, rejected.ToArray());
    }

    private static void Recheck(IEnumerable<Entry> entries, bool rescan)
    {
        var inspect = new LocalFiles.Batch();
        foreach (var e in entries) e.Check(inspect, rescan);
    }

    public void Refresh(bool rescan = true) { Recheck(_items, rescan); Notify(); }

    public async Task MeasureFoldersAsync(CancellationToken token)
    {
        foreach (var entry in _items.Where(x => x.Pending).ToArray())
        {
            var size = await Task.Run(() => FileTree.SizeOf(entry.FullPath, token), token);
            token.ThrowIfCancellationRequested();
            if (!_items.Contains(entry)) continue;
            if (!size.HasValue) entry.Problem = Problem.Incomplete;
            entry.Size = size;
            Notify();
        }
    }

    public Transfer Prepare()
    {
        var selected = _items.Where(x => x.Selected).ToArray();
        Recheck(selected, false);
        int blocked = selected.Count(x => x.IsBroken || x.Pending);
        Notify();
        if (blocked != 0) return new([], blocked);
        // Shell folders are atomic. A checked parent would still include a
        // descendant the user explicitly unchecked, even inside a ZIP.
        if (selected.Length < _items.Count && selected.Any(x => x.IsFolder))
        {
            var folders = selected.Where(x => x.IsFolder).Select(x => x.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var conflict = _items.FirstOrDefault(x => !x.Selected && UnderFolder(x, folders));
            if (conflict != null) return new([], 1) { UncheckedDescendant = conflict };
        }
        return new(Roots(selected).Select(e => e.FullPath).ToArray(), 0);
    }

    public bool Move(Entry file, int index)
    {
        int i = _items.IndexOf(file);
        if (i < 0 || index < 0 || index >= _items.Count || i == index) return false;
        _items.Move(i, index);
        Notify();
        return true;
    }

    internal int TransferReferences(Pocket target)
    {
        if (target == this) return 0;
        var moving = _items.Where(x => x.Selected && !target._paths.Contains(x.FullPath)).ToArray();
        foreach (var item in moving)
        {
            Detach(item);
            _items.Remove(item);
            target.Attach(item);
            target._items.Add(item);
        }
        MarkNames(); target.MarkNames(); Notify(); target.Notify();
        return moving.Length;
    }

    public void SelectAll(bool value)
    {
        _batch = true;
        try { foreach (var item in _items) item.Selected = value; }
        finally { _batch = false; Notify(); }
    }

    public void Remove(Entry entry)
    {
        int i = _items.IndexOf(entry);
        if (i < 0) return;
        _removed = [(i, entry)];
        Detach(entry); _items.RemoveAt(i); MarkNames(); Notify();
    }

    public void RemoveSelected()
    {
        if (SelectedCount == 0) return;
        _removed = _items.Select((file, index) => (Index: index, File: file)).Where(x => x.File.Selected).ToArray();
        for (int i = _items.Count - 1; i >= 0; i--)
        {
            if (!_items[i].Selected) continue;
            Detach(_items[i]); _items.RemoveAt(i);
        }
        MarkNames(); Notify();
    }

    public int Undo()
    {
        var pending = _removed;
        _removed = [];
        int restored = 0;
        var inspect = new LocalFiles.Batch();
        foreach (var (index, entry) in pending)
        {
            if (_paths.Contains(entry.FullPath)) continue;
            entry.Check(inspect, true);
            Attach(entry);
            _items.Insert(Math.Min(index, _items.Count), entry);
            restored++;
        }
        MarkNames(); Notify();
        return restored;
    }

    public void Clear()
    {
        _removed = [];
        foreach (var item in _items) Detach(item);
        _items.Clear();
        Notify();
    }

    public Problem Replace(Entry entry, string path)
    {
        int i = _items.IndexOf(entry);
        if (i < 0) return Problem.Missing;
        var file = LocalFiles.Inspect(path);
        var problem = CheckKind(file);
        if (problem != Problem.None) return problem;
        bool folder = file.Problem == Problem.Directory;
        if (folder != entry.IsFolder) return folder ? Problem.Directory : Problem.ChangedKind;
        var full = Path.TrimEndingDirectorySeparator(file.Path);
        if (_paths.Contains(full) && !StringComparer.OrdinalIgnoreCase.Equals(full, entry.FullPath)) return Problem.Duplicate;
        var replacement = new Entry(full, folder) { Selected = entry.Selected };
        if (replacement.IsBroken) return replacement.Problem;
        Detach(entry);
        Attach(replacement);
        _items[i] = replacement;
        MarkNames(); Notify();
        return Problem.None;
    }
}
