# Changelog

All notable changes to Armor are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project aims to
adhere to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.5.0] - 2026-11-19

First release with downloadable installers on
[GitHub Releases](https://github.com/jchristn/Armor/releases) for Windows, macOS, and Linux.

### Added
- **Installers on GitHub Releases.** Each `v*` tag builds a Windows setup `.exe` (x64, ARM64), a macOS
  `.pkg` and `.dmg` (Apple Silicon, Intel), and Linux `.deb`, `.rpm`, and AppImage packages (x64, ARM64),
  and publishes them with a `SHA256SUMS` file. The builds are not code-signed yet, so each OS asks you to
  approve the first launch; see [`INSTALL.md`](INSTALL.md). The release process is documented in
  [`RELEASING_INSTALLERS.md`](RELEASING_INSTALLERS.md).
- **Stall watchdog for scheduled backups.** A scheduled backup that makes no progress (no storage call
  completing, no scan batch, no file finishing) for `BackupStallMinutes` (default 30, or
  `ARMOR_BACKUP_STALL_MINUTES`) is canceled — or abandoned if it cannot be canceled — and backed off as a
  failure, so one hung run can no longer stop every other schedule.

### Changed
- **Reorganized tray menu with a Help submenu.** The menu now reads: the version, the agent's status
  (shortened to one line; the full text is in the icon's tooltip), **About Armor**, **Open Armor
  Console** (was *Open*), **Back Up Now**, **Help**, and **Quit Armor** (was *Exit*). **Help** links to the
  GitHub project, Getting Started, the changelog, Report an Issue, and the
  [Armor Discord server](https://discord.gg/tRAN8HgvK5), and opens the data folder (`~/.armor`), the
  logs, and the crash logs. *Back Up Now* says *Loading policies…* until the agent is ready instead of
  briefly claiming that no policies are configured.
- **Clearer steps past macOS's "Armor Not Opened" prompt.** The release notes now open with the exact
  dialog text and how to get past it (and the same for Windows SmartScreen), and the unsigned `.dmg`
  includes an *If Armor won't open.txt* note beside the app.
- **New logo.** A shield-and-padlock logo replaces the old one everywhere: the tray and menu-bar icon
  (a template image on macOS, so it takes the menu bar's own color in light and dark mode),
  the About window, the macOS app and installer icons, the Windows executables and setup program, the
  Linux menu entry, and the README. `assets/logo.ico` (16–256 px, cropped to the shield) is generated
  from `assets/logo.png`.
- **The GitHub link is clickable** in the About window and on the console's help screen (F1), as it
  already was on the startup splash.
- **The tray menu shows the running version.** Its first line is a disabled *Armor v0.5.0*, like the
  Mux and Armada trays, and the About window shows the same version (`0.5.0` rather than `0.5.0.0`).
- **Linux packages start the agent with your desktop session.** The `.deb` and `.rpm` install an
  `/etc/xdg/autostart` entry and an application-menu entry instead of a root systemd service, so the tray
  agent runs as you, with your display and your `~/.armor`. They also declare the ICU, X11, and
  fontconfig libraries the agent needs.
- **The macOS app is ad-hoc signed and has its icon.** An unsigned build now gets the normal
  "unidentified developer" prompt you can approve instead of being reported as damaged. The `.dmg`
  includes an Applications shortcut, and quitting the agent from the menu bar no longer makes the
  `.pkg`'s LaunchAgent restart it.
- macOS install, reinstall, run, and update scripts now install a self-contained
  `Armor.app` in `~/Applications`; login startup uses the installed app.
- **The TUI startup splash closes itself after 3 seconds.** Pressing any key still dismisses it
  immediately; `--no-splash` still skips it.

### Fixed
- **The scheduler no longer stops firing after some backups fail.** Anything one schedule throws (a key
  that fails to unlock, a busy database, a bad cron expression, an I/O timeout) is now that schedule's
  backed-off failure instead of aborting the tick and starving the schedules after it. An unrequested
  cancellation (for example an HTTP timeout) no longer ends the agent's scheduler loop for good, and a
  failure in startup maintenance no longer keeps the scheduler from starting.
- **A successful scheduled run is not repeated when recording it fails.** If the schedule's last/next run
  cannot be saved (the database is briefly busy), it is applied from memory and saved on a later tick.
- **Named pipes and device files no longer hang a backup.** Files reporting zero size (FIFOs, sockets,
  devices, and links to them) are recorded as empty without being opened; opening a FIFO used to block
  forever.

## [0.4.0] - 2026-10-03

Observability, tray-started backups, scheduler backoff, and dependency updates.

### Added
- **Observability: metrics, traces, and logs for Grafana.** The engine now emits through a .NET
  `Meter` and `ActivitySource` named `Armor`: backup jobs and every pipeline stage (prepare, open, header,
  baseline, scan, process, manifest, finalize, retention) with per-stage latency histograms; the per-file
  and per-chunk work inside the copy stage (queued, read, hash, frame, dedupe check, upload, commit);
  files, bytes, chunk deduplication, worker and queue saturation; restores, verification (missing and
  corrupt chunks), retention, the scheduler's per-schedule decisions and liveness, key operations,
  disaster recovery, every storage-target call (count, latency, bytes, and a client span, by target type
  and operation), errors by component and type, a last-successful-backup timestamp, and build and safe
  configuration gauges. One trace covers a scheduled tick from the scheduler down to each storage call.
  A new `Armor.Telemetry` host (built on the Radiant 0.1.2 package) is started by the agent and the TUI;
  set `Telemetry.Enabled` in `armor.json` (or `ARMOR_TELEMETRY_ENABLED=true`) to export over OTLP, with
  an optional in-process Prometheus endpoint and Loki, plus .NET runtime metrics and trace-correlated
  logs. Export is off by default. `docker/compose.yaml` brings up a pinned OpenTelemetry Collector,
  Prometheus (with recommended alert rules), Tempo, Loki, and Grafana with six provisioned dashboards in
  an **Armor** folder. See [`TELEMETRY.md`](TELEMETRY.md).
- **Docker Desktop's macOS container is a global exclude.** `~/Library/Containers/com.docker.docker`
  (the Docker VM's disk image and state) joins the built-in global exclude list. Scanning it is slow,
  backs up a constantly changing multi-gigabyte image, and can stall Docker's startup when Docker is
  launched mid-scan. Existing global lists gain the rule automatically on upgrade.
- **Backup targets show a URL-style location.** The **Location** column in the Backup targets list (and
  the Recover chooser) now shows a scheme-prefixed address for every target type — `s3://bucket`,
  `azure://container`, `google://bucket`, `smb://host/share`, `nfs://host/export`, or the plain path for
  a local disk — instead of only a path for disk targets and a dash for everything else. A configured
  repository-root prefix is appended as a path segment.
- **Start a backup from the tray.** The agent's system-tray menu gains a **Back up now** submenu
  listing your policies; picking one runs that policy's backup immediately in the agent — no need to
  open the app. The run uses the policy's cached password (a policy whose password is not cached says
  so and points you to the app), appears in the TUI's in-progress window if it is open, and reports
  its result as a desktop notification. The policy list refreshes as policies change.
- **Backup completion is announced — exactly once.** When a backup you run from the TUI finishes or
  fails, the TUI pops a modal with the same run statistics already written to the activity log — total
  runtime, files and bytes backed up, files skipped, and throughput on success, or the error on
  failure. Scheduled backups run by the tray agent (which has no on-screen modal) instead raise a
  single native desktop notification across operating systems — a Windows tray balloon, a macOS
  notification, or Linux `notify-send`. Each run produces one announcement in one place: a modal for
  interactive runs, a desktop notification for scheduled ones.
- **Scheduled backups appear in the in-progress window.** A backup the background agent starts on a
  schedule now shows up in **Backups & restores in progress** in the TUI (discovered by polling the
  shared database), with an indeterminate "Scheduled run in progress" line — the engine records a
  job's file counts only at start and finish, so an agent run has no live per-file bar. When such a
  run finishes, the TUI logs its completion statistics to the activity log — runtime, files, data
  stored, deduplication, and throughput — so an agent-started run is no longer silent in the app (it
  previously just vanished from the in-progress window). Aggregate statistics (the <kbd>s</kbd> view)
  already counted agent runs. Starting a policy manually while the agent is already running it no
  longer pops a "backup failed / run lock is held" error; it explains that the run is already in
  progress and points at the in-progress window.
- **The activity log is now focusable.** Press <kbd>Tab</kbd> to move focus into the **Activity log**:
  <kbd>↑</kbd>/<kbd>↓</kbd> and <kbd>PgUp</kbd>/<kbd>PgDn</kbd> scroll (new lines auto-follow only while
  you are at the bottom), <kbd>Home</kbd>/<kbd>End</kbd> jump to the oldest/newest line, <kbd>c</kbd>
  copies the whole log to the system clipboard, and <kbd>x</kbd> (or <kbd>Delete</kbd>) clears it. The
  log is still mirrored to `~/.armor/logs/armor.log.<date>` on disk.

### Changed
- **Dependency updates.** `Blobject.*` storage providers 6.0.0 → 6.1.0, `SyslogLogging` 2.2.2 → 2.3.1,
  `TUIKit` 1.1.1 → 1.2.0, and the `Touchstone` test packages (`Core`, `Cli`, `XunitAdapter`,
  `NunitAdapter`) 0.1.12 → 0.2.0. `SQLitePCLRaw.bundle_e_sqlite3` stays on 2.1.13: Microsoft.Data.Sqlite
  10 is built against SQLitePCLRaw 2.1, and 3.x is a breaking major. No vulnerable packages remain
  (including transitive). The product version in `src/Directory.Build.props` moves to 0.4.0 (it had not
  been bumped for 0.3.0).
- **An agent-run backup shows a real progress bar in the TUI.** A run driven by the background agent
  now draws the same progress bar (percentage, files, bytes, and the scanning phase) as a backup
  started locally in the TUI, instead of a static "in progress" line. The engine flushes live progress
  — scanning flag, files done/total, bytes done/total — to dedicated database columns every couple of
  seconds, and the in-progress view reconstructs the bar from them. Agent-owned runs are tagged
  "(agent)" and are still canceled from the tray, not the TUI. `go.bat` now stops the tray agent before
  rebuilding, so the agent no longer holds `Armor.Core.dll` open and the launched TUI is never a stale
  build.
- **A scheduled backup to an offline removable drive no longer counts as a failure.** When a scheduled
  policy targets a USB/removable disk that is not currently connected, the scheduler now skips it and
  leaves the schedule due — it runs automatically once the drive is reconnected — instead of recording
  a failure (and, since completion notifications landed, popping a "backup failed" toast) on every
  tick. Other schedules on the same tick, such as a policy backing up to S3, are unaffected. A backup
  run only ever touches its own linked target; an unrelated offline device can no longer make it look
  like a reachable backup was blocked.

### Fixed
- **No more flood of "backup failed" notifications for a missing target.** On macOS and Linux, a disk
  target on an unmounted volume (`/Volumes/<drive>`, `/media/...`, `/mnt/...`, `/run/media/...`) is now
  treated as unreachable, as an unplugged drive letter already was on Windows. The scheduled backup is
  left due and runs once the drive is reconnected, with no failure and no notification. Before, Armor
  tried to create the path, hit a permission error, and showed a notification every scheduler tick. Other
  scheduled backup failures are now retried with exponential backoff (1 minute, doubling up to 1 hour)
  instead of on every tick. The agent shows a desktop notification only for the first failure of a
  streak, and a successful run resets it. A new `backoff` scheduler decision is counted in telemetry.
- **The tray icon is back.** Since the move to Avalonia 12 the agent's tray icon never appeared, because
  Avalonia 12 only creates a tray icon that is registered with the application. On macOS the agent also
  no longer shows a blank Dock tile — it lives only in the menu bar — and its menu-bar icon uses the
  high-resolution logo so it stays sharp on Retina displays.
- **Restoring a Windows backup on macOS or Linux recreates its folders.** Restoring into a folder on a
  Mac or Linux machine from a backup taken on Windows used to write every file straight into the
  destination with its whole Windows path as the filename (e.g. `Code\Armor\README.md`), because a
  backslash is not a folder separator there. Windows paths (drive-letter, UNC, and `\\?\` forms) are now
  recognized on every platform, so the original folder tree is rebuilt under the destination. Restoring
  a Windows backup to its *original location* on a non-Windows machine now fails with a clear message
  asking you to choose a folder instead.

## [0.3.0] - 2026-08-29

Exclude visibility, restore progress, and a paste fix in the TUI.

### Added
- **Live progress for restores.** A restore now appears in the status workspace with the same
  live progress bar as a backup — file and byte counts and a percentage — and can be selected and
  canceled there. Both restore entry points are covered: restoring a policy's point-in-time and
  the **Recover** flow that browses a target directly. The engine reports progress against the
  backup point-in-time's own totals, so the bar is accurate from the first file (no pre-scan). The
  status region is renamed **"Backups & restores in progress"** to match.

### Changed
- **New policies pre-fill the global excludes.** Creating a policy now seeds its exclude editor
  with the shared global exclude list (build output, package/tool caches, `AppData`, OS metadata,
  …) instead of showing an empty list, so you can see and trim exactly what the policy will skip.
  The seeded rules become the policy's own, and the policy opts out of the shared list, so the
  editor's rules are authoritative — removing a shown rule actually un-excludes it rather than
  leaving a hidden global layer to re-apply it. The shared list and its <kbd>g</kbd> manager are
  unchanged for existing policies and the per-policy toggle.

### Fixed
- **Pasting into TUI prompts works.** Access keys, secret keys, passwords, and other values can
  now be pasted (Ctrl/Cmd+V) into the terminal prompts — for example when adding an S3 backup
  target. A bracketed paste was previously decoded but dropped before it reached the focused
  field. Fixed upstream by upgrading the TUIKit terminal-UI library to `0.9.0`.

## [0.2.0] - 2026-08-28

### Added
- **Shared global exclude list.** A machine-wide set of exclude rules — build output,
  package and tool caches (`node_modules`, `obj`, `.nuget`, `packages`, `.vs`), `AppData`,
  and other common noise — applied to every policy that opts in, with a per-policy toggle
  in the policy editor and a `g`-key manager (edit / restore defaults) in the TUI. Seeded
  with sensible defaults on first run.
- **Always-visible keyboard shortcut bar.** A persistent one-row footer lists the essential
  keys and always keeps `F1 Help` in view, so commands like global-exclude management are
  discoverable instead of hidden behind F1.

### Changed
- **Manifests are streamed as bounded, encrypted segments.** Instead of serializing a run's
  entire file list into a single in-memory JSON string and array, a manifest is now written
  to the target as a small header plus numbered, independently-compressed-and-encrypted
  segments — and read back the same way, one segment at a time (restore, verify, incremental
  baseline, retention, and the recovery catalog all stream). Peak memory stays flat
  regardless of file count, and legacy single-object manifests still read.
- **Scanning and backing up now overlap.** A run processes files while it is still scanning
  the source, so work begins as soon as the first batch lands instead of after a full
  enumeration. A durable scan-complete marker keeps resume correct: a run that crashed
  mid-scan discards its partial work list and re-scans, while one that finished scanning
  simply processes the complete list.

### Fixed
- **Out-of-memory on very large backups.** A backup of millions of files no longer fails at
  the manifest step with *"Insufficient memory to continue the execution of the program"* on
  a machine with ample free RAM — the failure was a single serialized manifest object
  exceeding .NET's ~2 GB object ceiling, now removed by segment streaming.
- **Directory-name exclude rules now prune reliably**, and a work-list row id can no longer
  be reused mid-run (the work list uses an autoincrementing id), closing a rare path where an
  overlapped scan could skip a file.

### Changed
- **Password-based encryption keys.** The TUI now provisions each encryption key from a
  user-chosen **password** (no key file). The password is cached on the machine, encrypted
  at rest, so both manual and scheduled backups run unattended, and the password alone
  recovers the data on a fresh install. Legacy key-file keys still unlock.
- **TUI redesigned as a dashboard.** A nav sidebar ordered as a setup checklist
  (backup targets → passwords → policies → schedules, then runs, restore points, recover),
  a live content table, an ASCII-art header, an in-flight progress bar, and an activity log.
  Long operations run in the background so the UI stays responsive.
- **Friendlier language.** "Storage targets" are now "Backup targets"; encryption keys are
  presented as "encryption passwords"; schedules are shown and confirmed in plain English
  rather than raw cron, via a guided frequency builder.

### Added
- **Recover from a target.** A recovery flow that reads the catalog directly off a backup
  target using only its location and the password — no local database — and restores
  everything, a folder, or a single file. Backed by a `RecoveryService`/`RecoverySession`
  in the core and a per-run encrypted metadata sidecar written on the target.
- **Backup progress reporting.** `BackupService`/`BackupEngine` accept an
  `IProgress<BackupProgress>`; the TUI shows a live completion bar during a backup.
- **Runs view and per-policy restore points.** A nav section listing upcoming scheduled
  runs and anything in progress, plus an `r` shortcut to browse and restore a selected
  policy's point-in-time backups.
- **Purge on target delete.** Deleting a backup target can also delete its stored backup
  data (removing the folder for disk targets), via `StorageTargetService.PurgeAsync`.
- **Referential-integrity guards.** The TUI blocks deletes that would dangle a reference
  (a password or target still used by a policy, a policy still used by a schedule).

### Added
- **Engine core.** Content-defined chunking (FastCDC), per-chunk compression
  (Deflate/Brotli, whichever is smaller), AES-256-GCM encryption with the chunk
  content hash bound in as associated data, and SHA-256 content addressing with
  deduplication.
- **Cryptography and keystore.** A random per-repository data key wrapped by a
  passphrase (PBKDF2-HMAC-SHA256) and/or a key file; either recovers the data key.
  Storage-target secrets are encrypted at rest under a local, owner-only key.
- **Backup engine.** Full, incremental, and differential backups producing a
  per-run manifest that lists every file with its ordered chunk references.
- **Restore engine.** Whole-tree, folder, and single-file restores to the original
  or an alternate root, plus a standalone verify. Corrupt or missing chunks abort
  loudly rather than producing wrong output.
- **Retention and garbage collection.** Retention-window pruning with mark-and-sweep
  chunk GC that keeps the newest point-in-time and never deletes a referenced chunk.
- **Scheduling.** Five-field cron parsing and evaluation, a cross-process per-policy
  run lock, and an agent scheduler loop.
- **Storage targets.** Local disk/USB, CIFS, NFS, Amazon S3 (and compatible), Azure
  Blob, and Google Cloud Storage via [Blobject](https://github.com/jchristn/Blobject),
  with connection validation.
- **Data layer.** SQLite with WAL and serialized writes, versioned idempotent
  migrations, domain-specific data-access methods, and per-policy state tables.
- **Self-backup.** Export and import of the configuration file, database, and state
  directory as a single zip.
- **Applications.** `Armor.Agent` (Avalonia system-tray icon + scheduler host) and
  `Armor.Tui` (TUIKit dashboard console).
- **Tests.** A Touchstone suite (console, xUnit, NUnit adapters) covering
  configuration, the data layer, cryptography, the chunk store, storage, the backup
  and restore engines, retention, scheduling, self-backup, and the service layer,
  with positive and negative cases, on .NET 8 and .NET 10.
