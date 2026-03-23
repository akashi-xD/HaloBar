using HaloBar.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace HaloBar.Services
{
    public class DockService
    {
        private const string ConfigFileName = "pinned-apps.json";

        public List<PinnedAppEntry> LoadPinnedApps()
        {
            string configPath = GetConfigPath();

            List<PinnedAppEntry> apps;

            if (!File.Exists(configPath))
            {
                apps = GetDefaultApps();
                SavePinnedApps(apps);
            }
            else
            {
                try
                {
                    string json = File.ReadAllText(configPath);
                    apps = JsonSerializer.Deserialize<List<PinnedAppEntry>>(json)
                           ?? new List<PinnedAppEntry>();
                }
                catch
                {
                    apps = GetDefaultApps();
                    SavePinnedApps(apps);
                }
            }

            apps = apps
                .Where(x => !string.IsNullOrWhiteSpace(x.Name) && !string.IsNullOrWhiteSpace(x.Path))
                .ToList();

            foreach (var app in apps)
            {
                app.IconPath = DockIconService.GetOrCreateIconPath(app);
            }

            return apps;
        }

        public void SavePinnedApps(List<PinnedAppEntry> apps)
        {
            string configPath = GetConfigPath();

            var toSave = apps
                .Select(x => new PinnedAppEntry
                {
                    Name = x.Name,
                    Path = x.Path,
                    ProcessName = x.ProcessName,
                    IconPath = ""
                })
                .ToList();

            var options = new JsonSerializerOptions
            {
                WriteIndented = true
            };

            string json = JsonSerializer.Serialize(toSave, options);
            File.WriteAllText(configPath, json);

            System.Windows.MessageBox.Show(
                $"JSON сохранен:\n{configPath}\n\nЗаписей: {toSave.Count}",
                "HaloBar Dock");
        }

        public bool TryAddPinnedAppFromPath(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return false;

            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            if (ext != ".exe" && ext != ".lnk")
                return false;

            var apps = LoadPinnedApps();

            string name = Path.GetFileNameWithoutExtension(filePath).Trim();
            if (string.IsNullOrWhiteSpace(name))
                return false;

            string processName = GuessProcessName(filePath);

            bool alreadyExists = apps.Any(x =>
                string.Equals(x.Path, filePath, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(processName) &&
                 string.Equals(x.ProcessName, processName, StringComparison.OrdinalIgnoreCase)));

            if (alreadyExists)
                return false;

            var newApp = new PinnedAppEntry
            {
                Name = name,
                Path = filePath,
                ProcessName = processName,
                IconPath = ""
            };

            newApp.IconPath = DockIconService.GetOrCreateIconPath(newApp);

            apps.Add(newApp);
            SavePinnedApps(apps);

            return true;
        }

        public bool RemovePinnedApp(PinnedAppEntry app)
        {
            if (app is null)
                return false;

            var apps = LoadPinnedApps();

            int removed = apps.RemoveAll(x =>
                string.Equals(x.Path, app.Path, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.Name, app.Name, StringComparison.OrdinalIgnoreCase));

            if (removed == 0)
                return false;

            SavePinnedApps(apps);
            return true;
        }

        public bool IsRunning(PinnedAppEntry app)
        {
            if (string.IsNullOrWhiteSpace(app.ProcessName))
                return false;

            if (app.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase))
                return false;

            try
            {
                return Process.GetProcessesByName(app.ProcessName)
                    .Any(p =>
                    {
                        try
                        {
                            return p.MainWindowHandle != IntPtr.Zero;
                        }
                        catch
                        {
                            return false;
                        }
                    });
            }
            catch
            {
                return false;
            }
        }

        public void LaunchOrFocus(PinnedAppEntry app)
        {
            if (TryFocusExistingWindow(app))
                return;

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = app.Path,
                    UseShellExecute = true
                });
            }
            catch
            {
            }
        }

        private bool TryFocusExistingWindow(PinnedAppEntry app)
        {
            if (string.IsNullOrWhiteSpace(app.ProcessName))
                return false;

            try
            {
                var processes = Process.GetProcessesByName(app.ProcessName)
                    .Where(p =>
                    {
                        try
                        {
                            return p.MainWindowHandle != IntPtr.Zero;
                        }
                        catch
                        {
                            return false;
                        }
                    })
                    .ToList();

                foreach (var process in processes)
                {
                    try
                    {
                        ShowWindow(process.MainWindowHandle, SW_RESTORE);
                        SetForegroundWindow(process.MainWindowHandle);
                        return true;
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            return false;
        }

        private static string GuessProcessName(string filePath)
        {
            string ext = Path.GetExtension(filePath).ToLowerInvariant();

            if (ext == ".exe" || ext == ".lnk")
                return Path.GetFileNameWithoutExtension(filePath);

            return "";
        }

        private static string GetConfigPath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HaloBar");

            Directory.CreateDirectory(dir);

            return Path.Combine(dir, ConfigFileName);
        }

        private List<PinnedAppEntry> GetDefaultApps()
        {
            return new List<PinnedAppEntry>
            {
                new()
                {
                    Name = "Проводник",
                    Path = "C:\\Windows\\explorer.exe",
                    ProcessName = "explorer"
                },
                new()
                {
                    Name = "Блокнот",
                    Path = "C:\\Windows\\System32\\notepad.exe",
                    ProcessName = "notepad"
                },
                new()
                {
                    Name = "Paint",
                    Path = "C:\\Windows\\System32\\mspaint.exe",
                    ProcessName = "mspaint"
                }
            };
        }

        private const int SW_RESTORE = 9;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    }
}
