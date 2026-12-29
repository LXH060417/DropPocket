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
    private bool _zipFailed;
    private bool _sameNameInZip;
    private bool _containsFolder;
    private string? _archiveLocation;

    private void ZipSelection(object sender, RoutedEventArgs e)
    {
        if (Busy || Model.SelectedCount == 0 || BuildPayload() is not { } data) return;
        var paths = data.GetFileDropList().Cast<string>().ToArray();
        _sameNameInZip = paths.Select(System.IO.Path.GetFileName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != paths.Length;
        _containsFolder = Model.Items.Any(e => e.Selected && e.IsFolder);
        _zipFailed = false;
        _showing = true;
        _lastFocused = Keyboard.FocusedElement;
        MainPanel.IsEnabled = false;
        ZipLayer.Visibility = Visibility.Visible;
        ZipTitle.Text = "打包 ZIP";
        ZipSummary.Text = $"{Model.SelectedCount} 项 · {Entry.FormatBytes(Model.SelectedBytes)}";
        ZipHint.Foreground = (System.Windows.Media.Brush)Resources["Mute"];
        Preserve.IsChecked = false;
        Preserve.IsEnabled = SaveZip.IsEnabled = CancelZip.IsEnabled = true;
        ZipProgress.Visibility = Visibility.Collapsed;
        ZipInfo.Text = "";
        UpdateZipHint();
        CancelZip.Content = "取消";
        SaveZip.Content = "保存到…";
        SaveZip.Focus();
    }

    private void PathOptionChanged(object sender, RoutedEventArgs e)
    {
        if (_archive == null && !_zipFailed) UpdateZipHint();
    }

    private void UpdateZipHint()
    {
        List<string> hints = [];
        if (Preserve.IsChecked == true) hints.Add("将保留来源目录名");
        else if (_sameNameInZip) hints.Add("重名项自动编号");
        if (_containsFolder) hints.Add("含隐藏项");
        ZipHint.Text = string.Join(" · ", hints);
        ZipHint.Visibility = hints.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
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
        ZipHint.Visibility = Visibility.Collapsed;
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
            Say("已取消，清单保留。");
        }
        catch (Exception ex) when (IsDropError(ex) || ex is OverflowException)
        {
            ZipProgress.Visibility = Visibility.Collapsed;
            _zipFailed = true;
            ZipHint.Visibility = Visibility.Visible;
            ZipTitle.Text = "打包失败";
            ZipHint.Foreground = (System.Windows.Media.Brush)Resources["WarnInk"];
            ZipHint.Text = ex is UnauthorizedAccessException ? "请检查读写权限。"
                : File.Exists(destination) ? "文件名已存在，请换一个名称。"
                : "请检查来源和剩余空间，另选所选目录以外的位置。";
            ZipInfo.Text = "";
            SaveZip.IsEnabled = Preserve.IsEnabled = CancelZip.IsEnabled = true;
            SaveZip.Content = "另存到…";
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
        ZipInfo.Text = "正在取消…";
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
