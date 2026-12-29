namespace DropPocket.Core;

public sealed class PocketTab
{
    internal PocketTab(string name, int color) { Name = name; Color = color; }
    public string Name { get; internal set; }
    public int Color { get; internal set; }
    public Pocket Content { get; } = new();
}

/// <summary>Paths, selection, undo, tab names and colours live only in this session.</summary>
public sealed class PocketBook
{
    public const int Limit = 9;
    private readonly List<PocketTab> _tabs = [new("默认", 0)];
    public PocketBook() => Tabs = _tabs.AsReadOnly();
    public IReadOnlyList<PocketTab> Tabs { get; }
    public int Index { get; private set; }
    public PocketTab Active => _tabs[Index];

    public bool Select(int index)
    {
        if (index < 0 || index >= _tabs.Count) return false;
        Index = index;
        return true;
    }

    private bool Valid(string name, int colour, PocketTab? except = null) =>
        colour is >= 0 and < 6 && name.Length is > 0 and <= 12 && !name.Any(char.IsControl) &&
        !_tabs.Any(t => t != except && string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

    public bool Add(string name, int color)
    {
        name = name.Trim();
        if (_tabs.Count >= Limit || !Valid(name, color)) return false;
        _tabs.Add(new PocketTab(name, color));
        Index = _tabs.Count - 1;
        return true;
    }

    public bool Rename(string name, int color)
    {
        name = name.Trim();
        if (!Valid(name, color, Active)) return false;
        Active.Name = name; Active.Color = color;
        return true;
    }

    public bool Delete()
    {
        if (_tabs.Count == 1) return false;
        Active.Content.Clear();
        _tabs.RemoveAt(Index);
        Index = Math.Min(Index, _tabs.Count - 1);
        return true;
    }

    public int MoveSelected(int index)
    {
        if (index < 0 || index >= _tabs.Count || index == Index) return 0;
        return Active.Content.TransferReferences(_tabs[index].Content);
    }

    public void Reset()
    {
        foreach (var t in _tabs) t.Content.Clear();
        _tabs.Clear();
        _tabs.Add(new PocketTab("默认", 0));
        Index = 0;
    }
}