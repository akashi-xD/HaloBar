using HaloBar.Models;
using HaloBar.Services;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace HaloBar
{
    public partial class LauncherWindow : Window
    {
        private readonly AppLauncherService _launcherService = new();
        private readonly List<AppEntry> _allApps;
        private bool _isClosing;

        public LauncherWindow()
        {
            InitializeComponent();

            _allApps = _launcherService.GetApplications();

            Loaded += LauncherWindow_Loaded;
            Activated += LauncherWindow_Activated;
            Deactivated += LauncherWindow_Deactivated;
        }

        private void LauncherWindow_Loaded(object sender, RoutedEventArgs e)
        {
            RefreshResults("");
            SearchBox.Focus();
            Title = $"Launcher ({_allApps.Count})";
        }

        private void LauncherWindow_Activated(object? sender, EventArgs e)
        {
            if (!_isClosing)
                SearchBox.Focus();
        }

        private void LauncherWindow_Deactivated(object? sender, EventArgs e)
        {
            SafeClose();
        }

        private void SafeClose()
        {
            if (_isClosing)
                return;

            _isClosing = true;

            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    if (IsVisible)
                        Close();
                }
                catch
                {
                }
            }), DispatcherPriority.Background);
        }

        private void SearchBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            RefreshResults(SearchBox.Text);
        }

        private void RefreshResults(string query)
        {
            var results = _launcherService.Search(_allApps, query, 12);
            AppsListBox.ItemsSource = results;

            if (results.Count > 0)
                AppsListBox.SelectedIndex = 0;
            else
                AppsListBox.SelectedIndex = -1;
        }

        private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Down)
            {
                if (AppsListBox.Items.Count > 0)
                {
                    AppsListBox.Focus();

                    int nextIndex = AppsListBox.SelectedIndex < 0
                        ? 0
                        : Math.Min(AppsListBox.SelectedIndex + 1, AppsListBox.Items.Count - 1);

                    AppsListBox.SelectedIndex = nextIndex;
                    AppsListBox.ScrollIntoView(AppsListBox.SelectedItem);
                }

                e.Handled = true;
            }
            else if (e.Key == Key.Up)
            {
                if (AppsListBox.Items.Count > 0)
                {
                    AppsListBox.Focus();

                    int nextIndex = AppsListBox.SelectedIndex < 0
                        ? 0
                        : Math.Max(AppsListBox.SelectedIndex - 1, 0);

                    AppsListBox.SelectedIndex = nextIndex;
                    AppsListBox.ScrollIntoView(AppsListBox.SelectedItem);
                }

                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                LaunchSelected();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                SafeClose();
                e.Handled = true;
            }
        }

        private void AppsListBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                LaunchSelected();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                SafeClose();
                e.Handled = true;
            }
            else if (e.Key == Key.Up && AppsListBox.SelectedIndex <= 0)
            {
                SearchBox.Focus();
                SearchBox.CaretIndex = SearchBox.Text.Length;
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                SearchBox.Focus();
                SearchBox.CaretIndex = SearchBox.Text.Length;
                e.Handled = true;
            }
            else if (e.Key == Key.Down || e.Key == Key.Up)
            {
                AppsListBox.ScrollIntoView(AppsListBox.SelectedItem);
            }
        }

        private void AppsListBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
        }

        private void AppsListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            LaunchSelected();
        }

        private void LaunchSelected()
        {
            if (AppsListBox.SelectedItem is not AppEntry app)
                return;

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = app.Path,
                    UseShellExecute = true
                });

                if (Owner is MainWindow mainWindow)
                {
                    mainWindow.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        mainWindow.RestoreTopmost();
                    }), DispatcherPriority.ApplicationIdle);
                }

                SafeClose();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось запустить:\n{app.Name}\n\n{ex.Message}");
            }
        }
    }
}