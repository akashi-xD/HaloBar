using HaloBar.Services;
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Input;

namespace HaloBar
{
    public partial class MainWindow : Window
    {
        private const int HOTKEY_ID = 9000;
        private const uint MOD_ALT = 0x0001;
        private const uint VK_SPACE = 0x20;
        private readonly DispatcherTimer _uiTimer;
        private readonly DispatcherTimer _topmostTimer;
        private readonly MediaSessionService _mediaSessionService = new();

        private LauncherWindow? _launcherWindow;
        private DockWindow? _dockWindow;
        public MainWindow()
        {
            InitializeComponent();

            Loaded += MainWindow_Loaded;
            SourceInitialized += MainWindow_SourceInitialized;

            LauncherButton.Click += LauncherButton_Click;
            PrevTrackButton.Click += PrevTrackButton_Click;
            PlayPauseButton.Click += PlayPauseButton_Click;
            NextTrackButton.Click += NextTrackButton_Click;

            _uiTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(800)
            };

            _uiTimer.Tick += async (_, _) =>
            {
                UpdateDateTime();
                UpdateKeyboardLayout();
                UpdateMockVolume();
                await UpdateMediaAsync();
            };

            _topmostTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(2)
            };

            _topmostTimer.Tick += (_, _) =>
            {
                if (_launcherWindow is null || !_launcherWindow.IsVisible)
                    RestoreTopmost();
            };
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            PositionTopBar();
            UpdateDateTime();
            UpdateKeyboardLayout();
            UpdateMockVolume();
            await UpdateMediaAsync();
            RestoreTopmost();
            OpenDockIfNeeded();
            _uiTimer.Start();
            _topmostTimer.Start();
        }
        private void OpenDockIfNeeded()
        {
            if (_dockWindow is not null)
                return;

            _dockWindow = new DockWindow();
            _dockWindow.Show();

            _dockWindow.Closed += (_, _) =>
            {
                _dockWindow = null;
            };
        }
        private void MainWindow_SourceInitialized(object? sender, EventArgs e)
        {
            MakeToolWindow();
            RestoreTopmost();

            var helper = new WindowInteropHelper(this);
            RegisterHotKey(helper.Handle, HOTKEY_ID, MOD_ALT, VK_SPACE);

            HwndSource source = HwndSource.FromHwnd(helper.Handle);
            source.AddHook(HwndHook);
        }

        private void LauncherButton_Click(object sender, RoutedEventArgs e)
        {
            if (_launcherWindow is not null)
            {
                if (_launcherWindow.IsVisible)
                {
                    _launcherWindow.Activate();
                    return;
                }

                _launcherWindow = null;
            }

            _launcherWindow = new LauncherWindow
            {
                Owner = this,
                Width = 560,
                Height = 420,
                Left = Left,
                Top = Top + Height + 10
            };

            _launcherWindow.Closed += (_, _) =>
            {
                _launcherWindow = null;
                Dispatcher.BeginInvoke(new Action(RestoreTopmost), DispatcherPriority.ApplicationIdle);
            };

            _launcherWindow.Show();
        }

        private async void PrevTrackButton_Click(object sender, RoutedEventArgs e)
        {
            await _mediaSessionService.PreviousAsync();
            await UpdateMediaAsync();
        }

        private async void PlayPauseButton_Click(object sender, RoutedEventArgs e)
        {
            await _mediaSessionService.TogglePlayPauseAsync();
            await UpdateMediaAsync();
        }

        private async void NextTrackButton_Click(object sender, RoutedEventArgs e)
        {
            await _mediaSessionService.NextAsync();
            await UpdateMediaAsync();
        }

        public void RestoreTopmost()
        {
            try
            {
                Topmost = false;
                Topmost = true;
                ForceTopmost();
            }
            catch
            {
            }
        }

        private void PositionTopBar()
        {
            double screenWidth = SystemParameters.PrimaryScreenWidth;
            Left = (screenWidth - Width) / 2;
            Top = 10;
        }

        private void UpdateDateTime()
        {
            DateTime now = DateTime.Now;
            DateText.Text = now.ToString("dd MMM", CultureInfo.InvariantCulture);
            TimeText.Text = now.ToString("HH:mm");
        }

        private void UpdateKeyboardLayout()
        {
            try
            {
                IntPtr hwnd = GetForegroundWindow();
                if (hwnd == IntPtr.Zero)
                    return;

                uint threadId = GetWindowThreadProcessId(hwnd, IntPtr.Zero);
                IntPtr hkl = GetKeyboardLayout(threadId);

                int languageId = LowWord((long)hkl);
                var culture = new CultureInfo(languageId);

                string code = culture.TwoLetterISOLanguageName.ToUpperInvariant();

                LayoutText.Text = code switch
                {
                    "EN" => "ENG",
                    "RU" => "RUS",
                    _ => code
                };
            }
            catch
            {
                LayoutText.Text = "---";
            }
        }

        private void UpdateMockVolume()
        {
            VolumeText.Text = "Vol 100%";
        }

        private async System.Threading.Tasks.Task UpdateMediaAsync()
        {
            var media = await _mediaSessionService.GetCurrentMediaInfoAsync();

            if (media is null || !media.HasMedia)
            {
                MediaStateIcon.Text = "♪";
                TrackText.Text = "No media";
                ArtistText.Text = "";
                PlayPauseButton.Content = "⏯";
                return;
            }

            MediaStateIcon.Text = media.IsPlaying ? "▶" : "⏸";
            TrackText.Text = TrimText(media.Title, 40);
            ArtistText.Text = TrimText(media.Artist, 36);
            PlayPauseButton.Content = media.IsPlaying ? "⏸" : "▶";
        }

        private static string TrimText(string? text, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(text))
                return "";

            text = text.Trim();

            if (text.Length <= maxLength)
                return text;

            return text.Substring(0, maxLength - 1) + "…";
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

        private static int LowWord(long number)
        {
            return (int)(number & 0xFFFF);
        }

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOACTIVATE = 0x0010;

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr processId);

        [DllImport("user32.dll")]
        private static extern IntPtr GetKeyboardLayout(uint idThread);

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

        private IntPtr HwndHook(
            IntPtr hwnd,
            int msg,
            IntPtr wParam,
            IntPtr lParam,
            ref bool handled)
        {
            const int WM_HOTKEY = 0x0312;

            if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
            {
                Dispatcher.Invoke(() =>
                {
                    ToggleLauncher();
                });

                handled = true;
            }

            return IntPtr.Zero;
        }

        private void ToggleLauncher()
        {
            if (_launcherWindow != null && _launcherWindow.IsVisible)
            {
                _launcherWindow.Close();
                return;
            }

            _launcherWindow = new LauncherWindow
            {
                Owner = this,
                Width = 560,
                Height = 420,
                Left = Left,
                Top = Top + Height + 10
            };

            _launcherWindow.Closed += (_, _) =>
            {
                _launcherWindow = null;
                RestoreTopmost();
            };

            _launcherWindow.Show();
        }

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(
            IntPtr hWnd,
            int id,
            uint fsModifiers,
            uint vk);
    }
}