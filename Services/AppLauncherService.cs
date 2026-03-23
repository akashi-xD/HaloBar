using HaloBar.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HaloBar.Services
{
    public class AppLauncherService
    {
        public List<AppEntry> GetApplications()
        {
            var results = new List<AppEntry>();

            AddStartMenuShortcuts(results);
            AddDesktopShortcuts(results);
            AddProgramFilesExecutables(results);
            AddPathExecutables(results);

            return results
                .Where(x => !string.IsNullOrWhiteSpace(x.Name) && !string.IsNullOrWhiteSpace(x.Path))
                .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(x => x.Name)
                .ToList();
        }

        private void AddStartMenuShortcuts(List<AppEntry> list)
        {
            var paths = new[]
            {
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Windows\Start Menu\Programs"),

                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    @"Microsoft\Windows\Start Menu\Programs")
            };

            foreach (var basePath in paths.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!Directory.Exists(basePath))
                    continue;

                try
                {
                    foreach (var file in Directory.EnumerateFiles(basePath, "*.lnk", SearchOption.AllDirectories))
                    {
                        var name = Path.GetFileNameWithoutExtension(file)?.Trim();
                        if (IsJunk(name))
                            continue;

                        list.Add(new AppEntry
                        {
                            Name = name!,
                            Path = file
                        });
                    }
                }
                catch
                {
                }
            }
        }

        private void AddDesktopShortcuts(List<AppEntry> list)
        {
            var paths = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
            };

            foreach (var basePath in paths.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!Directory.Exists(basePath))
                    continue;

                try
                {
                    foreach (var file in Directory.EnumerateFiles(basePath, "*.lnk", SearchOption.TopDirectoryOnly))
                    {
                        var name = Path.GetFileNameWithoutExtension(file)?.Trim();
                        if (IsJunk(name))
                            continue;

                        list.Add(new AppEntry
                        {
                            Name = name!,
                            Path = file
                        });
                    }
                }
                catch
                {
                }
            }
        }

        private void AddProgramFilesExecutables(List<AppEntry> list)
        {
            var roots = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
            };

            foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                    continue;

                try
                {
                    // 1) exe в самом корне Program Files
                    foreach (var exe in SafeEnumerateFiles(root, "*.exe", SearchOption.TopDirectoryOnly))
                    {
                        AddExe(list, exe);
                    }

                    // 2) exe в папках первого уровня и их подпапках на 1 уровень глубже
                    foreach (var dir in SafeEnumerateDirectories(root))
                    {
                        foreach (var exe in SafeEnumerateFiles(dir, "*.exe", SearchOption.TopDirectoryOnly))
                        {
                            AddExe(list, exe);
                        }

                        foreach (var subDir in SafeEnumerateDirectories(dir))
                        {
                            foreach (var exe in SafeEnumerateFiles(subDir, "*.exe", SearchOption.TopDirectoryOnly))
                            {
                                AddExe(list, exe);
                            }
                        }
                    }
                }
                catch
                {
                }
            }
        }

        private void AddPathExecutables(List<AppEntry> list)
        {
            var pathValue = Environment.GetEnvironmentVariable("PATH");
            if (string.IsNullOrWhiteSpace(pathValue))
                return;

            var directories = pathValue
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase);

            foreach (var dir in directories)
            {
                if (!Directory.Exists(dir))
                    continue;

                try
                {
                    foreach (var exe in Directory.EnumerateFiles(dir, "*.exe", SearchOption.TopDirectoryOnly))
                    {
                        AddExe(list, exe);
                    }
                }
                catch
                {
                }
            }
        }

        private void AddExe(List<AppEntry> list, string exePath)
        {
            var name = Path.GetFileNameWithoutExtension(exePath)?.Trim();
            if (IsJunk(name))
                return;

            list.Add(new AppEntry
            {
                Name = name!,
                Path = exePath
            });
        }

        public List<AppEntry> Search(List<AppEntry> allApps, string query, int maxCount = 12)
        {
            if (string.IsNullOrWhiteSpace(query))
                return allApps.Take(maxCount).ToList();

            query = query.Trim();

            var startsWith = allApps
                .Where(x => x.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.Name);

            var contains = allApps
                .Where(x =>
                    !x.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase) &&
                    x.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase))
                .ThenBy(x => x.Name);

            return startsWith
                .Concat(contains)
                .Take(maxCount)
                .ToList();
        }

        private static IEnumerable<string> SafeEnumerateDirectories(string path)
        {
            try
            {
                return Directory.EnumerateDirectories(path, "*", SearchOption.TopDirectoryOnly);
            }
            catch
            {
                return Array.Empty<string>();
            }
        }

        private static IEnumerable<string> SafeEnumerateFiles(string path, string pattern, SearchOption searchOption)
        {
            try
            {
                return Directory.EnumerateFiles(path, pattern, searchOption);
            }
            catch
            {
                return Array.Empty<string>();
            }
        }

        private static bool IsJunk(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return true;

            string[] junk =
            {
                "uninstall",
                "readme",
                "help",
                "license",
                "website",
                "documentation",
                "release notes",
                "changelog"
            };

            return junk.Any(x => name.Contains(x, StringComparison.OrdinalIgnoreCase));
        }
    }
}