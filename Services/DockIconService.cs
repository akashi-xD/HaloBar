using HaloBar.Models;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace HaloBar.Services
{
    public static class DockIconService
    {
        public static string GetOrCreateIconPath(PinnedAppEntry app)
        {
            try
            {
                string? sourcePath = ResolveExecutablePath(app.Path);
                if (string.IsNullOrWhiteSpace(sourcePath))
                    return "";

                if (!File.Exists(sourcePath))
                    return "";

                string iconCacheDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "HaloBar",
                    "DockIcons");

                Directory.CreateDirectory(iconCacheDir);

                string safeName = MakeSafeFileName(
                    string.IsNullOrWhiteSpace(app.ProcessName) ? app.Name : app.ProcessName);

                string pngPath = Path.Combine(iconCacheDir, $"{safeName}.png");

                if (File.Exists(pngPath))
                    return pngPath;

                using Icon? icon = Icon.ExtractAssociatedIcon(sourcePath);
                if (icon is null)
                    return "";

                using Bitmap bitmap = icon.ToBitmap();
                bitmap.Save(pngPath, ImageFormat.Png);

                return pngPath;
            }
            catch
            {
                return "";
            }
        }

        private static string? ResolveExecutablePath(string appPath)
        {
            if (string.IsNullOrWhiteSpace(appPath))
                return null;

            if (appPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                return null;

            if (Path.IsPathRooted(appPath))
                return appPath;

            string windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string system32 = Path.Combine(windowsDir, "System32", appPath);
            if (File.Exists(system32))
                return system32;

            return appPath;
        }

        private static string MakeSafeFileName(string value)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                value = value.Replace(c, '_');
            }

            return value.Replace(' ', '_');
        }
    }
}