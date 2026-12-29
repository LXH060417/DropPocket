using DropPocket.Core;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DropPocket;

public partial class PocketWindow
{
    private Border? _menu;
    private FrameworkElement? _menuAnchor;
    private Entry? _menuEntry;
    private Point? _menuPoint;

    public static readonly DependencyProperty DetailsShownProperty =
        DependencyProperty.RegisterAttached("DetailsShown", typeof(bool), typeof(PocketWindow),
            new FrameworkPropertyMetadata(false));

    public static bool GetDetailsShown(DependencyObject element) => (bool)element.GetValue(DetailsShownProperty);
    public static void SetDetailsShown(DependencyObject element, bool value) => element.SetValue(DetailsShownProperty, value);
    private bool DetailsShown => GetDetailsShown(Files);

    private void ToggleDetails()
    {
        SetDetailsShown(Files, !DetailsShown);
        DetailMark.Visibility = DetailsShown ? Visibility.Visible : Visibility.Hidden;
        AutomationProperties.SetName(DetailsButton, DetailsShown ? "隐藏详情" : "显示详情");
        UpdateCounts();
    }

    private void OpenAddMenu(object sender, RoutedEventArgs e)
    {
        AddMore.Visibility = sender == AddOptionsButton ? Visibility.Collapsed : Visibility.Visible;
        Present(AddFlyout, (FrameworkElement)sender);
    }
    private void OpenMoreMenu(object sender, RoutedEventArgs e)
    {
        bool populated = Model.Items.Count > 0;
        RefreshButton.Visibility = ClearButton.Visibility = populated ? Visibility.Visible : Visibility.Collapsed;
        RestoreButton.Visibility = Model.CanUndo ? Visibility.Visible : Visibility.Collapsed;
        RecentCommands.Visibility = populated || Model.CanUndo ? Visibility.Visible : Visibility.Collapsed;
        Present(MoreFlyout, MoreButton);
    }

    private void OpenTabList(object sender, RoutedEventArgs e)
    {
        Present(PocketFlyout, AllTabsButton);
        if (_menu == PocketFlyout && TabStrip.Children[_book.Index] is Button tab)
        {
            tab.Focus();
            tab.BringIntoView();
        }
    }

    private void EditActive(object sender, MouseButtonEventArgs e)
    {
        if (!Busy) EditTab(sender, e);
        e.Handled = true;
    }

    private void WheelTabs(object sender, MouseWheelEventArgs e)
    {
        if (Busy || _book.Tabs.Count == 1) return;
        int count = _book.Tabs.Count;
        SwitchTab((_book.Index + count - Math.Sign(e.Delta)) % count);
        e.Handled = true;
    }

    private void OpenRowMenu(object sender, MouseButtonEventArgs e)
    {
        if (Busy || e.OriginalSource is not DependencyObject target ||
           ItemsControl.ContainerFromElement(Files, target) is not ListBoxItem { DataContext: Entry item }) return;
        ShowRowOptions(item, e.GetPosition(Surface));
        e.Handled = true;
    }

    internal void ShowRowOptions(Entry item, Point at)
    {
        int i = Model.Items.IndexOf(item);
        if (Busy || i < 0) return;
        _menuEntry = item;
        LocateButton.IsEnabled = !item.IsBroken;
        MoveUp.IsEnabled = i > 0;
        MoveDown.IsEnabled = i + 1 < Model.Items.Count;
        Present(RowFlyout, Files, at);
    }

    private void Present(Border panel, FrameworkElement anchor, Point? at = null)
    {
        if (Busy) return;
        _autoFold.Stop();
        _menu = panel;
        _menuAnchor = anchor;
        _menuPoint = at;
        FlyoutLayer.Visibility = panel.Visibility = Visibility.Visible;
        PositionMenu();
        panel.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    // Render inline to keep keyboard navigation, dismissal and dark mode in one window.
    private void PositionMenu()
    {
        if (_menu == null || _menuAnchor == null || Surface.ActualWidth < 100 || Surface.ActualHeight < 100) return;
        var anchor = _menuAnchor;
        var panel = _menu;
        var pt = _menuPoint ?? anchor.TranslatePoint(new Point(0, 0), Surface);
        double edge = 10;
        double width = Surface.ActualWidth, height = Surface.ActualHeight;
        bool toolbar = anchor != AddOptionsButton && !_menuPoint.HasValue;
        double top = toolbar ? TitleBar.ActualHeight + 3 : edge;
        panel.Margin = new Thickness(0);
        panel.MaxHeight = Math.Max(1, height - top - edge);
        panel.Measure(new Size(width - edge * 2, panel.MaxHeight));
        var dims = panel.DesiredSize;
        double x = anchor == AllTabsButton || _menuPoint.HasValue ? pt.X : pt.X + anchor.ActualWidth - dims.Width;
        double y = top;
        if (anchor == AddOptionsButton)
        {
            x = (width - dims.Width) / 2;
            y = pt.Y + anchor.ActualHeight + 6;
            if (y + dims.Height > height - edge) y = pt.Y - 6 - dims.Height;
        }
        else if (_menuPoint.HasValue) y = pt.Y;
        x = Math.Clamp(x, edge, Math.Max(edge, width - dims.Width - edge));
        y = Math.Clamp(y, edge, Math.Max(edge, height - dims.Height - edge));
        panel.Margin = new Thickness(x, y, 0, 0);
    }

    private void FlyoutBackground(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource != FlyoutLayer) return;
        DismissMenu();
        e.Handled = true;
    }

    internal void DismissMenu(bool restoreFocus = true)
    {
        if (_menu == null) return;
        _menu.Visibility = FlyoutLayer.Visibility = Visibility.Collapsed;
        var anchor = _menuAnchor;
        _menu = null;
        _menuAnchor = null;
        _menuEntry = null;
        _menuPoint = null;
        if (restoreFocus && anchor is { IsVisible: true, IsEnabled: true }) anchor.Focus();
        ScheduleFold();
    }

    private bool MenuKey(KeyEventArgs e)
    {
        if (_menu == null) return false;
        if (e.Key == Key.Escape)
        {
            DismissMenu();
            e.Handled = true;
            return true;
        }
        if (e.Key is Key.Up or Key.Down or Key.Home or Key.End)
        {
            var move = e.Key switch
            {
                Key.Up => FocusNavigationDirection.Previous,
                Key.Down => FocusNavigationDirection.Next,
                Key.Home => FocusNavigationDirection.First,
                _ => FocusNavigationDirection.Last
            };
            var source = e.Key is Key.Home or Key.End ? _menu : Keyboard.FocusedElement as UIElement ?? _menu;
            source.MoveFocus(new TraversalRequest(move));
            e.Handled = true;
            return true;
        }
        if (e.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift ||
            e.Key == Key.Tab && Keyboard.Modifiers != ModifierKeys.Control)
            return true;
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 || e.Key is Key.F1 or Key.F5 or Key.Delete)
        {
            DismissMenu();
            return false;
        }
        return true;
    }

    private void MenuCommand(object sender, RoutedEventArgs e)
    {
        var row = _menuEntry;
        DismissMenu();
        if (Busy) return;
        if (sender == NewTabButton) NewTab(sender, e);
        else if (sender == EditTabButton) EditTab(sender, e);
        else if (sender == AddMore) ChooseFiles(sender, e);
        else if (sender == AddFirstFolder) ChooseFolder(sender, e);
        else if (sender == PasteButton) PasteFiles(sender, e);
        else if (sender == DetailsButton) ToggleDetails();
        else if (sender == PinButton) ToggleTopmost(sender, e);
        else if (sender == FoldButton) ToggleMini(sender, e);
        else if (sender == RefreshButton) Recheck(sender, e);
        else if (sender == ClearButton) ClearList(sender, e);
        else if (sender == RestoreButton) RestoreRemoved(sender, e);
        else if (sender == SettingsButton) ShowSettings();
        else if (sender == HelpButton) ShowHelp(sender, e);
        else if (row != null)
        {
            int index = Model.Items.IndexOf(row);
            if (index < 0) return;
            if (sender == LocateButton) Locate(row.FullPath);
            else if (sender == RemoveRow) { Model.Remove(row); OfferUndo(1); }
            else if (sender == MoveUp || sender == MoveDown)
            {
                if (Model.Move(row, index + (sender == MoveUp ? -1 : 1))) Files.ScrollIntoView(row);
            }
        }
    }
}
