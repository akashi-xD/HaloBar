using HaloBar.Models;
using HaloBar.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace HaloBar
{
    public partial class DockWindow : Window
    {
        private readonly DockService _dockService = new();
        private readonly DispatcherTimer _refreshTimer;
        private List<PinnedAppEntry> _apps = new();

        public DockWindow()
        {
            InitializeComponent();

            Loaded += DockWindow_Loaded;
            SourceInitialized += DockWindow_SourceInitialized;

            _refreshTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(2)
            };
            _refreshTimer.Tick += (_, _) => RefreshRunningIndicators();
        }

        private void DockWindow_Loaded(object sender, RoutedEventArgs e)
        {
            PositionDock();
            LoadApps();
            ForceTopmost();
            _refreshTimer.Start();
        }

        private void DockWindow_SourceInitialized(object? sender, EventArgs e)
        {
            MakeToolWindow();
            ForceTopmost();
        }

        private void PositionDock()
        {
            double screenWidth = SystemParameters.PrimaryScreenWidth;
            double screenHeight = SystemParameters.PrimaryScreenHeight;

            Left = (screenWidth - Width) / 2;
            Top = screenHeight - Height - 20;
        }

        private void LoadApps()
        {
            _apps = _dockService.LoadPinnedApps();
            DockItemsControl.ItemsSource = _apps;
            Dispatcher.BeginInvoke(new Action(RefreshRunningIndicators), DispatcherPriority.Loaded);
        }

        private void RefreshRunningIndicators()
        {
            foreach (var button in FindVisualChildren<Button>(DockItemsControl))
            {
                if (button.Tag is not PinnedAppEntry app)
                    continue;

                var stackPanel = FindAncestor<StackPanel>(button);
                if (stackPanel is null)
                    continue;

                var dot = stackPanel.Children.OfType<Ellipse>().FirstOrDefault();
                if (dot is null)
                    continue;

                dot.Visibility = _dockService.IsRunning(app)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        private void DockItemButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button button || button.Tag is not PinnedAppEntry app)
                return;

            _dockService.LaunchOrFocus(app);
            Dispatcher.BeginInvoke(new Action(RefreshRunningIndicators), DispatcherPriority.ApplicationIdle);
        }

        private void UnpinMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem menuItem || menuItem.Tag is not PinnedAppEntry app)
                return;

            bool removed = _dockService.RemovePinnedApp(app);
            if (removed)
            {
                LoadApps();
            }
        }

        private void DockWindow_DragEnter(object sender, DragEventArgs e)
        {
            UpdateDragState(e);
        }

        private void DockWindow_DragOver(object sender, DragEventArgs e)
        {
            UpdateDragState(e);
        }

        private void DockWindow_DragLeave(object sender, DragEventArgs e)
        {
            HideDropOverlay();
        }

        private void DockWindow_Drop(object sender, DragEventArgs e)
        {
            try
            {
                HideDropOverlay();

                if (!e.Data.GetDataPresent(DataFormats.FileDrop))
                    return;

                if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
                    return;

                bool addedAny = false;

                foreach (string file in files)
                {
                    bool added = _dockService.TryAddPinnedAppFromPath(file);
                    if (added)
                        addedAny = true;
                }

                if (addedAny)
                {
                    LoadApps();
                }
            }
            finally
            {
                e.Handled = true;
            }
        }

        private void UpdateDragState(DragEventArgs e)
        {
            bool valid = false;

            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                {
                    valid = files.All(IsSupportedDropFile);
                }
            }

            e.Effects = valid ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;

            if (valid)
                ShowDropOverlay();
            else
                HideDropOverlay();
        }

        private static bool IsSupportedDropFile(string path)
        {
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            return ext == ".exe" || ext == ".lnk";
        }

        private void ShowDropOverlay()
        {
            DropOverlay.Visibility = Visibility.Visible;
            DockBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(180, 0, 163, 255));
        }

        private void HideDropOverlay()
        {
            DropOverlay.Visibility = Visibility.Collapsed;
            DockBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(51, 255, 255, 255));
        }

        private void MakeToolWindow()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            exStyle |= WS_EX_TOOLWINDOW;
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
        }

        private void ForceTopmost()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;

            SetWindowPos(
                hwnd,
                HWND_TOPMOST,
                0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        private static T? FindAncestor<T>(DependencyObject child) where T : DependencyObject
        {
            DependencyObject? parent = VisualTreeHelper.GetParent(child);

            while (parent is not null)
            {
                if (parent is T typedParent)
                    return typedParent;

                parent = VisualTreeHelper.GetParent(parent);
            }

            return null;
        }

        private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null)
                yield break;

            int count = VisualTreeHelper.GetChildrenCount(parent);

            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);

                if (child is T typedChild)
                    yield return typedChild;

                foreach (var descendant in FindVisualChildren<T>(child))
                    yield return descendant;
            }
        }

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOACTIVATE = 0x0010;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(
            IntPtr hWnd,
            IntPtr hWndInsertAfter,
            int X,
            int Y,
            int cx,
            int cy,
            uint uFlags);
    }
}
