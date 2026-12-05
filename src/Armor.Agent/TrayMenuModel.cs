namespace Armor.Agent
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using Armor.Core;

    /// <summary>
    /// What a tray menu item does when clicked.
    /// </summary>
    public enum TrayCommand
    {
        /// <summary>Nothing (labels, separators, submenus).</summary>
        None,
        /// <summary>Show the About window.</summary>
        ShowAbout,
        /// <summary>Open the Armor console in a terminal.</summary>
        OpenConsole,
        /// <summary>Start an interactive backup of one policy. Argument: policy id.</summary>
        BackUpPolicy,
        /// <summary>Open a web page. Argument: URL.</summary>
        OpenUrl,
        /// <summary>Open the Armor data folder (<c>~/.armor</c>).</summary>
        OpenDataFolder,
        /// <summary>Open the log folder.</summary>
        OpenLogs,
        /// <summary>Open the crash log folder.</summary>
        OpenCrashLogs,
        /// <summary>Quit Armor.</summary>
        Quit
    }

    /// <summary>
    /// Kind of tray menu entry.
    /// </summary>
    public enum TrayMenuEntryKind
    {
        /// <summary>Clickable item, or a disabled label.</summary>
        Item,
        /// <summary>Separator line.</summary>
        Separator,
        /// <summary>Submenu.</summary>
        Submenu
    }

    /// <summary>
    /// One tray menu entry, independent of the UI toolkit so the menu's contents can be tested.
    /// </summary>
    public sealed class TrayMenuEntry
    {
        #region Public-Members

        /// <summary>Entry kind.</summary>
        public TrayMenuEntryKind Kind { get; private set; } = TrayMenuEntryKind.Item;

        /// <summary>Displayed text. Never null.</summary>
        public string Header { get; private set; } = String.Empty;

        /// <summary>Command run when clicked.</summary>
        public TrayCommand Command { get; private set; } = TrayCommand.None;

        /// <summary>Command argument (policy id or URL). Never null.</summary>
        public string Argument { get; private set; } = String.Empty;

        /// <summary>Whether the entry can be clicked.</summary>
        public bool IsEnabled { get; private set; } = true;

        /// <summary>
        /// Whether this is the live status line. Its text changes often, so the tray updates it in place
        /// instead of rebuilding the menu, and <see cref="TrayMenuModel.Fingerprint"/> ignores it.
        /// </summary>
        public bool IsStatus { get; private set; } = false;

        /// <summary>Submenu entries.</summary>
        public List<TrayMenuEntry> Children { get; } = new List<TrayMenuEntry>();

        #endregion

        #region Public-Methods

        /// <summary>Create a clickable item.</summary>
        /// <param name="header">Text.</param>
        /// <param name="command">Command.</param>
        /// <param name="argument">Command argument.</param>
        /// <returns>Entry.</returns>
        public static TrayMenuEntry Item(string header, TrayCommand command, string argument = "")
        {
            return new TrayMenuEntry { Header = header, Command = command, Argument = argument ?? String.Empty };
        }

        /// <summary>Create a disabled label.</summary>
        /// <param name="header">Text.</param>
        /// <returns>Entry.</returns>
        public static TrayMenuEntry Label(string header)
        {
            return new TrayMenuEntry { Header = header, IsEnabled = false };
        }

        /// <summary>Create the disabled status line.</summary>
        /// <param name="header">Text.</param>
        /// <returns>Entry.</returns>
        public static TrayMenuEntry Status(string header)
        {
            return new TrayMenuEntry { Header = header, IsEnabled = false, IsStatus = true };
        }

        /// <summary>Create a separator.</summary>
        /// <returns>Entry.</returns>
        public static TrayMenuEntry Separator()
        {
            return new TrayMenuEntry { Kind = TrayMenuEntryKind.Separator };
        }

        /// <summary>Create a submenu.</summary>
        /// <param name="header">Text.</param>
        /// <param name="children">Entries.</param>
        /// <returns>Entry.</returns>
        public static TrayMenuEntry Submenu(string header, IEnumerable<TrayMenuEntry> children)
        {
            TrayMenuEntry entry = new TrayMenuEntry { Kind = TrayMenuEntryKind.Submenu, Header = header };
            entry.Children.AddRange(children);
            return entry;
        }

        #endregion
    }

    /// <summary>A backup policy as the tray sees it.</summary>
    /// <param name="Id">Policy id.</param>
    /// <param name="Name">Policy name.</param>
    public sealed record TrayPolicy(string Id, string Name);

    /// <summary>
    /// Everything the tray menu is built from.
    /// </summary>
    public sealed class TrayMenuState
    {
        /// <summary>First, disabled line, such as "Armor v0.5.0".</summary>
        public string VersionLine { get; set; } = AgentVersion.ProductName;

        /// <summary>The agent's current status, unshortened, such as "Idle".</summary>
        public string Status { get; set; } = "Starting";

        /// <summary>Whether the policy list has been loaded yet.</summary>
        public bool PoliciesLoaded { get; set; } = false;

        /// <summary>Backup policies in list order.</summary>
        public List<TrayPolicy> Policies { get; set; } = new List<TrayPolicy>();
    }

    /// <summary>
    /// Builds the tray menu's entries from a <see cref="TrayMenuState"/>: the version and status lines,
    /// About, the console and Back Up Now, a Help submenu (project links, Discord, and the data, log and
    /// crash-log folders), and Quit.
    /// </summary>
    public static class TrayMenuModel
    {
        #region Public-Members

        /// <summary>
        /// Longest status line shown in the menu, in characters, before it is shortened with an ellipsis.
        /// The full text is in the tray icon's tooltip.
        /// </summary>
        public const int MaxStatusLength = 50;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Build the tray menu.
        /// </summary>
        /// <param name="state">Current state.</param>
        /// <returns>Top-level entries.</returns>
        public static List<TrayMenuEntry> Build(TrayMenuState state)
        {
            ArgumentNullException.ThrowIfNull(state);

            List<TrayMenuEntry> menu = new List<TrayMenuEntry>();
            menu.Add(TrayMenuEntry.Label(state.VersionLine));
            menu.Add(TrayMenuEntry.Status(StatusLine(state.Status)));
            menu.Add(TrayMenuEntry.Separator());

            menu.Add(TrayMenuEntry.Item("About Armor", TrayCommand.ShowAbout));
            menu.Add(TrayMenuEntry.Item("Open Armor Console", TrayCommand.OpenConsole));
            menu.Add(TrayMenuEntry.Submenu("Back Up Now", BuildPolicyEntries(state)));
            menu.Add(TrayMenuEntry.Separator());

            menu.Add(TrayMenuEntry.Submenu("Help", new[]
            {
                TrayMenuEntry.Item("Armor on GitHub", TrayCommand.OpenUrl, Constants.RepositoryUrl),
                TrayMenuEntry.Item("Getting Started", TrayCommand.OpenUrl, Constants.GettingStartedUrl),
                TrayMenuEntry.Item("Changelog", TrayCommand.OpenUrl, Constants.ChangelogUrl),
                TrayMenuEntry.Item("Report an Issue", TrayCommand.OpenUrl, Constants.IssuesUrl),
                TrayMenuEntry.Item("Join the Discord Server", TrayCommand.OpenUrl, Constants.DiscordUrl),
                TrayMenuEntry.Separator(),
                TrayMenuEntry.Item("Open Data Folder", TrayCommand.OpenDataFolder),
                TrayMenuEntry.Item("Open Logs", TrayCommand.OpenLogs),
                TrayMenuEntry.Item("Open Crash Logs", TrayCommand.OpenCrashLogs)
            }));
            menu.Add(TrayMenuEntry.Separator());
            menu.Add(TrayMenuEntry.Item("Quit Armor", TrayCommand.Quit));
            return menu;
        }

        /// <summary>
        /// The menu's status line: "Status: " and the status on one line, shortened with an ellipsis past
        /// <see cref="MaxStatusLength"/> characters.
        /// </summary>
        /// <param name="status">Status, or null.</param>
        /// <returns>Status line. Never null.</returns>
        public static string StatusLine(string? status)
        {
            string text = OneLine(status);
            if (text.Length == 0)
                text = "Starting";
            if (text.Length > MaxStatusLength)
                text = text.Substring(0, MaxStatusLength - 1).TrimEnd() + "…";
            return "Status: " + text;
        }

        /// <summary>
        /// The tray icon's tooltip: the product name and the full status. Windows caps tooltips at 127
        /// characters, so longer text is shortened.
        /// </summary>
        /// <param name="status">Status, or null.</param>
        /// <returns>Tooltip. Never null.</returns>
        public static string ToolTip(string? status)
        {
            string text = OneLine(status);
            string tip = text.Length == 0 ? AgentVersion.ProductName : AgentVersion.ProductName + " — " + text;
            if (tip.Length > 127)
                tip = tip.Substring(0, 126).TrimEnd() + "…";
            return tip;
        }

        /// <summary>
        /// A string that changes whenever the built menu would look or act differently, apart from the
        /// status line's text (which the tray updates in place).
        /// </summary>
        /// <param name="entries">Entries.</param>
        /// <returns>Fingerprint.</returns>
        public static string Fingerprint(IEnumerable<TrayMenuEntry> entries)
        {
            ArgumentNullException.ThrowIfNull(entries);
            StringBuilder builder = new StringBuilder();
            AppendFingerprint(builder, entries);
            return builder.ToString();
        }

        #endregion

        #region Private-Methods

        private static List<TrayMenuEntry> BuildPolicyEntries(TrayMenuState state)
        {
            if (!state.PoliciesLoaded)
                return new List<TrayMenuEntry> { TrayMenuEntry.Label("Loading policies…") };
            if (state.Policies.Count == 0)
                return new List<TrayMenuEntry> { TrayMenuEntry.Label("No policies configured") };

            List<TrayMenuEntry> entries = new List<TrayMenuEntry>();
            foreach (TrayPolicy policy in state.Policies)
                entries.Add(TrayMenuEntry.Item(policy.Name, TrayCommand.BackUpPolicy, policy.Id));
            return entries;
        }

        private static string OneLine(string? text)
        {
            if (String.IsNullOrWhiteSpace(text))
                return String.Empty;
            StringBuilder builder = new StringBuilder(text.Length);
            bool space = false;
            foreach (char c in text.Trim())
            {
                if (Char.IsWhiteSpace(c))
                {
                    space = true;
                    continue;
                }

                if (space && builder.Length > 0)
                    builder.Append(' ');
                space = false;
                builder.Append(c);
            }

            return builder.ToString();
        }

        private static void AppendFingerprint(StringBuilder builder, IEnumerable<TrayMenuEntry> entries)
        {
            foreach (TrayMenuEntry entry in entries)
            {
                builder.Append((int)entry.Kind).Append('\u001f')
                    .Append(entry.IsStatus ? "<status>" : entry.Header).Append('\u001f')
                    .Append((int)entry.Command).Append('\u001f')
                    .Append(entry.Argument).Append('\u001f')
                    .Append(entry.IsEnabled ? '1' : '0');
                if (entry.Children.Count > 0)
                {
                    builder.Append('{');
                    AppendFingerprint(builder, entry.Children);
                    builder.Append('}');
                }

                builder.Append('\u001e');
            }
        }

        #endregion
    }
}
