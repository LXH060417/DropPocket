using DropPocket.Core;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Input;

namespace DropPocket;

public partial class PocketWindow
{
    private CancellationTokenSource? _archive;
    private bool _closeAfterPack;
    private string? _archiveLocation;

    private void ZipSelection(object sender, RoutedEventArgs e)
    {
        if (Busy || Model.SelectedCount == 0 || BuildPayload() == null) return;
        _showing = true;
        _lastFocused = Keyboard.FocusedElement;
        MainPanel.IsEnabled = false;
        ZipLayer.Visibility = Visibility.Visible;
        ZipTitle.Text = "打包为 ZIP";
        ZipSummary.Text = $"{Model.SelectedCount} 项 · {Entry.FormatBytes(Model.SelectedBytes)}";
        ZipHint.Foreground = (System.Windows.Media.Brush)Resources["Mute"];
        Preserve.IsChecked = false;
        Preserve.IsEnabled = SaveZip.IsEnabled = CancelZip.IsEnabled = true;
        ZipProgress.Visibility = Visibility.Collapsed;
        ZipInfo.Text = "";
        UpdateZipHint();
        CancelZip.Content = "取消";
        SaveZip.Content = "选择位置";
        SaveZip.Focus();
    }

    private void PathOptionChanged(object sender, RoutedEventArgs e)
    {
        if (_archive == null && ZipTitle.Text == "打包为 ZIP") UpdateZipHint();
    }

    private void UpdateZipHint()
    {
        string info = Preserve.IsChecked == true
            ? "将包含来源目录名，分享前请核对。"
            : "包内重名自动编号，不覆盖现有 ZIP。";
        if (Model.Items.Any(x => x.Selected && x.IsFolder)) info += "\n将一并打包文件夹内的隐藏项。";
        ZipHint.Text = info;
    }

    private async void SaveArchive(object sender, RoutedEventArgs e)
    {
        var result = await PickAsync(PickKind.SaveZip);
        if (result.Length == 1) await PackAsync(result[0], Preserve.IsChecked == true);
    }

    internal async Task PackAsync(string destination, bool preserve)
    {
        if (_archive != null || ZipLayer.Visibility != Visibility.Visible) return;
        var selection = Model.Prepare();
        if (selection.Blocked > 0 || selection.Paths.Length == 0)
        {
            CloseDialog(this, null);
            Say("选中内容已变更，请复查文件后重试。", true);
            return;
        }
        using var cancel = new CancellationTokenSource();
        _archive = cancel;
        SaveZip.IsEnabled = Preserve.IsEnabled = false;
        ZipInfo.Text = "正在核对来源…";
        ZipTitle.Text = "正在打包";
        CancelZip.Content = "取消打包";
        ZipProgress.IsIndeterminate = true;
        ZipProgress.Visibility = Visibility.Visible;
        var progress = new Progress<PackingProgress>(info =>
        {
            if (!ReferenceEquals(_archive, cancel) || cancel.IsCancellationRequested) return;
            ZipProgress.IsIndeterminate = false;
            var pct = info.Total == 0 ? 100 : Math.Clamp(info.Copied * 100d / info.Total, 0, 100);
            ZipProgress.Value = pct;
            ZipInfo.Text = $"{pct:0}%   {info.File}";
        });
        try
        {
            var result = await Task.Run(() => ArchiveWriter.Create(selection.Paths, destination, preserve, progress, cancel.Token));
            CloseDialog(this, null);
            var renamed = result.Renamed == 0 ? "" : $" · {result.Renamed} 项已改名";
            Say($"ZIP 已保存 · {result.Files} 个文件{renamed}");
            _archiveLocation = result.Destination;
            FindArchive.Visibility = Visibility.Visible;
            _notice.Interval = TimeSpan.FromSeconds(12);
        }
        catch (OperationCanceledException)
        {
            CloseDialog(this, null);
            Say("打包已取消，原文件和清单都保留。");
        }
        catch (Exception ex) when (IsDropError(ex) || ex is OverflowException)
        {
            ZipProgress.Visibility = Visibility.Collapsed;
            ZipTitle.Text = "未能完成打包";
            ZipHint.Foreground = (System.Windows.Media.Brush)Resources["WarnInk"];
            ZipHint.Text = ex is UnauthorizedAccessException ? "不能读取所选内容或写入目标位置。请检查权限。"
                : File.Exists(destination) ? "文件名已存在，请换一个名称。"
                : "检查来源是否已变更、被占用或不可访问，以及目标磁盘的剩余空间。不要把 ZIP 存在选中的文件夹内。";
            ZipInfo.Text = "";
            SaveZip.IsEnabled = Preserve.IsEnabled = CancelZip.IsEnabled = true;
            SaveZip.Content = "重新选择位置…";
            CancelZip.Content = "取消";
        }
        finally
        {
            _archive = null;
            if (_closeAfterPack) _ = Dispatcher.BeginInvoke(new Action(Close));
        }
    }

    private void AbortArchive(object sender, RoutedEventArgs e)
    {
        if (_archive == null) { CloseDialog(this, null); return; }
        _archive.Cancel();
        CancelZip.IsEnabled = false;
        ZipInfo.Text = "正在取消并清理临时文件…";
    }
    private void GuardArchiveClose(object? sender, CancelEventArgs e)
    {
        if (_archive == null) return;
        e.Cancel = true; _closeAfterPack = true; AbortArchive(this, new RoutedEventArgs());
    }
    private void RevealArchive(object sender, RoutedEventArgs e)
    {
        if (_archiveLocation != null) Locate(_archiveLocation);
    }
}
