namespace Armor.Agent
{
    using System;
    using System.Reflection;

    /// <summary>
    /// The running agent's version as the tray menu and the About window show it. Thread safe: every member
    /// is a pure function of the executing assembly.
    /// </summary>
    public static class AgentVersion
    {
        /// <summary>The product name at the start of the tray's version line.</summary>
        public const string ProductName = "Armor";

        /// <summary>
        /// The release version, for example <c>0.5.0</c>: the assembly's informational version without its
        /// source-link build metadata ("+&lt;commit&gt;"), falling back to the assembly version.
        /// </summary>
        /// <returns>The version, or an empty string when none can be read. Never null.</returns>
        public static string Version()
        {
            try
            {
                Assembly assembly = typeof(AgentVersion).Assembly;
                string? version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
                if (String.IsNullOrWhiteSpace(version))
                    version = assembly.GetName().Version?.ToString(3);
                if (String.IsNullOrWhiteSpace(version))
                    return String.Empty;

                int plus = version!.IndexOf('+');
                return (plus > 0 ? version.Substring(0, plus) : version).Trim();
            }
            catch (Exception)
            {
                return String.Empty;
            }
        }

        /// <summary>
        /// The tray menu's first, disabled line: the product name and the running version, for example
        /// <c>Armor v0.5.0</c>.
        /// </summary>
        /// <returns>The version line. Never null.</returns>
        public static string VersionLine()
        {
            string version = Version();
            return version.Length == 0 ? ProductName : ProductName + " v" + version;
        }
    }
}
