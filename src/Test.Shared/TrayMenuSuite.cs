namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Armor.Agent;
    using Armor.Core;
    using Touchstone.Core;

    /// <summary>
    /// Verifies the tray menu's layout: the version and status lines, the order of the top-level items, the
    /// Back Up Now submenu in each state, the Help submenu's links (Discord included), status shortening, and
    /// the fingerprint that decides when the menu is rebuilt.
    /// </summary>
    public static class TrayMenuSuite
    {
        private const string SuiteId = "TrayMenu";

        /// <summary>
        /// Build the tray menu test suite.
        /// </summary>
        /// <returns>The tray menu suite descriptor.</returns>
        public static TestSuiteDescriptor Build()
        {
            return new TestSuiteDescriptor(
                suiteId: SuiteId,
                displayName: "Tray Menu",
                cases: new List<TestCaseDescriptor>
                {
                    Case("TopLevelOrder", "Top-level items appear in the documented order", () =>
                    {
                        List<TrayMenuEntry> menu = TrayMenuModel.Build(new TrayMenuState { VersionLine = "Armor v9.9.9", Status = "Idle" });
                        string[] expected =
                        {
                            "Armor v9.9.9", "Status: Idle", "-", "About Armor", "Open Armor Console", "Back Up Now", "-",
                            "Help", "-", "Quit Armor"
                        };
                        string[] actual = menu.Select(e => e.Kind == TrayMenuEntryKind.Separator ? "-" : e.Header).ToArray();
                        Check.True(expected.SequenceEqual(actual), "menu was: " + String.Join(" | ", actual));
                    }),

                    Case("HeaderLinesDisabled", "Version and status lines are disabled; the status line is marked", () =>
                    {
                        List<TrayMenuEntry> menu = TrayMenuModel.Build(new TrayMenuState());
                        Check.False(menu[0].IsEnabled, "version line enabled");
                        Check.False(menu[1].IsEnabled, "status line enabled");
                        Check.True(menu[1].IsStatus, "second line is not the status line");
                        Check.True(menu.Count(e => e.IsStatus) == 1, "more than one status line");
                    }),

                    Case("ItemCommands", "Top-level items run the right commands", () =>
                    {
                        List<TrayMenuEntry> menu = TrayMenuModel.Build(new TrayMenuState());
                        Check.True(Find(menu, "About Armor").Command == TrayCommand.ShowAbout, "About");
                        Check.True(Find(menu, "Open Armor Console").Command == TrayCommand.OpenConsole, "Open Armor Console");
                        Check.True(Find(menu, "Quit Armor").Command == TrayCommand.Quit, "Quit");
                    }),

                    Case("PoliciesLoading", "Back Up Now says it is loading before the agent is ready", () =>
                    {
                        TrayMenuEntry backup = Find(TrayMenuModel.Build(new TrayMenuState()), "Back Up Now");
                        Check.True(backup.Kind == TrayMenuEntryKind.Submenu, "not a submenu");
                        Check.True(backup.Children.Count == 1 && !backup.Children[0].IsEnabled && backup.Children[0].Header == "Loading policies…", "loading label missing");
                    }),

                    Case("PoliciesEmpty", "Back Up Now says no policies are configured when the list is empty", () =>
                    {
                        TrayMenuEntry backup = Find(TrayMenuModel.Build(new TrayMenuState { PoliciesLoaded = true }), "Back Up Now");
                        Check.True(backup.Children.Count == 1 && !backup.Children[0].IsEnabled && backup.Children[0].Header == "No policies configured", "empty label missing");
                    }),

                    Case("PoliciesListed", "Back Up Now lists each policy, which backs up that policy", () =>
                    {
                        TrayMenuState state = new TrayMenuState
                        {
                            PoliciesLoaded = true,
                            Policies = new List<TrayPolicy> { new TrayPolicy("pol_a", "Documents"), new TrayPolicy("pol_b", "Photos") }
                        };
                        TrayMenuEntry backup = Find(TrayMenuModel.Build(state), "Back Up Now");
                        Check.True(backup.Children.Count == 2, "expected two policies");
                        Check.True(backup.Children[0].Header == "Documents" && backup.Children[0].Command == TrayCommand.BackUpPolicy && backup.Children[0].Argument == "pol_a", "first policy");
                        Check.True(backup.Children[1].Header == "Photos" && backup.Children[1].Argument == "pol_b", "second policy");
                    }),

                    Case("HelpLinks", "Help links to GitHub, Getting Started, the changelog, issues and Discord", () =>
                    {
                        TrayMenuEntry help = Find(TrayMenuModel.Build(new TrayMenuState()), "Help");
                        Check.True(help.Kind == TrayMenuEntryKind.Submenu, "Help is not a submenu");
                        AssertLink(help, "Armor on GitHub", Constants.RepositoryUrl);
                        AssertLink(help, "Getting Started", Constants.GettingStartedUrl);
                        AssertLink(help, "Changelog", Constants.ChangelogUrl);
                        AssertLink(help, "Report an Issue", Constants.IssuesUrl);
                        AssertLink(help, "Join the Discord Server", "https://discord.gg/tRAN8HgvK5");
                        foreach (TrayMenuEntry entry in help.Children.Where(e => e.Command == TrayCommand.OpenUrl))
                            Check.True(entry.Argument.StartsWith("https://", StringComparison.Ordinal), entry.Header + " is not https");
                    }),

                    Case("HelpFolders", "Help opens the data, log and crash-log folders", () =>
                    {
                        TrayMenuEntry help = Find(TrayMenuModel.Build(new TrayMenuState()), "Help");
                        Check.True(Find(help.Children, "Open Data Folder").Command == TrayCommand.OpenDataFolder, "data folder");
                        Check.True(Find(help.Children, "Open Logs").Command == TrayCommand.OpenLogs, "logs");
                        Check.True(Find(help.Children, "Open Crash Logs").Command == TrayCommand.OpenCrashLogs, "crash logs");
                    }),

                    Case("StatusShortened", "A long status is shortened to one line with an ellipsis", () =>
                    {
                        string status = "Error: " + new string('x', 200) + "\nsecond line";
                        string line = TrayMenuModel.StatusLine(status);
                        Check.True(line.Length <= "Status: ".Length + TrayMenuModel.MaxStatusLength, "too long: " + line.Length);
                        Check.True(line.EndsWith("…", StringComparison.Ordinal), "no ellipsis");
                        Check.False(line.Contains('\n'), "contains a newline");
                        Check.True(TrayMenuModel.StatusLine("Idle") == "Status: Idle", "short status changed");
                        Check.True(TrayMenuModel.StatusLine("  ") == "Status: Starting", "blank status");
                    }),

                    Case("ToolTipFullStatus", "The tooltip carries the status, within the Windows length limit", () =>
                    {
                        Check.True(TrayMenuModel.ToolTip("Idle") == "Armor — Idle", "short tooltip: " + TrayMenuModel.ToolTip("Idle"));
                        string longStatus = new string('y', 300);
                        Check.True(TrayMenuModel.ToolTip(longStatus).Length <= 127, "tooltip too long");
                        Check.True(TrayMenuModel.ToolTip(null) == "Armor", "empty tooltip");
                    }),

                    Case("FingerprintIgnoresStatus", "The fingerprint ignores the status text but sees policy changes", () =>
                    {
                        TrayMenuState a = new TrayMenuState { Status = "Idle", PoliciesLoaded = true, Policies = new List<TrayPolicy> { new TrayPolicy("pol_a", "Docs") } };
                        TrayMenuState b = new TrayMenuState { Status = "Ran 2 backup(s)", PoliciesLoaded = true, Policies = new List<TrayPolicy> { new TrayPolicy("pol_a", "Docs") } };
                        TrayMenuState c = new TrayMenuState { Status = "Idle", PoliciesLoaded = true, Policies = new List<TrayPolicy> { new TrayPolicy("pol_a", "Documents") } };
                        string fa = TrayMenuModel.Fingerprint(TrayMenuModel.Build(a));
                        Check.True(fa == TrayMenuModel.Fingerprint(TrayMenuModel.Build(b)), "status change altered the fingerprint");
                        Check.False(fa == TrayMenuModel.Fingerprint(TrayMenuModel.Build(c)), "policy rename did not alter the fingerprint");
                    })
                });
        }

        private static TestCaseDescriptor Case(string caseId, string displayName, Action body)
        {
            return new TestCaseDescriptor(
                suiteId: SuiteId,
                caseId: caseId,
                displayName: displayName,
                executeAsync: _ =>
                {
                    body();
                    return Task.CompletedTask;
                });
        }

        private static TrayMenuEntry Find(IEnumerable<TrayMenuEntry> entries, string header)
        {
            TrayMenuEntry? entry = entries.FirstOrDefault(e => e.Header == header);
            if (entry == null)
                throw new InvalidOperationException("Assertion failed: no menu entry '" + header + "'");
            return entry;
        }

        private static void AssertLink(TrayMenuEntry menu, string header, string url)
        {
            TrayMenuEntry entry = Find(menu.Children, header);
            Check.True(entry.Command == TrayCommand.OpenUrl, header + " does not open a URL");
            Check.True(entry.Argument == url, header + " opens " + entry.Argument + ", expected " + url);
        }
    }
}
