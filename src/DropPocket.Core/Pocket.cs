using System.Collections.ObjectModel;
using System.ComponentModel;

namespace DropPocket.Core;

public enum Problem { None, Missing, Directory, Network, Cloud, Link, Invalid, Unavailable, Duplicate }
public readonly record struct Inspection(string Path, Problem Problem = Problem.None);
public sealed record Intake(int Added, int Duplicates, Problem[] Rejected);
public sealed record Transfer(string[] Paths, int Blocked);

/// <summary>A path in the current session. No file content or open handles are retained.</summary>
public sealed class Entry : INotifyPropertyChanged
{
    private bool _selected = true;
    private Problem _problem;
    internal Entry(string path) => FullPath = path;
    public string FullPath { get; }
    public string Name => Path.GetFileName(FullPath);
    public string Folder => Path.GetDirectoryName(FullPath) ?? "";
    public bool Selected
    {
        get => _selected;
        set
        {
            if (_selected == value) return;
            _selected = value;
            PropertyChanged?.Invoke(this, new(nameof(Selected)));
        }
    }
    public Problem Problem
    {
        get => _problem;
        internal set
        {
            if (_problem == value) return;
            _problem = value;
            PropertyChanged?.Invoke(this, new(nameof(Problem)));
            PropertyChanged?.Invoke(this, new(nameof(IsBroken)));
        }
    }
    private bool _sameName;
    public bool SameName
    {
        get => _sameName;
        internal set
        {
            if (_sameName == value) return;
            _sameName = value;
            PropertyChanged?.Invoke(this, new(nameof(SameName)));
        }
    }
    public bool IsBroken => Problem != Problem.None;
    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>In-memory, ordered references. This model has no filesystem write operations.</summary>
public sealed class Pocket
{
    private readonly ObservableCollection<Entry> _items = [];
    private readonly HashSet<string> _paths = new(StringComparer.OrdinalIgnoreCase);

    public Pocket() => Items = new ReadOnlyObservableCollection<Entry>(_items);
    public ReadOnlyObservableCollection<Entry> Items { get; }
    public int SelectedCount { get; private set; }
    public int UnavailableCount => _items.Count(x => x.IsBroken);
    public event EventHandler? Changed;
    private bool _batch;
    private (int Index, Entry File)[] _removed = [];
    public bool CanUndo => _removed.Length != 0;

    /// <summary>Consume the last removal once. Newer entries at the same path win.</summary>
    public int Undo()
    {
        var pending = _removed;
        _removed = [];
        int restored = 0;
        var inspect = new LocalFiles.Batch();
        foreach (var (index, entry) in pending)
        {
            if (_paths.Contains(entry.FullPath)) continue;
            entry.Problem = inspect.Inspect(entry.FullPath).Problem;
            Attach(entry);
            _items.Insert(Math.Min(index, _items.Count), entry);
            restored++;
        }
        MarkNames();
        Notify();
        return restored;
    }

    private void SelectionChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (sender is not Entry entry || args.PropertyName != nameof(Entry.Selected)) return;
        SelectedCount += entry.Selected ? 1 : -1;
        Notify();
    }

    private void Notify()
    {
        if (!_batch) Changed?.Invoke(this, EventArgs.Empty);
    }

    private void MarkNames()
    {
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in _items) seen[item.Name] = seen.GetValueOrDefault(item.Name) + 1;
        foreach (var item in _items) item.SameName = seen[item.Name] > 1;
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

    public Intake Collect(IEnumerable<string> files)
    {
        var inspect = new LocalFiles.Batch();
        int added = 0, duplicates = 0;
        List<Problem> rejected = [];
        foreach (string candidate in files)
        {
            var file = inspect.Inspect(candidate);
            if (file.Problem != Problem.None) { rejected.Add(file.Problem); continue; }
            if (_paths.Contains(file.Path))
            {
                duplicates++;
                continue;
            }
            var entry = new Entry(file.Path);
            Attach(entry);
            _items.Add(entry);
            added++;
        }
        if (added > 0) MarkNames();
        if (duplicates > 0 && _items.Any(x => x.IsBroken))
            Recheck(_items.Where(x => x.IsBroken));
        Notify();
        return new(added, duplicates, rejected.ToArray());
    }

    private static void Recheck(IEnumerable<Entry> entries)
    {
        var inspect = new LocalFiles.Batch();
        foreach (var entry in entries)
            entry.Problem = inspect.Inspect(entry.FullPath).Problem;
    }

    public void Refresh() { Recheck(_items); Notify(); }

    public Transfer Prepare()
    {
        // Inspect again immediately before producing a FileDrop payload.
        var selected = _items.Where(x => x.Selected).ToArray();
        Recheck(selected);
        int blocked = selected.Count(x => x.IsBroken);
        Notify();
        if (blocked != 0) return new([], blocked);
        return new(selected.Select(x => x.FullPath).ToArray(), 0);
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
        Detach(entry);
        _items.RemoveAt(i);
        MarkNames();
        Notify();
    }

    public void RemoveSelected()
    {
        if (SelectedCount == 0) return;
        _removed = _items.Select((file, index) => (Index: index, File: file)).Where(x => x.File.Selected).ToArray();
        for (int i = _items.Count - 1; i >= 0; i--)
        {
            if (!_items[i].Selected) continue;
            Detach(_items[i]);
            _items.RemoveAt(i);
        }
        MarkNames();
        Notify();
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
        int index = _items.IndexOf(entry);
        if (index < 0) return Problem.Missing;
        var file = LocalFiles.Inspect(path);
        if (file.Problem != Problem.None) return file.Problem;
        if (_paths.Contains(file.Path) && !StringComparer.OrdinalIgnoreCase.Equals(file.Path, entry.FullPath))
            return Problem.Duplicate;

        var replacement = new Entry(file.Path) { Selected = entry.Selected };
        Detach(entry);
        Attach(replacement);
        _items[index] = replacement;
        MarkNames();
        Notify();
        return Problem.None;
    }
}
