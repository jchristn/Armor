namespace Armor.Agent
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Reflection;
    using System.Threading.Tasks;
    using Armor.Core.Configuration;
    using Armor.Core.Models;
    using Avalonia;
    using Avalonia.Controls;
    using Avalonia.Controls.ApplicationLifetimes;
    using Avalonia.Themes.Fluent;
    using Avalonia.Threading;

    /// <summary>
    /// The Avalonia application for the Armor agent. It builds the tray icon and its menu (laid out by
    /// <see cref="TrayMenuModel"/>: the version and status lines, About, Open Armor Console, Back Up Now, Help,
    /// Quit) and starts the background agent host that runs scheduled backups.
    /// </summary>
    public sealed class App : Application
    {
        private readonly ArmorPaths _Paths = new ArmorPaths();
        private readonly NativeMenu _Menu = new NativeMenu();
        private AgentHost? _Host;
        private TrayIcon? _Tray;
        private NativeMenuItem? _StatusItem;
        private string _Fingerprint = String.Empty;

        // Read and written on the UI thread only.
        private string _Status = "Starting";
        private bool _PoliciesLoaded = false;
        private List<TrayPolicy> _Policies = new List<TrayPolicy>();

        /// <summary>
        /// Initialize application-level styles.
        /// </summary>
        public override void Initialize()
        {
            Styles.Add(new FluentTheme());
        }

        /// <summary>
        /// Complete framework initialization: build the tray and start the agent host.
        /// </summary>
        public override void OnFrameworkInitializationCompleted()
        {
            BuildTray();

            _Host = new AgentHost();
            _Host.StatusChanged += OnStatusChanged;
            _Host.Start();

            base.OnFrameworkInitializationCompleted();
        }

        private void BuildTray()
        {
            RefreshMenu();

            _Tray = new TrayIcon();
            _Tray.ToolTipText = TrayMenuModel.ToolTip(_Status);
            _Tray.Icon = LoadIcon();
            _Tray.Menu = _Menu;

            // macOS menu-bar icons are template images, like the Mux and Armada trays: the system draws the
            // glyph from its alpha alone, in the menu bar's own color, so it follows light and dark mode. The
            // logo's white ring and padlock are transparent, so the template reads as the shield outline with
            // the padlock cut out of its face.
            if (OperatingSystem.IsMacOS())
                MacOSProperties.SetIsTemplateIcon(_Tray, true);
            _Tray.IsVisible = true;

            // Avalonia 12 only creates the native tray icon once it is attached to the application; a TrayIcon
            // that is merely constructed stays invisible on every platform.
            TrayIcon.SetIcons(this, new TrayIcons { _Tray });
        }

        /// <summary>
        /// Bring the menu up to date. The menu is rebuilt in place only when its layout changed (a policy was
        /// added, renamed or removed), so an open menu is not disturbed on every status change; otherwise only
        /// the status line's text is updated. Call on the UI thread.
        /// </summary>
        private void RefreshMenu()
        {
            TrayMenuState state = new TrayMenuState
            {
                VersionLine = AgentVersion.VersionLine(),
                Status = _Status,
                PoliciesLoaded = _PoliciesLoaded,
                Policies = _Policies
            };
            List<TrayMenuEntry> entries = TrayMenuModel.Build(state);
            string fingerprint = TrayMenuModel.Fingerprint(entries);

            if (fingerprint != _Fingerprint || _StatusItem == null)
            {
                _Fingerprint = fingerprint;
                _StatusItem = null;
                _Menu.Items.Clear();
                AddEntries(_Menu, entries);
            }
            else
            {
                foreach (TrayMenuEntry entry in entries)
                {
                    if (entry.IsStatus && _StatusItem.Header != entry.Header)
                        _StatusItem.Header = entry.Header;
                }
            }

            if (_Tray != null)
                _Tray.ToolTipText = TrayMenuModel.ToolTip(_Status);
        }

        private void AddEntries(NativeMenu menu, IEnumerable<TrayMenuEntry> entries)
        {
            foreach (TrayMenuEntry entry in entries)
            {
                if (entry.Kind == TrayMenuEntryKind.Separator)
                {
                    menu.Items.Add(new NativeMenuItemSeparator());
                    continue;
                }

                NativeMenuItem item = new NativeMenuItem(entry.Header);
                item.IsEnabled = entry.IsEnabled;
                if (entry.Kind == TrayMenuEntryKind.Submenu)
                {
                    NativeMenu submenu = new NativeMenu();
                    AddEntries(submenu, entry.Children);
                    item.Menu = submenu;
                }
                else if (entry.Command != TrayCommand.None)
                {
                    TrayCommand command = entry.Command;
                    string argument = entry.Argument;
                    item.Click += (sender, args) => Execute(command, argument);
                }

                if (entry.IsStatus)
                    _StatusItem = item;
                menu.Items.Add(item);
            }
        }

        private void Execute(TrayCommand command, string argument)
        {
            switch (command)
            {
                case TrayCommand.ShowAbout:
                    ShowAbout();
                    break;
                case TrayCommand.OpenConsole:
                    _Host?.LaunchTui();
                    break;
                case TrayCommand.BackUpPolicy:
                    _Host?.RunPolicyBackup(argument);
                    break;
                case TrayCommand.OpenUrl:
                    ShellOpener.OpenUrl(argument);
                    break;
                case TrayCommand.OpenDataFolder:
                    ShellOpener.OpenFolder(_Paths.RootDirectory);
                    break;
                case TrayCommand.OpenLogs:
                    ShellOpener.OpenFolder(_Paths.LogDirectory);
                    break;
                case TrayCommand.OpenCrashLogs:
                    ShellOpener.OpenFolder(_Paths.CrashLogDirectory);
                    break;
                case TrayCommand.Quit:
                    Quit();
                    break;
            }
        }

        private static WindowIcon? LoadIcon()
        {
            try
            {
                // The .ico is the logo cropped to the shield, so it fills the tray slot. It carries frames from
                // 16px to 256px: Windows picks the small ones, and the macOS menu bar (which scales to its own
                // height on Retina) and Linux trays decode the largest, so the icon stays sharp everywhere.
                Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Armor.Agent.logo.ico");
                if (stream == null)
                    return null;
                using (stream)
                {
                    return new WindowIcon(stream);
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void OnStatusChanged(string status)
        {
            Dispatcher.UIThread.Post(() =>
            {
                _Status = status;
                RefreshMenu();
            });

            // A status change means the context is up and a tick just ran — a cheap, natural moment to keep
            // the "Back Up Now" policy list current (the menu is rebuilt only when the list changed).
            _ = RefreshPoliciesAsync();
        }

        private async Task RefreshPoliciesAsync()
        {
            AgentHost? host = _Host;
            if (host == null || !host.IsReady)
                return;

            IReadOnlyList<Policy> policies = await host.ListPoliciesAsync().ConfigureAwait(false);
            List<TrayPolicy> trayPolicies = new List<TrayPolicy>();
            foreach (Policy policy in policies)
                trayPolicies.Add(new TrayPolicy(policy.Id, policy.Name));

            Dispatcher.UIThread.Post(() =>
            {
                _Policies = trayPolicies;
                _PoliciesLoaded = true;
                RefreshMenu();
            });
        }

        private static void ShowAbout()
        {
            // With no Dock tile on macOS the agent is never the active app, so a new window would open behind
            // whatever is focused; activate it explicitly.
            AboutWindow window = new AboutWindow();
            window.Show();
            window.Activate();
        }

        private void Quit()
        {
            _Host?.Stop();
            if (_Tray != null)
                _Tray.IsVisible = false;

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                desktop.Shutdown();
        }
    }
}
