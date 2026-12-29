using DropPocket.Core;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DropPocket;

public partial class PocketWindow : Window
{

    private readonly DispatcherTimer _notice = new() { Interval = TimeSpan.FromSeconds(5) };
    private Point? _press;
    private Entry? _origin;
    private bool _dragging;
    private bool _shiftCancelled;
    private bool _pendingClear;
    private bool _showing;
    private IInputElement? _lastFocused;

    public PocketWindow()
    {
        InitializeComponent();
        SetUpPocketMode();
        Organize();
        Closing += GuardArchiveClose;
        Resources["FileHeight"] = 64d;
        SizeChanged += (_, _) =>
        {
            SizeSummary.MaxWidth = Math.Max(165, ActualWidth - 184);
            if (!Compact) Resources["FileHeight"] = ActualHeight >= 580 ? 64d : 55d;
        };
        Files.ItemsSource = Model.Items;
        Model.Changed += OnListChanged;
        _notice.Tick += Dismiss;
        EmptyView.SizeChanged += (_, _) => ResizeIllustration();
        SourceInitialized += (_, _) => ScreenBounds.Watch(this);
        Activated += (_, _) =>
        {
            if (!Busy && Model.Items.Count > 0) Model.Refresh(false);
        };
        Deactivated += (_, _) => { if (!_dragging) Disarm(); HideDropZone(); };
        Closed += (_, _) =>
        {
            _picker?.Cancel();
            _notice.Stop();
            _notice.Tick -= Dismiss;
            Model.Changed -= OnListChanged;
            _book.Reset();
        };
        UpdatePin();
        OnListChanged(this, EventArgs.Empty);
    }

    private void ResizeIllustration()
    {
        var h = Math.Clamp(EmptyView.ActualHeight - 160, 36, 154);
        Illustration.Height = h;
        Illustration.Visibility = EmptyView.ActualHeight < 191 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnListChanged(object? sender, EventArgs args)
    {
        int count = Model.Items.Count, selected = Model.SelectedCount;
        MiniCount.Text = count > 999 ? "999+" : $"{count} 项";
        bool empty = count == 0;
        EmptyView.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        ExportBar.Visibility = Handle.Visibility = ListViewPane.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        AllBox.IsChecked = selected == 0 ? false : selected == count ? true : null;
        CountText.Text = $"已选 {selected} / {count}";
        ZipButton.IsEnabled = CopyButton.IsEnabled = Handle.IsEnabled = selected > 0;
        HandleText.Text = selected == 0 ? "请先勾选" : $"拖出 {selected} 项";
        UpdateCounts();
        AutomationProperties.SetName(Handle, HandleText.Text);
    }

    private void UpdatePin()
    {
        PinButton.Foreground = Topmost ? (Brush)Resources["Accent"] : (Brush)Resources["Mute"];
        PinButton.Background = Topmost ? (Brush)Resources["Pill"] : Brushes.Transparent;
        string label = Topmost ? "已置顶，点击取消置顶" : "点击置顶";
        PinButton.ToolTip = label;
        AutomationProperties.SetName(PinButton, label);
    }

    private void ToggleTopmost(object sender, RoutedEventArgs e) { Topmost = !Topmost; UpdatePin(); }
    private void Exit(object sender, RoutedEventArgs e) => Close();
    private void Minimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MoveWindow(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && !_dragging && !_showing)
            DragMove();
    }

    private void Say(string text, bool warning = false)
    {
        _notice.Stop();
        UndoButton.Visibility = Visibility.Collapsed;
        FindArchive.Visibility = Visibility.Collapsed;
        _archiveLocation = null;
        StatusText.Text = text;
        StatusBar.ToolTip = text;
        StatusBar.Background = (Brush)Resources[warning ? "WarnBg" : "Pill"];
        StatusText.Foreground = (Brush)Resources[warning ? "WarnInk" : "Accent"];
        StatusBar.Visibility = Visibility.Visible;
        _notice.Interval = TimeSpan.FromSeconds(warning ? 8 : 4);
        _notice.Start();
    }

    private void Dismiss(object? sender, EventArgs e)
    {
        _notice.Stop();
        UndoButton.Visibility = Visibility.Collapsed;
        FindArchive.Visibility = Visibility.Collapsed;
        _archiveLocation = null;
        StatusBar.Visibility = Visibility.Collapsed;
        StatusText.Text = "";
        StatusBar.ToolTip = null;
    }

    private bool Collect(IReadOnlyList<string> paths)
    {
        var result = Model.Collect(paths);
        if (result.Added > 0) Files.ScrollIntoView(Model.Items[^1]);
        if (result.Rejected.Length > 0)
        {
            string first = FileDisplay.Reason(result.Rejected[0]);
            var groups = result.Rejected.GroupBy(x => x).ToArray();
            string prefix = result.Added > 0 ? $"已添加 {result.Added} 项，" : "";
            Say($"{prefix}跳过 {result.Rejected.Length} 项。{first}。" + (groups.Length > 1 ? " 悬停查看全部原因。" : ""), true);
            StatusBar.ToolTip = string.Join(Environment.NewLine, groups.Select(g => $"{g.Count()} 项 · {FileDisplay.Reason(g.Key)}"));
        }
        else if (result.Duplicates > 0)
            Say($"新添 {result.Added} 项，已跳过 {result.Duplicates} 个重复路径。");
        else Dismiss(null, EventArgs.Empty);
        return result.Added > 0 || result.Duplicates > 0;
    }

    private static bool IsDropError(Exception ex) =>
        ex is COMException or ExternalException or IOException or ArgumentException or InvalidOperationException
            or NotSupportedException or UnauthorizedAccessException or System.Security.SecurityException;

    private bool MayReceive(IDataObject data, DragDropEffects allowed)
    {
        if (Picking || _showing || _dragging) return false;
        try { return FileTransfer.Accepts(data, allowed); }
        catch (Exception ex) when (IsDropError(ex)) { return false; }
    }

    internal DragDropEffects Receive(IDataObject data, DragDropEffects allowed)
    {
        if (Picking || _showing || _dragging) return DragDropEffects.None;
        try
        {
            string[] paths = FileTransfer.Read(data, allowed);
            if (paths.Length == 0)
            {
                Say((allowed & DragDropEffects.Copy) == 0
                    ? "来源不允许复制，未添加。请松开 Shift 后重试。"
                    : "请从文件资源管理器拖入已保存在本机的文件或文件夹。", true);
                return DragDropEffects.None;
            }
            return Collect(paths) ? DragDropEffects.Copy : DragDropEffects.None;
        }
        catch (Exception ex) when (IsDropError(ex))
        {
            Say("未能读取拖放列表，请先保存文件，再从本地文件夹添加。", true);
            return DragDropEffects.None;
        }
    }

    private void DragOverPocket(object sender, DragEventArgs e)
    {
        if (Picking) { e.Effects = DragDropEffects.None; e.Handled = true; return; }
        if (Compact && !_dragging) Expand();
        bool ok = MayReceive(e.Data, e.AllowedEffects);
        e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
        if (Picking || _dragging || _showing) return;
        DropZone.Visibility = Visibility.Visible;
        DropInstruction.Text = ok ? "松开，加入文件口袋" : "暂时无法添加";
        DropDetail.Text = ok ? "只记录路径，原文件保留在原处" :
            (e.AllowedEffects & DragDropEffects.Copy) == 0 ? "来源不允许复制，请松开 Shift 后重试" : "请选择文件资源管理器里的本地文件或文件夹";
    }

    private void LeavePocket(object sender, DragEventArgs e)
    {
        HideDropZone();
        e.Handled = true;
    }

    private void HideDropZone() { DropZone.Visibility = Visibility.Collapsed; ScheduleFold(); }

    private void DropInPocket(object sender, DragEventArgs e)
    {
        HideDropZone();
        e.Effects = Receive(e.Data, e.AllowedEffects);
        e.Handled = true;
    }

    private async void ChooseDestination(object sender, RoutedEventArgs e)
    {
        if (Busy || Model.SelectedCount == 0 || BuildPayload() is null) return;
        var folders = await PickAsync(PickKind.CopyTo);
        if (folders.Length == 1) SendToFolder(folders[0]);
    }

    internal void SendToFolder(string path)
    {
        if (Picking || _dragging || _showing || Model.SelectedCount == 0) return;
        var sources = Model.Items.Where(x => x.Selected).Select(x => x.FullPath).ToArray();
        string? rejection = FolderCopy.Rejection(path, sources);
        if (rejection is not null) { Say(rejection, true); return; }
        bool wasPinned = Topmost;
        try
        {
            // Do not hide a Windows file-conflict dialog behind the pinned window.
            if (wasPinned) Topmost = false;
            ExportTo((data, allowed) => FolderCopy.Send(path, data, allowed));
        }
        finally { if (wasPinned) Topmost = true; }
    }

    private async void ChooseFiles(object sender, RoutedEventArgs e)
    {
        var paths = await PickAsync(PickKind.Files);
        if (paths.Length > 0) Collect(paths);
    }

    private async void ChooseReplacement(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: Entry entry }) return;
        var chosen = await PickAsync(entry.IsFolder ? PickKind.ReplaceFolder : PickKind.ReplaceFile);
        if (chosen.Length != 1) return;
        var issue = Model.Replace(entry, chosen[0]);
        if (issue == Problem.None) Say("已更新这条记录，原文件未改动。");
        else Say(FileDisplay.Reason(issue), true);
    }

    private void RemoveEntry(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: Entry entry })
        {
            Model.Remove(entry);
            OfferUndo(1);
        }
    }

    private void OfferUndo(int count)
    {
        Say($"已移除 {count} 条记录。");
        UndoButton.Visibility = Visibility.Visible;
        _notice.Interval = TimeSpan.FromSeconds(8);
    }

    private void RestoreRemoved(object sender, RoutedEventArgs e)
    {
        if (!Model.CanUndo) { Say("当前没有可撤销的移除操作。"); return; }
        int restored = Model.Undo();
        Say(restored > 0 ? $"已恢复 {restored} 条记录。" : "这些文件已经在口袋里。");
    }

    private void Recheck(object sender, RoutedEventArgs e)
    {
        Model.Refresh();
        int missing = Model.UnavailableCount;
        Say(missing > 0 ? $"有 {missing} 个文件不可用，请重选、取消勾选或移除。" : "文件路径均可用。", missing > 0);
    }

    private void ToggleAll(object sender, RoutedEventArgs e)
        => Model.SelectAll(Model.SelectedCount != Model.Items.Count);

    private void ShowHelp(object sender, RoutedEventArgs e)
    {
        Dialog("怎样使用文件口袋",
            "1   拖入文件或文件夹，也可按 Ctrl+V 粘贴已复制的文件。\n\n" +
            "2   勾选后按住蓝色区域拖到目标文件夹。也可按 Ctrl+S 选择复制位置。\n\n" +
            "3   重名由系统处理。请到目标位置核对副本。\n\n" +
            "Ctrl+N 新建口袋，Ctrl+Tab 切换口袋。Ctrl+M 收起，Ctrl+Alt+P 唤出。\n\nCtrl+A 全选，Delete 移除，Ctrl+Z 撤销移除。拖左侧圆点排序，F5 检查。\n\n" +
            "Ctrl+Shift+Z 打包 ZIP。文件夹包含所有子项，退出即清空所有清单。", "知道了", false);
    }

    private void ClearList(object sender, RoutedEventArgs e)
    {
        if (Model.Items.Count == 0) return;
        Dialog($"清空 {Model.Items.Count} 条记录？", "清空后不能撤销。硬盘上的文件不会被移动或删除。", "清空记录", true);
    }

    private void Dialog(string title, string message, string action, bool clear)
    {
        if (Picking || _showing || _dragging) return;
        _pendingClear = clear;
        _showing = true;
        _lastFocused = Keyboard.FocusedElement;
        DialogTitle.Text = title;
        DialogText.Text = message;
        DialogScroller.ScrollToTop();
        ConfirmDialog.Content = action;
        CancelDialog.Visibility = clear ? Visibility.Visible : Visibility.Collapsed;
        MainPanel.IsEnabled = false;
        Overlay.Visibility = Visibility.Visible;
        if (clear) CancelDialog.Focus(); else ConfirmDialog.Focus();
    }

    private void CloseDialog(object? sender, RoutedEventArgs? e)
    {
        Overlay.Visibility = Visibility.Collapsed;
        SettingsLayer.Visibility = Visibility.Collapsed;
        TabLayer.Visibility = ZipLayer.Visibility = Visibility.Collapsed;
        MoveTargets.Children.Clear();
        PocketName.Clear();
        _removeTab = false;
        _showing = false;
        _pendingClear = false;
        MainPanel.IsEnabled = true;
        if (_lastFocused is UIElement { IsVisible: true } el) el.Focus();
        _lastFocused = null;
        ScheduleFold();
    }

    private void AcceptDialog(object sender, RoutedEventArgs e)
    {
        bool clear = _pendingClear;
        bool removeTab = _removeTab;
        CloseDialog(sender, e);
        if (removeTab)
        {
            var old = Model;
            if (_book.Delete()) Rebind(old);
        }
        else if (clear)
        {
            Model.Clear();
            Dismiss(null, EventArgs.Empty);
            AddButton.Focus();
        }
    }

    private void UseShortcut(object sender, KeyEventArgs e)
    {
        if (Picking)
        {
            if (e.Key == Key.Escape) { CancelPicker(this, e); e.Handled = true; }
            return;
        }
        if (e.IsRepeat && e.Key is Key.O or Key.S or Key.Z or Key.M) { e.Handled = true; return; }
        if (_dragging) return;
        if (_sorting != null)
        {
            if (e.Key == Key.Escape) { CancelSort(); e.Handled = true; }
            return;
        }
        if (_showing)
        {
            if (e.Key == Key.Escape)
            {
                if (ZipLayer.Visibility == Visibility.Visible) AbortArchive(this, e);
                else CloseDialog(null, null);
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && PocketName.IsKeyboardFocused) { SaveTab(this, e); e.Handled = true; }
            return;
        }
        var ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        if (ctrl && e.Key == Key.M) { ToggleMini(this, e); e.Handled = true; return; }
        if (Compact) Expand();
        if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.O) ChooseFolder(this, e);
        else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.Z) ZipSelection(this, e);
        else if (ctrl && e.Key == Key.V) PasteFiles(this, e);
        else if (ctrl && e.Key == Key.N) NewTab(this, e);
        else if (ctrl && e.Key >= Key.D1 && e.Key <= Key.D9) SwitchTab(e.Key - Key.D1);
        else if (ctrl && e.Key == Key.Tab) SwitchTab((_book.Index + 1) % _book.Tabs.Count);
        else if (e.Key == Key.OemComma && ctrl) ShowSettings();
        else if (e.Key == Key.O && ctrl) ChooseFiles(this, e);
        else if (e.Key == Key.Z && ctrl) RestoreRemoved(this, e);
        else if (e.Key == Key.S && ctrl) ChooseDestination(this, e);
        else if (e.Key == Key.A && ctrl) ToggleAll(this, e);
        else if (e.Key == Key.F5 && Model.Items.Count > 0) Recheck(this, e);
        else if (e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.None && Model.SelectedCount > 0)
        {
            int count = Model.SelectedCount;
            Model.RemoveSelected();
            OfferUndo(count);
        }
        else if (e.Key == Key.F1) ShowHelp(this, e);
        else if (e.Key == Key.Escape) Dismiss(this, e);
        else return;
        e.Handled = true;
    }

    private void ArmHandle(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging && !_showing && Model.SelectedCount > 0)
        {
            _origin = null;
            _press = e.GetPosition(Surface);
        }
    }

    private void ArmRow(object sender, MouseButtonEventArgs e)
    {
        if (Picking || _dragging || _showing || sender is not FrameworkElement { DataContext: Entry entry } row) return;
        _origin = entry;
        _press = e.GetPosition(Surface);
        row.CaptureMouse();
        e.Handled = true;
    }

    private void FinishRow(object sender, MouseButtonEventArgs e)
    {
        var item = _origin;
        var pressed = _press;
        var element = (FrameworkElement)sender;
        Disarm();
        if (pressed.HasValue && item is not null && ReferenceEquals(item, element.DataContext)
            && new Rect(element.RenderSize).Contains(e.GetPosition(element)))
            item.Selected = !item.Selected;
        e.Handled = true;
    }

    private void ReleaseHandle(object sender, MouseButtonEventArgs e) => _press = null;

    private void Disarm()
    {
        _press = null;
        _origin = null;
        if (Mouse.Captured is UIElement element && Window.GetWindow(element) == this)
            element.ReleaseMouseCapture();
    }

    private void MoveForExport(object sender, MouseEventArgs e)
    {
        if (!_press.HasValue || _dragging) return;
        if (e.LeftButton != MouseButtonState.Pressed) { Disarm(); return; }
        var delta = e.GetPosition(Surface) - _press.Value;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        bool uncheckedRow = _origin is { Selected: false };
        Disarm();
        e.Handled = true;
        if (uncheckedRow) { Say("这项未选中。先勾选，再拖出。"); return; }
        ExportTo((data, allowed) => DragDrop.DoDragDrop(Handle, data, allowed));
    }

    internal DataObject? BuildPayload()
    {
        if (Picking || _dragging || _showing) return null;
        var transfer = Model.Prepare();
        if (transfer.UncheckedDescendant is { } conflict)
        {
            Files.ScrollIntoView(conflict);
            var label = conflict.Name.Length > 18 ? conflict.Name[..16] + "…" : conflict.Name;
            Say($"“{label}”未勾选，但文件夹会包含它。请取消勾选上级文件夹，或勾选该项后继续。", true);
            StatusBar.ToolTip = conflict.FullPath + "\n" + StatusText.Text;
            return null;
        }
        if (transfer.Blocked > 0)
        {
            var first = Model.Items.First(x => x.Selected && (x.IsBroken || x.Pending));
            Files.ScrollIntoView(first);
            Say(first.Pending ? "正在检查文件夹内容，请稍后再试。" : $"已暂停。有 {transfer.Blocked} 项不可用，请重选或取消勾选。", true);
            return null;
        }
        if (transfer.Paths.Length == 0) return null;
        return FileTransfer.Pack(transfer.Paths);
    }

    internal void ExportTo(Func<DataObject, DragDropEffects, DragDropEffects> receiver)
    {
        if (Picking || _dragging || _showing) return;
        try
        {
            var data = BuildPayload();
            if (data is null) return;
            _shiftCancelled = false;
            _dragging = true;
            Dismiss(null, EventArgs.Empty);
            var result = receiver(data, FileTransfer.Offered);
            if (_shiftCancelled) Say("已取消。文件口袋只允许复制，请勿按住 Shift 或 Alt。");
            else if ((result & DragDropEffects.Copy) == 0) Say("拖放已结束，清单已保留。");
            else Say("请到目标文件夹确认副本。清单已保留。");
        }
        catch (UnauthorizedAccessException)
        {
            Say("目标位置拒绝了访问。请检查写入权限或更换文件夹。", true);
        }
        catch (Exception ex) when (IsDropError(ex))
        {
            Say("系统未能接收这次拖放。请检查目标位置后重试。", true);
        }
        finally { _dragging = false; HideDropZone(); }
    }

    private void CheckDrag(object sender, QueryContinueDragEventArgs e)
    {
        if (!_dragging) return;
        e.Action = FileTransfer.Continue(e.EscapePressed, e.KeyStates);
        _shiftCancelled = !e.EscapePressed && e.Action == DragAction.Cancel;
        e.Handled = true;
    }

    private void ExplainDrag(object sender, RoutedEventArgs e)
        => Say("请按住拖到文件夹后再松手，或点“复制到…”。");
}
