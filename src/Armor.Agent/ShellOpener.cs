namespace Armor.Agent
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using Armor.Core.Diagnostics;

    /// <summary>
    /// Opens web pages in the default browser and folders in the platform's file manager (Explorer, Finder,
    /// or whatever <c>xdg-open</c> picks on Linux).
    /// </summary>
    public static class ShellOpener
    {
        /// <summary>
        /// Open a web page in the default browser. Failures are logged, never thrown.
        /// </summary>
        /// <param name="url">An absolute http or https URL.</param>
        /// <returns>True when the browser was asked to open it.</returns>
        public static bool OpenUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                ArmorLog.Warn("Not opening '" + url + "': only http and https links are opened from the tray.");
                return false;
            }

            return Open(uri.AbsoluteUri);
        }

        /// <summary>
        /// Open a folder in the file manager, creating it first when it does not exist yet (the crash-log
        /// folder, for example, appears only after the first crash). Failures are logged, never thrown.
        /// </summary>
        /// <param name="path">Absolute folder path.</param>
        /// <returns>True when the file manager was asked to open it.</returns>
        public static bool OpenFolder(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
            }
            catch (Exception ex)
            {
                ArmorLog.Warn("Cannot create '" + path + "' to open it: " + ex.Message);
                return false;
            }

            return Open(path);
        }

        private static bool Open(string target)
        {
            try
            {
                ProcessStartInfo info;
                if (OperatingSystem.IsWindows())
                {
                    info = new ProcessStartInfo(target);
                    info.UseShellExecute = true;
                }
                else
                {
                    info = new ProcessStartInfo(OperatingSystem.IsMacOS() ? "open" : "xdg-open");
                    info.ArgumentList.Add(target);
                    info.UseShellExecute = false;
                }

                using (Process.Start(info))
                {
                }

                return true;
            }
            catch (Exception ex)
            {
                ArmorLog.Warn("Cannot open '" + target + "': " + ex.Message);
                return false;
            }
        }
    }
}
