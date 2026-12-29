using DropPocket.Core;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DropPocket;

public partial class PocketWindow
{
    private readonly PocketBook _book = new();
    internal Pocket Model => _book.Active.Content;
    private static readonly string[] Inks = ["#4672F2", "#0DAD91", "#9E70EB", "#E59B2F", "#EC6861", "#349ACF"];
    private int _choice;
    private bool _addingTab;
    private bool _removeTab;
    private Entry? _sorting;
    private int _destination = -1;
    private CancellationTokenSource? _measurement;
    private bool _shutdown;
    private readonly List<TextBlock> _tabCounts = [];

    private void Organize()
    {
        DrawTabs();
        PreviewMouseMove += TrackSorting;
        PreviewMouseLeftButtonUp += FinishSorting;
        Files.LostMouseCapture += (_, _) => { _sorting = null; SortMark.Visibility = Visibility.Collapsed; };
        Closed += (_, _) => { _shutdown = true; _measurement?.Cancel(); };
    }

    private void MeasurePending()
    {
        if (_shutdown || _measurement != null || !Model.Items.Any(x => x.Pending)) return;
        var source = new CancellationTokenSource();
        _measurement = source;
        var pocket = Model;
        // A WPF synchronization context is needed to publish results back to the list.
        Dispatcher.InvokeAsync(async () =>
        {
            try { await pocket.MeasureFoldersAsync(source.Token); }
            catch (OperationCanceledException) when (source.IsCancellationRequested) { }
            finally
            {
                if (ReferenceEquals(source, _measurement)) _measurement = null;
                source.Dispose();
                MeasurePending();
            }
        }, DispatcherPriority.Background);
    }

    private void UpdateCounts()
    {
        for (int i = 0; i < Math.Min(_tabCounts.Count, _book.Tabs.Count); i++)
        {
            var tab = _book.Tabs[i];
            var button = (Button)TabStrip.Children[i];
            var count = tab.Content.Items.Count;
            _tabCounts[i].Text = count > 0 ? count.ToString() : "";
            button.ToolTip = $"{tab.Name} · {count} 项 (Ctrl+{i + 1})";
            AutomationProperties.SetName(button, $"{tab.Name}，{count} 项");
        }
        string size = Model.Items.Count == 0 ? "" :
            Model.Items.Any(x => x.Pending) ? "统计中…" :
            $"{Entry.FormatBytes(Model.SelectedBytes)} / {Entry.FormatBytes(Model.TotalBytes)}";
        if (Model.UnavailableCount != 0) size = "可用项 " + Entry.FormatBytes(Model.TotalBytes);
        SizeSummary.Text = size;
        SizeSummary.ToolTip = $"已选大小 / 总大小\n{size}";
        SizeSummary.Visibility = SummaryLine.Visibility = DetailsShown && Model.Items.Count != 0 ? Visibility.Visible : Visibility.Collapsed;
        AllBox.ToolTip = Model.SelectedCount == Model.Items.Count ? "取消全选 (Ctrl+A)" : "全选 (Ctrl+A)";
        AutomationProperties.SetHelpText(AllBox, $"已选 {Model.SelectedCount} 项，共 {Model.Items.Count} 项。{size}");
        bool folder = Model.Items.Any(x => x.IsFolder && x.Selected);
        PrivacyText.Text = folder ? "将包含隐藏项" : "仅暂存路径";
        PrivacyText.Visibility = folder ? Visibility.Visible : Visibility.Collapsed;
        PrivacyText.ToolTip = "只发部分文件时，请取消勾选上级文件夹。";
        MiniPanel.ToolTip = $"{_book.Active.Name} · {Model.Items.Count} 项，单击展开";
        AutomationProperties.SetName(MiniPanel, MiniPanel.ToolTip.ToString());
        MeasurePending();
    }

    private static SolidColorBrush Swatch(int index)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(Inks[index])!;
        brush.Freeze(); return brush;
    }

    private void DrawTabs()
    {
        TabStrip.Children.Clear();
        _tabCounts.Clear();
        NewTabButton.IsEnabled = _book.Tabs.Count < PocketBook.Limit;
        bool named = _book.Tabs.Count > 1 || _book.Active.Name != "默认";
        ActiveName.Text = _book.Active.Name;
        ActiveName.Visibility = named ? Visibility.Visible : Visibility.Collapsed;
        PocketMark.Margin = new Thickness(0, 0, named ? 8 : 0, 0);
        PocketMark.Fill = Swatch(_book.Active.Color);
        AllTabsButton.ToolTip = $"{_book.Active.Name} · 切换或管理口袋 (Ctrl+Tab)";
        AutomationProperties.SetName(AllTabsButton, $"当前口袋 {_book.Active.Name}，切换或管理口袋");
        for (int i = 0; i < _book.Tabs.Count; i++)
        {
            var current = _book.Tabs[i];
            int index = i;
            bool active = i == _book.Index;
            var label = new DockPanel { LastChildFill = true };
            var dot = new Ellipse { Fill = Swatch(current.Color), Height = 9, Width = 9, Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(dot, Dock.Left);
            label.Children.Add(dot);
            var count = new TextBlock { Margin = new Thickness(9, 0, 0, 0), FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
            count.SetResourceReference(ForegroundProperty, "Mute");
            DockPanel.SetDock(count, Dock.Right);
            label.Children.Add(count);
            _tabCounts.Add(count);
            label.Children.Add(new TextBlock { Text = current.Name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var b = new Button { Content = label, Style = (Style)FindResource("MenuAction"), MinHeight = 37 };
            if (active)
            {
                b.SetResourceReference(BackgroundProperty, "Pill");
                b.SetResourceReference(ForegroundProperty, "Accent");
                b.FontWeight = FontWeights.SemiBold;
            }
            b.Click += (_, _) => { DismissMenu(); SwitchTab(index); };
            b.MouseRightButtonUp += (_, e) => { DismissMenu(); SwitchTab(index); EditTab(b, e); e.Handled = true; };
            TabStrip.Children.Add(b);
        }
        UpdateCounts();
    }

    private void Rebind(Pocket old)
    {
        _measurement?.Cancel();
        _measurement = null;
        old.Changed -= OnListChanged;
        Model.Changed += OnListChanged;
        Files.ItemsSource = Model.Items;
        Dismiss(null, EventArgs.Empty);
        Model.Refresh(false);
        DrawTabs();
    }

    private void SwitchTab(int index)
    {
        if (Busy || index == _book.Index) return;
        var previous = Model;
        if (_book.Select(index)) Rebind(previous);
    }

    private void NewTab(object sender, RoutedEventArgs e) => ShowTabEditor(true);
    private void EditTab(object sender, RoutedEventArgs e) => ShowTabEditor(false);
    private void ShowTabEditor(bool adding)
    {
        if (Busy) return;
        if (adding && _book.Tabs.Count >= PocketBook.Limit) { Say("最多可同时使用 9 个口袋。"); return; }
        _addingTab = adding;
        _showing = true;
        _lastFocused = Keyboard.FocusedElement;
        MainPanel.IsEnabled = false;
        TabHeading.Text = adding ? "新建口袋" : "管理口袋";
        TabLayer.Visibility = Visibility.Visible;
        int n = _book.Tabs.Count + 1;
        while (_book.Tabs.Any(t => t.Name == "口袋 " + n)) n++;
        PocketName.Text = adding ? "口袋 " + n : _book.Active.Name;
        NameError.Visibility = Visibility.Collapsed;
        DeleteTabButton.Visibility = !adding && _book.Tabs.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        _choice = adding ? _book.Tabs.Count % Inks.Length : _book.Active.Color;
        Palette.Children.Clear();
        string[] colors = ["蓝", "绿", "紫", "橙", "红", "青"];
        for (int i = 0; i < Inks.Length; i++)
        {
            int index = i;
            var b = new Button { Content = new Ellipse { Width = 18, Height = 18, Fill = Swatch(i) }, Padding = new Thickness(2), Height = 34, Margin = new Thickness(2), ToolTip = colors[i] };
            AutomationProperties.SetName(b, colors[i] + "色");
            b.Click += (_, _) => { _choice = index; PaintChoices(); };
            Palette.Children.Add(b);
        }
        PaintChoices();
        bool allowMove = !adding && _book.Tabs.Count > 1 && Model.SelectedCount > 0;
        MoveOptions.Visibility = allowMove ? Visibility.Visible : Visibility.Collapsed;
        MoveTargets.Children.Clear();
        if (allowMove)
        {
            for (int i = 0; i < _book.Tabs.Count; i++)
            {
                if (i == _book.Index) continue;
                int index = i;
                var b = new Button { Content = _book.Tabs[i].Name, Margin = new Thickness(0, 0, 5, 4) };
                b.SetResourceReference(BackgroundProperty, "Well");
                b.Click += (_, _) =>
                {
                    int selected = Model.SelectedCount;
                    int moved = _book.MoveSelected(index);
                    string name = _book.Tabs[index].Name;
                    CloseDialog(this, null);
                    if (moved > 0) SwitchTab(index);
                    Say(moved == selected ? $"已移到“{name}”" :
                        $"移入 {moved} 项，{selected - moved} 项重复。");
                };
                MoveTargets.Children.Add(b);
            }
        }
        PocketName.Focus();
        PocketName.SelectAll();
    }

    private void PaintChoices()
    {
        foreach (Button option in Palette.Children)
        {
            bool active = Palette.Children.IndexOf(option) == _choice;
            option.SetResourceReference(BackgroundProperty, active ? "Well" : "Card");
            AutomationProperties.SetItemStatus(option, active ? "当前颜色" : "");
            option.SetResourceReference(BorderBrushProperty, active ? "Accent" : "Card");
        }
    }

    private void SaveTab(object sender, RoutedEventArgs e)
    {
        var old = Model;
        bool valid = _addingTab ? _book.Add(PocketName.Text, _choice) : _book.Rename(PocketName.Text, _choice);
        if (!valid)
        {
            NameError.Text = "请换一个不重复的名称，不能留空。";
            NameError.Visibility = Visibility.Visible;
            PocketName.Focus(); return;
        }
        CloseDialog(this, null);
        Rebind(old);
    }

    private void DeleteTab(object sender, RoutedEventArgs e)
    {
        CloseDialog(this, null);
        Dialog("移除这个口袋？", $"“{_book.Active.Name}”中的 {Model.Items.Count} 条记录会被清空。原件保留，此操作不能撤销。", "移除口袋", true);
        _removeTab = true;
    }

    private void PasteFiles(object sender, RoutedEventArgs e)
    {
        if (Busy) return;
        try
        {
            var files = FileTransfer.ReadClipboard(Clipboard.GetDataObject());
            if (files.Length > 0) Collect(files);
            else Say("请先复制文件，剪切项不会加入。");
        }
        catch (Exception error) when (IsDropError(error)) { Say("剪贴板暂时不可用，请稍后重试。", true); }
    }

    private async void ChooseFolder(object sender, RoutedEventArgs e)
    {
        var folders = await PickAsync(PickKind.Folders);
        if (folders.Length > 0) Collect(folders);
    }

    private void StartSorting(object sender, MouseButtonEventArgs e)
    {
        if (Busy || sender is not FrameworkElement { DataContext: Entry item }) return;
        if (!Files.CaptureMouse()) return;
        _sorting = item;
        _destination = Model.Items.IndexOf(item);
        e.Handled = true;
    }

    private void TrackSorting(object sender, MouseEventArgs e)
    {
        if (_sorting == null) return;
        e.Handled = true;
        var p = e.GetPosition(Files);
        if (e.LeftButton != MouseButtonState.Pressed) { CancelSort(); return; }
        if (p.Y < 0 || p.X < 0 || p.Y > Files.ActualHeight || p.X > Files.ActualWidth)
        { _destination = -1; SortMark.Visibility = Visibility.Collapsed; return; }
        if (VisualTreeHelper.GetChildrenCount(Files) > 0 && VisualTreeHelper.GetChild(Files, 0) is ScrollViewer scroller)
        {
            if (p.Y < 19) scroller.ScrollToVerticalOffset(scroller.VerticalOffset - 12);
            else if (p.Y > Files.ActualHeight - 19) scroller.ScrollToVerticalOffset(scroller.VerticalOffset + 12);
        }
        if (Files.InputHitTest(p) is not DependencyObject hit ||
            ItemsControl.ContainerFromElement(Files, hit) is not ListBoxItem row || row.DataContext is not Entry over) return;
        _destination = Model.Items.IndexOf(over);
        int current = Model.Items.IndexOf(_sorting);
        double y = row.TranslatePoint(new Point(0, current < _destination ? row.ActualHeight : 0), Files).Y;
        SortMark.Margin = new Thickness(4, Math.Clamp(y - 1, 0, Math.Max(0, Files.ActualHeight - 3)), 4, 0);
        SortMark.Visibility = Visibility.Visible;
    }

    private void CancelSort()
    {
        _sorting = null; _destination = -1;
        SortMark.Visibility = Visibility.Collapsed;
        if (Files.IsMouseCaptured) Files.ReleaseMouseCapture();
    }
    private void FinishSorting(object sender, MouseButtonEventArgs e)
    {
        if (_sorting is null) return;
        var entry = _sorting;
        int index = _destination;
        var pt = e.GetPosition(Files);
        CancelSort();
        if (new Rect(Files.RenderSize).Contains(pt) && Model.Move(entry, index)) Files.ScrollIntoView(entry);
        e.Handled = true;
    }

    private void Locate(string path)
    {
        if (LocalFiles.Inspect(path).Problem is not (Problem.None or Problem.Directory))
        { Say("找不到原路径，请重新选择。", true); return; }
        try
        {
            var open = new ProcessStartInfo(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"))
            { UseShellExecute = false };
            open.ArgumentList.Add("/select,");
            open.ArgumentList.Add(path);
            Process.Start(open)?.Dispose();
        }
        catch (Exception ex) when (IsDropError(ex)) { Say("无法打开所在文件夹。", true); }
    }
}
