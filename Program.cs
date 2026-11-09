using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace StartupManager
{
    public enum SourceType { RegistryRun, RegistryRunOnce, StartupFolder, ScheduledTaskLogon }

    public class StartupItem
    {
        public string Name;
        public string Command;
        public string Location;      // human readable path, e.g. HKCU\...\Run
        public string Scope;         // "Current User" or "All Users"
        public bool Enabled;
        public SourceType Source;

        // For registry items
        public RegistryHive Hive;
        public RegistryView View;
        public string KeyPath;
        public string ValueName;

        // For folder items
        public string FilePath;

        // Backup identifiers (used when item is currently disabled)
        public string BackupKeyName; // registry backup subkey name, or folder backup id
    }

    public static class Risk
    {
        private static readonly string[] Keywords = new[]
        {
            "defender", "securityhealth", "antivirus", "firewall", "vpn",
            "globalprotect", "vanguard", "vgtray", "crowdstrike", "sentinelone",
            "mcafee", "norton", "malwarebytes", "bitdefender", "kaspersky", "sophos"
        };

        public static bool IsSensitive(StartupItem item)
        {
            string haystack = ((item.Name ?? "") + " " + (item.Command ?? "")).ToLowerInvariant();
            return Keywords.Any(k => haystack.Contains(k));
        }
    }

    public static class RegistryBackupStore
    {
        private const string RootPath = @"Software\StartupManagerApp\DisabledRegistry";

        public static string Save(StartupItem item, string valueData, RegistryValueKind kind)
        {
            string id = Guid.NewGuid().ToString("N");
            using (RegistryKey root = Registry.CurrentUser.CreateSubKey(RootPath + "\\" + id))
            {
                root.SetValue("Hive", item.Hive.ToString());
                root.SetValue("View", item.View.ToString());
                root.SetValue("KeyPath", item.KeyPath);
                root.SetValue("ValueName", item.ValueName);
                root.SetValue("ValueData", valueData ?? "");
                root.SetValue("ValueKind", kind.ToString());
                root.SetValue("DisplayName", item.Name ?? "");
                root.SetValue("Scope", item.Scope ?? "");
                root.SetValue("Source", item.Source.ToString());
            }
            return id;
        }

        public static List<StartupItem> LoadAll()
        {
            var results = new List<StartupItem>();
            using (RegistryKey root = Registry.CurrentUser.OpenSubKey(RootPath))
            {
                if (root == null) return results;
                foreach (var id in root.GetSubKeyNames())
                {
                    using (RegistryKey sub = root.OpenSubKey(id))
                    {
                        if (sub == null) continue;
                        var item = new StartupItem();
                        item.Name = (string)sub.GetValue("DisplayName", "");
                        item.Command = (string)sub.GetValue("ValueData", "");
                        item.Scope = (string)sub.GetValue("Scope", "");
                        item.KeyPath = (string)sub.GetValue("KeyPath", "");
                        item.ValueName = (string)sub.GetValue("ValueName", "");
                        Enum.TryParse((string)sub.GetValue("Hive", "CurrentUser"), out item.Hive);
                        Enum.TryParse((string)sub.GetValue("View", "Default"), out item.View);
                        Enum.TryParse((string)sub.GetValue("Source", "RegistryRun"), out item.Source);
                        item.Location = item.KeyPath;
                        item.Enabled = false;
                        item.BackupKeyName = id;
                        results.Add(item);
                    }
                }
            }
            return results;
        }

        public static void Restore(string backupId)
        {
            using (RegistryKey root = Registry.CurrentUser.OpenSubKey(RootPath, true))
            {
                if (root == null) return;
                using (RegistryKey sub = root.OpenSubKey(backupId))
                {
                    if (sub == null) return;
                    string hiveStr = (string)sub.GetValue("Hive");
                    string viewStr = (string)sub.GetValue("View");
                    string keyPath = (string)sub.GetValue("KeyPath");
                    string valueName = (string)sub.GetValue("ValueName");
                    string valueData = (string)sub.GetValue("ValueData");
                    string kindStr = (string)sub.GetValue("ValueKind");

                    RegistryHive hive; Enum.TryParse(hiveStr, out hive);
                    RegistryView view; Enum.TryParse(viewStr, out view);
                    RegistryValueKind kind; Enum.TryParse(kindStr, out kind);

                    using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
                    using (RegistryKey target = baseKey.CreateSubKey(keyPath))
                    {
                        target.SetValue(valueName, valueData, kind);
                    }
                }
                root.DeleteSubKeyTree(backupId);
            }
        }

        public static void Discard(string backupId)
        {
            using (RegistryKey root = Registry.CurrentUser.OpenSubKey(RootPath, true))
            {
                if (root == null) return;
                try { root.DeleteSubKeyTree(backupId); } catch { }
            }
        }
    }

    public static class FolderBackupStore
    {
        private const string RootPath = @"Software\StartupManagerApp\DisabledShortcuts";

        private static string DisabledDir
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StartupManagerApp", "DisabledShortcuts");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string Save(StartupItem item)
        {
            string id = Guid.NewGuid().ToString("N");
            string destFile = Path.Combine(DisabledDir, id + "_" + Path.GetFileName(item.FilePath));
            File.Move(item.FilePath, destFile);

            using (RegistryKey root = Registry.CurrentUser.CreateSubKey(RootPath + "\\" + id))
            {
                root.SetValue("OriginalPath", item.FilePath);
                root.SetValue("CurrentPath", destFile);
                root.SetValue("DisplayName", item.Name ?? "");
                root.SetValue("Command", item.Command ?? "");
                root.SetValue("Scope", item.Scope ?? "");
            }
            return id;
        }

        public static List<StartupItem> LoadAll()
        {
            var results = new List<StartupItem>();
            using (RegistryKey root = Registry.CurrentUser.OpenSubKey(RootPath))
            {
                if (root == null) return results;
                foreach (var id in root.GetSubKeyNames())
                {
                    using (RegistryKey sub = root.OpenSubKey(id))
                    {
                        if (sub == null) continue;
                        var item = new StartupItem();
                        item.Name = (string)sub.GetValue("DisplayName", "");
                        item.Command = (string)sub.GetValue("Command", "");
                        item.Scope = (string)sub.GetValue("Scope", "");
                        item.FilePath = (string)sub.GetValue("OriginalPath", "");
                        item.Location = Path.GetDirectoryName(item.FilePath);
                        item.Source = SourceType.StartupFolder;
                        item.Enabled = false;
                        item.BackupKeyName = id;
                        results.Add(item);
                    }
                }
            }
            return results;
        }

        public static void Restore(string backupId)
        {
            using (RegistryKey root = Registry.CurrentUser.OpenSubKey(RootPath, true))
            {
                if (root == null) return;
                using (RegistryKey sub = root.OpenSubKey(backupId))
                {
                    if (sub == null) return;
                    string originalPath = (string)sub.GetValue("OriginalPath");
                    string currentPath = (string)sub.GetValue("CurrentPath");
                    if (File.Exists(currentPath))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(originalPath));
                        File.Move(currentPath, originalPath);
                    }
                }
                root.DeleteSubKeyTree(backupId);
            }
        }
    }

    public static class ShortcutResolver
    {
        public static string ResolveTarget(string lnkPath)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(lnkPath);
                string target = shortcut.TargetPath;
                string args = shortcut.Arguments;
                return string.IsNullOrEmpty(args) ? target : target + " " + args;
            }
            catch
            {
                return lnkPath;
            }
        }
    }

    public static class ScheduledTaskScanner
    {
        public static List<StartupItem> List()
        {
            // Note: "schtasks /fo CSV" does not escape embedded quotes in paths like
            // "C:\...\App.exe" /flag, which silently corrupts CSV parsing and drops rows.
            // The LIST format is plain "Key:   Value" lines and parses reliably.
            var results = new List<StartupItem>();
            string text = RunSchtasks("/query /fo LIST /v");
            if (string.IsNullOrEmpty(text)) return results;

            string[] blocks = System.Text.RegularExpressions.Regex.Split(text, @"(?=^TaskName:)", System.Text.RegularExpressions.RegexOptions.Multiline);

            foreach (string block in blocks)
            {
                string taskName = ExtractField(block, "TaskName");
                if (string.IsNullOrEmpty(taskName)) continue;

                string scheduleType = ExtractField(block, "Schedule Type");
                if (scheduleType.IndexOf("logon", StringComparison.OrdinalIgnoreCase) < 0) continue;

                // Skip built-in OS maintenance tasks - not something a user thinks of as "their" startup apps
                if (taskName.StartsWith(@"\Microsoft\Windows\", StringComparison.OrdinalIgnoreCase)) continue;

                string taskToRun = ExtractField(block, "Task To Run");
                string state = ExtractField(block, "Scheduled Task State");
                string runAs = ExtractField(block, "Run As User");

                results.Add(new StartupItem
                {
                    Name = taskName.TrimStart('\\'),
                    Command = taskToRun,
                    Location = "Task Scheduler: " + taskName,
                    Scope = string.IsNullOrEmpty(runAs) ? "Scheduled Task" : runAs,
                    Enabled = string.Equals(state, "Enabled", StringComparison.OrdinalIgnoreCase),
                    Source = SourceType.ScheduledTaskLogon,
                    FilePath = taskName
                });
            }
            return results;
        }

        private static string ExtractField(string block, string fieldName)
        {
            var match = System.Text.RegularExpressions.Regex.Match(block, "^" + System.Text.RegularExpressions.Regex.Escape(fieldName) + @":\s*(.*)$", System.Text.RegularExpressions.RegexOptions.Multiline);
            return match.Success ? match.Groups[1].Value.Trim() : "";
        }

        public static void SetEnabled(string taskName, bool enabled)
        {
            string args = "/Change /TN \"" + taskName + "\" " + (enabled ? "/Enable" : "/Disable");
            string error;
            int code = RunSchtasksWithExitCode(args, out error);
            if (code != 0)
                throw new InvalidOperationException(string.IsNullOrEmpty(error) ? "schtasks failed (exit code " + code + ")." : error);
        }

        private static string RunSchtasks(string args)
        {
            string output, error;
            RunSchtasksWithExitCode(args, out output, out error);
            return output;
        }

        private static int RunSchtasksWithExitCode(string args, out string error)
        {
            string output;
            return RunSchtasksWithExitCode(args, out output, out error);
        }

        private static int RunSchtasksWithExitCode(string args, out string output, out string error)
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using (var proc = System.Diagnostics.Process.Start(psi))
            {
                output = proc.StandardOutput.ReadToEnd();
                error = proc.StandardError.ReadToEnd();
                proc.WaitForExit();
                return proc.ExitCode;
            }
        }
    }

    public static class StartupScanner
    {
        private class RegLocation
        {
            public RegistryHive Hive;
            public RegistryView View;
            public string KeyPath;
            public string ScopeName;
            public RegLocation(RegistryHive hive, RegistryView view, string keyPath, string scopeName)
            {
                Hive = hive; View = view; KeyPath = keyPath; ScopeName = scopeName;
            }
        }

        private static readonly RegLocation[] RegLocations = new[]
        {
            new RegLocation(RegistryHive.CurrentUser, RegistryView.Default, @"Software\Microsoft\Windows\CurrentVersion\Run", "Current User"),
            new RegLocation(RegistryHive.CurrentUser, RegistryView.Default, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", "Current User"),
            new RegLocation(RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "All Users"),
            new RegLocation(RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce", "All Users"),
            new RegLocation(RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "All Users (32-bit)"),
            new RegLocation(RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce", "All Users (32-bit)"),
        };

        public static List<StartupItem> ScanAll()
        {
            var items = new List<StartupItem>();
            var seen = new HashSet<string>();

            foreach (var loc in RegLocations)
            {
                try
                {
                    using (RegistryKey baseKey = RegistryKey.OpenBaseKey(loc.Hive, loc.View))
                    using (RegistryKey key = baseKey.OpenSubKey(loc.KeyPath))
                    {
                        if (key == null) continue;
                        foreach (var valueName in key.GetValueNames())
                        {
                            object rawVal = key.GetValue(valueName);
                            string data = rawVal as string;
                            if (data == null) data = rawVal != null ? rawVal.ToString() : "";
                            string dedupeKey = loc.Hive + "|" + loc.KeyPath + "|" + valueName;
                            if (!seen.Add(dedupeKey)) continue;

                            var item = new StartupItem
                            {
                                Name = valueName,
                                Command = data,
                                Location = (loc.Hive == RegistryHive.CurrentUser ? "HKCU\\" : "HKLM\\") + loc.KeyPath,
                                Scope = loc.ScopeName,
                                Enabled = true,
                                Source = loc.KeyPath.EndsWith("RunOnce") ? SourceType.RegistryRunOnce : SourceType.RegistryRun,
                                Hive = loc.Hive,
                                View = loc.View,
                                KeyPath = loc.KeyPath,
                                ValueName = valueName
                            };
                            items.Add(item);
                        }
                    }
                }
                catch { /* key may not exist or access denied */ }
            }

            // Startup folders
            AddFolderItems(items, Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Current User");
            AddFolderItems(items, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "All Users");

            // Disabled items from backup stores
            items.AddRange(RegistryBackupStore.LoadAll());
            items.AddRange(FolderBackupStore.LoadAll());

            // Logon-triggered Scheduled Tasks (Task Manager's Startup tab does not show these)
            try { items.AddRange(ScheduledTaskScanner.List()); } catch { }

            return items.OrderByDescending(i => i.Enabled).ThenBy(i => i.Name).ToList();
        }

        private static void AddFolderItems(List<StartupItem> items, string folder, string scope)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            foreach (var file in Directory.GetFiles(folder))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".lnk" && ext != ".exe" && ext != ".url") continue;
                if (string.Equals(name, "desktop", StringComparison.OrdinalIgnoreCase)) continue;

                string command = ext == ".lnk" ? ShortcutResolver.ResolveTarget(file) : file;

                items.Add(new StartupItem
                {
                    Name = name,
                    Command = command,
                    Location = folder,
                    Scope = scope,
                    Enabled = true,
                    Source = SourceType.StartupFolder,
                    FilePath = file
                });
            }
        }
    }

    public class MainForm : Form
    {
        private DataGridView grid;
        private Button btnToggle;
        private Button btnRefresh;
        private Button btnOpenLocation;
        private TextBox txtSearch;
        private Label lblStatus;
        private List<StartupItem> allItems = new List<StartupItem>();

        public MainForm()
        {
            Text = "Startup Manager";
            Width = 960;
            Height = 560;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9F);

            var topPanel = new Panel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8) };
            var lblSearch = new Label { Text = "Search:", Left = 8, Top = 14, Width = 50 };
            txtSearch = new TextBox { Left = 60, Top = 10, Width = 210 };
            txtSearch.TextChanged += (s, e) => ApplyFilter();

            btnRefresh = new Button { Text = "Refresh", Left = 278, Top = 8, Width = 90 };
            btnRefresh.Click += (s, e) => LoadItems();

            btnToggle = new Button { Text = "Disable / Enable", Left = 376, Top = 8, Width = 130 };
            btnToggle.Click += (s, e) => ToggleSelected();

            btnOpenLocation = new Button { Text = "Open Location", Left = 514, Top = 8, Width = 110 };
            btnOpenLocation.Click += (s, e) => OpenSelectedLocation();

            topPanel.Controls.Add(lblSearch);
            topPanel.Controls.Add(txtSearch);
            topPanel.Controls.Add(btnRefresh);
            topPanel.Controls.Add(btnToggle);
            topPanel.Controls.Add(btnOpenLocation);

            grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false
            };
            grid.Columns.Add("Status", "Status");
            grid.Columns.Add("Name", "Name");
            grid.Columns.Add("Command", "Command / Path");
            grid.Columns.Add("Scope", "Scope");
            grid.Columns.Add("Location", "Source Location");
            grid.Columns["Status"].FillWeight = 60;
            grid.Columns["Name"].FillWeight = 120;
            grid.Columns["Command"].FillWeight = 260;
            grid.Columns["Scope"].FillWeight = 90;
            grid.Columns["Location"].FillWeight = 200;

            lblStatus = new Label { Dock = DockStyle.Bottom, Height = 26, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0) };

            Controls.Add(grid);
            Controls.Add(topPanel);
            Controls.Add(lblStatus);

            Load += (s, e) => LoadItems();
        }

        private void LoadItems()
        {
            try
            {
                allItems = StartupScanner.ScanAll();
                ApplyFilter();
                lblStatus.Text = string.Format("{0} startup entries found  |  {1} enabled, {2} disabled",
                    allItems.Count, allItems.Count(i => i.Enabled), allItems.Count(i => !i.Enabled));
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to load startup items:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ApplyFilter()
        {
            grid.Rows.Clear();
            string filter = (txtSearch.Text ?? "").ToLowerInvariant();
            foreach (var item in allItems)
            {
                if (!string.IsNullOrEmpty(filter) &&
                    !(item.Name ?? "").ToLowerInvariant().Contains(filter) &&
                    !(item.Command ?? "").ToLowerInvariant().Contains(filter))
                    continue;

                int rowIndex = grid.Rows.Add(item.Enabled ? "Enabled" : "Disabled", item.Name, item.Command, item.Scope, item.Location);
                var row = grid.Rows[rowIndex];
                row.Tag = item;

                if (!item.Enabled)
                {
                    row.DefaultCellStyle.ForeColor = Color.Gray;
                }
                else if (Risk.IsSensitive(item))
                {
                    row.DefaultCellStyle.BackColor = Color.FromArgb(255, 244, 214);
                    row.Cells["Status"].ToolTipText = "This looks like a security/VPN/anti-cheat tool. Disabling it may reduce protection or break games that require it.";
                }
            }
        }

        private StartupItem GetSelectedItem()
        {
            if (grid.SelectedRows.Count == 0) return null;
            return grid.SelectedRows[0].Tag as StartupItem;
        }

        private void ToggleSelected()
        {
            var item = GetSelectedItem();
            if (item == null)
            {
                MessageBox.Show("Select a startup item first.", "No selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                if (item.Enabled)
                {
                    if (Risk.IsSensitive(item))
                    {
                        var confirm = MessageBox.Show(
                            "\"" + item.Name + "\" looks like a security, VPN, or anti-cheat tool.\n\nDisabling it could reduce your protection or stop a game from launching.\n\nDisable it anyway?",
                            "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                        if (confirm != DialogResult.Yes) return;
                    }
                    DisableItem(item);
                }
                else
                {
                    EnableItem(item);
                }
                LoadItems();
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show("Access denied. This entry is machine-wide (All Users) and requires running Startup Manager as Administrator.",
                    "Administrator required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not change this item:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DisableItem(StartupItem item)
        {
            if (item.Source == SourceType.ScheduledTaskLogon)
            {
                ScheduledTaskScanner.SetEnabled(item.FilePath, false);
            }
            else if (item.Source == SourceType.StartupFolder)
            {
                FolderBackupStore.Save(item);
            }
            else
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(item.Hive, item.View))
                using (RegistryKey key = baseKey.OpenSubKey(item.KeyPath, true))
                {
                    if (key == null) throw new InvalidOperationException("Registry key not found.");
                    object raw = key.GetValue(item.ValueName);
                    RegistryValueKind kind = key.GetValueKind(item.ValueName);
                    string data = raw as string;
                    if (data == null) data = raw != null ? raw.ToString() : "";
                    RegistryBackupStore.Save(item, data, kind);
                    key.DeleteValue(item.ValueName, false);
                }
            }
        }

        private void EnableItem(StartupItem item)
        {
            if (item.Source == SourceType.ScheduledTaskLogon)
                ScheduledTaskScanner.SetEnabled(item.FilePath, true);
            else if (item.Source == SourceType.StartupFolder)
                FolderBackupStore.Restore(item.BackupKeyName);
            else
                RegistryBackupStore.Restore(item.BackupKeyName);
        }

        private void OpenSelectedLocation()
        {
            var item = GetSelectedItem();
            if (item == null) return;

            try
            {
                if (item.Source == SourceType.StartupFolder)
                {
                    System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + (item.Enabled ? item.FilePath : item.Location) + "\"");
                }
                else if (item.Source == SourceType.ScheduledTaskLogon)
                {
                    System.Diagnostics.Process.Start("taskschd.msc");
                    MessageBox.Show("Task Scheduler opened. Find the task at:\n" + item.FilePath, "Scheduled Task Location", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    System.Diagnostics.Process.Start("regedit.exe");
                    MessageBox.Show("Registry Editor opened. Navigate to:\n" + item.Location, "Registry Location", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch { }
        }

        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
