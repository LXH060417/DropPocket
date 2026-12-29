using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Input;

namespace DropPocket;

public partial class PocketWindow
{
    private CancellationTokenSource? _picker;
    internal bool Picking => _picker != null;
    internal Func<PickKind, CancellationToken, Task<string[]>> Picker { get; set; } = PickerProcess.ShowAsync;

    internal async Task<string[]> PickAsync(PickKind kind)
    {
        bool saving = kind == PickKind.SaveZip;
        if (_shutdown || Picking || _archive != null ||
            (saving ? ZipLayer.Visibility != Visibility.Visible : Busy)) return [];
        using var cancel = new CancellationTokenSource();
        _picker = cancel;
        bool pinned = Topmost;
        var focus = Keyboard.FocusedElement;
        bool enabled = MainPanel.IsEnabled;
        MainPanel.IsEnabled = ZipLayer.IsEnabled = false;
        Topmost = false;
        PickerTitle.Text = PickerProcess.Title(kind);
        PickerInfo.Text = "请在系统窗口选择。窗口没有响应时，也可以在这里取消，已收集的内容会保留。";
        CancelPick.IsEnabled = true;
        PickerLayer.Visibility = Visibility.Visible;
        CancelPick.Focus();
        try
        {
            // A late or unresponsive provider cannot add files after cancellation.
            var paths = await Picker(kind, cancel.Token).WaitAsync(cancel.Token);
            return _shutdown || cancel.IsCancellationRequested ? [] : paths;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { return []; }
        catch (Exception e) when (IsDropError(e) || e is Win32Exception or InvalidDataException)
        {
            if (!_shutdown && !cancel.IsCancellationRequested)
            {
                if (saving) ZipInfo.Text = "未能选择保存位置，请重试。";
                else Say("未能打开系统选择窗口。可以重试，或直接拖入文件。", true);
            }
            return [];
        }
        finally
        {
            _picker = null;
            if (!_shutdown)
            {
                PickerLayer.Visibility = Visibility.Collapsed;
                MainPanel.IsEnabled = enabled;
                ZipLayer.IsEnabled = true;
                Topmost = pinned;
                if (focus is UIElement { IsVisible: true, IsEnabled: true } el) el.Focus();
                ScheduleFold();
            }
        }
    }

    private void CancelPicker(object sender, RoutedEventArgs e) => _picker?.Cancel();
}
