using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net.NetworkInformation;
using System.Windows.Forms;

namespace VpnAiGuard
{
    public class MainForm : Form
    {
        private readonly GuardConfig _config;
        private readonly NotifyIcon _trayIcon;
        private readonly Icon _iconConnected;
        private readonly Icon _iconDisconnected;
        private readonly Icon _iconPaused;
        private readonly Timer _pollTimer;

        private ToolStripMenuItem _menuStatus;
        private ToolStripMenuItem _menuArmed;
        private ToolStripMenuItem _menuStartup;

        // Top banner controls
        private Panel _bannerPanel;
        private Label _bannerTitle;
        private Label _bannerSubtitle;
        private Button _btnToggleArm;
        private Button _btnKillNow;

        // Tab 1: AI Apps
        private CheckedListBox _chkApps;
        private TextBox _txtNewApp;
        private CheckBox _chkNodeCli;
        private TextBox _txtNodeKeywords;

        // Tab 2: RedShield VPN
        private ListView _lvAdapters;
        private TextBox _txtIncludeKeywords;
        private TextBox _txtExcludeKeywords;
        private NumericUpDown _numGraceSeconds;
        private CheckBox _chkContinuous;
        private CheckBox _chkNotifications;
        private CheckBox _chkStartup;

        // Tab 3: Log
        private TextBox _txtLog;

        // Monitoring state
        private bool _hasInitialState;
        private bool _lastVpnConnected;
        private DateTime? _disconnectedSinceUtc;
        private bool _killedForCurrentDisconnect;
        private bool _allowExit;
        private bool _shownMinimizeHint;
        private bool _loadingUi;

        public MainForm(GuardConfig config, bool startMinimized)
        {
            _config = config;
            _iconConnected = TrayIcons.CreateShieldIcon(ShieldState.Connected);
            _iconDisconnected = TrayIcons.CreateShieldIcon(ShieldState.Disconnected);
            _iconPaused = TrayIcons.CreateShieldIcon(ShieldState.Paused);

            InitializeFormUi();
            _trayIcon = InitializeTrayIcon();

            LoadConfigIntoUi();

            _pollTimer = new Timer();
            _pollTimer.Interval = Math.Max(250, _config.PollIntervalMs);
            _pollTimer.Tick += (s, e) => EvaluateVpnState(false);

            NetworkChange.NetworkAddressChanged += OnNetworkChanged;
            NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;

            if (startMinimized)
            {
                WindowState = FormWindowState.Minimized;
                ShowInTaskbar = false;
            }

            AppendLog("VPN AI Guard started. Configured for RedShield VPN.");
            EvaluateVpnState(true);
            _pollTimer.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!ShowInTaskbar)
            {
                Hide();
            }
        }

        private void InitializeFormUi()
        {
            Text = "VPN AI Guard — RedShield Edition";
            Size = new Size(720, 560);
            MinimumSize = new Size(640, 480);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            Icon = _iconConnected;

            // Top Banner
            _bannerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 82,
                Padding = new Padding(16, 12, 16, 12),
                BackColor = Color.FromArgb(24, 34, 48)
            };

            _bannerTitle = new Label
            {
                Text = "Checking RedShield VPN...",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 13f),
                AutoSize = true,
                Location = new Point(16, 12)
            };

            _bannerSubtitle = new Label
            {
                Text = "Initializing network monitor...",
                ForeColor = Color.FromArgb(203, 213, 225),
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Location = new Point(18, 44)
            };

            _btnKillNow = new Button
            {
                Text = "Kill AI Apps Now",
                Size = new Size(130, 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(560, 24),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(220, 38, 38),
                ForeColor = Color.White,
                Cursor = Cursors.Hand
            };
            _btnKillNow.FlatAppearance.BorderSize = 0;
            _btnKillNow.Click += (s, e) => ManualKillNow();

            _btnToggleArm = new Button
            {
                Text = "Pause Guard",
                Size = new Size(115, 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(435, 24),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                Cursor = Cursors.Hand
            };
            _btnToggleArm.FlatAppearance.BorderSize = 0;
            _btnToggleArm.Click += (s, e) => ToggleArmed();

            _bannerPanel.Controls.Add(_bannerTitle);
            _bannerPanel.Controls.Add(_bannerSubtitle);
            _bannerPanel.Controls.Add(_btnToggleArm);
            _bannerPanel.Controls.Add(_btnKillNow);

            // Tabs
            var tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Padding = new Point(12, 6)
            };

            tabs.TabPages.Add(BuildAppsTab());
            tabs.TabPages.Add(BuildVpnTab());
            tabs.TabPages.Add(BuildLogTab());

            Controls.Add(tabs);
            Controls.Add(_bannerPanel);
        }

        private TabPage BuildAppsTab()
        {
            var page = new TabPage("Monitored AI Apps") { Padding = new Padding(12) };

            var lblInfo = new Label
            {
                Text = "Checked processes are automatically terminated when RedShield VPN is disconnected:",
                Dock = DockStyle.Top,
                Height = 26
            };

            _chkApps = new CheckedListBox
            {
                Dock = DockStyle.Fill,
                CheckOnClick = true,
                IntegralHeight = false
            };
            _chkApps.ItemCheck += (s, e) =>
            {
                if (_loadingUi) return;
                BeginInvoke(new Action(SaveAppsFromUi));
            };

            var addPanel = new Panel { Dock = DockStyle.Bottom, Height = 128, Padding = new Padding(0, 8, 0, 0) };

            _txtNewApp = new TextBox
            {
                Location = new Point(0, 8),
                Width = 260
            };

            var btnAdd = new Button
            {
                Text = "Add Process",
                Location = new Point(268, 6),
                Size = new Size(105, 28)
            };
            btnAdd.Click += (s, e) => AddAppFromTextBox();

            var btnPick = new Button
            {
                Text = "Pick Running...",
                Location = new Point(380, 6),
                Size = new Size(120, 28)
            };
            btnPick.Click += (s, e) => PickRunningProcess();

            var btnRemove = new Button
            {
                Text = "Remove Selected",
                Location = new Point(508, 6),
                Size = new Size(125, 28)
            };
            btnRemove.Click += (s, e) => RemoveSelectedApp();

            _chkNodeCli = new CheckBox
            {
                Text = "Also terminate Node.js CLI tools (e.g., Codex CLI / Claude Code) matching keywords:",
                Location = new Point(0, 48),
                AutoSize = true
            };
            _chkNodeCli.CheckedChanged += (s, e) => SaveSettingsFromUi();

            _txtNodeKeywords = new TextBox
            {
                Location = new Point(0, 74),
                Width = 633
            };
            _txtNodeKeywords.Leave += (s, e) => SaveSettingsFromUi();

            var lblNodeHint = new Label
            {
                Text = "Comma-separated command-line keywords checked only on node.exe processes.",
                ForeColor = Color.DimGray,
                Font = new Font("Segoe UI", 8.5f),
                Location = new Point(0, 102),
                AutoSize = true
            };

            addPanel.Controls.AddRange(new Control[]
            {
                _txtNewApp, btnAdd, btnPick, btnRemove, _chkNodeCli, _txtNodeKeywords, lblNodeHint
            });

            page.Controls.Add(_chkApps);
            page.Controls.Add(addPanel);
            page.Controls.Add(lblInfo);
            return page;
        }

        private TabPage BuildVpnTab()
        {
            var page = new TabPage("RedShield VPN & Behavior") { Padding = new Padding(12) };

            var topBar = new Panel { Dock = DockStyle.Top, Height = 30 };
            var lblAdapters = new Label
            {
                Text = "Detected Network Adapters (live):",
                AutoSize = true,
                Location = new Point(0, 5)
            };
            var btnRefresh = new Button
            {
                Text = "Refresh",
                Size = new Size(85, 26),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(575, 0)
            };
            btnRefresh.Click += (s, e) => EvaluateVpnState(false);
            topBar.Controls.Add(lblAdapters);
            topBar.Controls.Add(btnRefresh);

            _lvAdapters = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true
            };
            _lvAdapters.Columns.Add("Adapter Name", 170);
            _lvAdapters.Columns.Add("Description", 220);
            _lvAdapters.Columns.Add("Status", 95);
            _lvAdapters.Columns.Add("VPN Match", 150);

            var settingsPanel = new Panel { Dock = DockStyle.Bottom, Height = 205, Padding = new Padding(0, 10, 0, 0) };

            var lblInc = new Label { Text = "VPN Adapter Match Keywords (comma-separated):", Location = new Point(0, 8), AutoSize = true };
            _txtIncludeKeywords = new TextBox { Location = new Point(0, 28), Width = 640 };
            _txtIncludeKeywords.Leave += (s, e) => { SaveSettingsFromUi(); EvaluateVpnState(false); };

            var lblExc = new Label { Text = "Excluded Adapter Keywords (e.g., Radmin, Hyper-V, WSL):", Location = new Point(0, 58), AutoSize = true };
            _txtExcludeKeywords = new TextBox { Location = new Point(0, 78), Width = 640 };
            _txtExcludeKeywords.Leave += (s, e) => { SaveSettingsFromUi(); EvaluateVpnState(false); };

            var lblGrace = new Label { Text = "Disconnect grace period (seconds):", Location = new Point(0, 114), AutoSize = true };
            _numGraceSeconds = new NumericUpDown
            {
                Location = new Point(215, 111),
                Width = 65,
                Minimum = 0,
                Maximum = 30
            };
            _numGraceSeconds.ValueChanged += (s, e) => SaveSettingsFromUi();

            _chkContinuous = new CheckBox
            {
                Text = "Continuous guard (keep blocking AI apps while VPN is off)",
                Location = new Point(0, 144),
                AutoSize = true
            };
            _chkContinuous.CheckedChanged += (s, e) => SaveSettingsFromUi();

            _chkNotifications = new CheckBox
            {
                Text = "Show Windows tray notifications when apps are closed",
                Location = new Point(0, 170),
                AutoSize = true
            };
            _chkNotifications.CheckedChanged += (s, e) => SaveSettingsFromUi();

            _chkStartup = new CheckBox
            {
                Text = "Run automatically at Windows startup",
                Location = new Point(380, 144),
                AutoSize = true
            };
            _chkStartup.CheckedChanged += (s, e) =>
            {
                if (_loadingUi) return;
                ConfigManager.SetRunAtStartup(_chkStartup.Checked, Application.ExecutablePath);
                if (_menuStartup != null) _menuStartup.Checked = _chkStartup.Checked;
                AppendLog(_chkStartup.Checked ? "Enabled run at Windows startup." : "Disabled run at Windows startup.");
            };

            settingsPanel.Controls.AddRange(new Control[]
            {
                lblInc, _txtIncludeKeywords, lblExc, _txtExcludeKeywords,
                lblGrace, _numGraceSeconds, _chkContinuous, _chkNotifications, _chkStartup
            });

            page.Controls.Add(_lvAdapters);
            page.Controls.Add(settingsPanel);
            page.Controls.Add(topBar);
            return page;
        }

        private TabPage BuildLogTab()
        {
            var page = new TabPage("Activity Log") { Padding = new Padding(12) };

            _txtLog = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Consolas", 9f),
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(226, 232, 240)
            };

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 36 };
            var btnClear = new Button
            {
                Text = "Clear Log",
                Size = new Size(95, 28),
                Location = new Point(0, 6)
            };
            btnClear.Click += (s, e) => _txtLog.Clear();
            bottom.Controls.Add(btnClear);

            page.Controls.Add(_txtLog);
            page.Controls.Add(bottom);
            return page;
        }

        private NotifyIcon InitializeTrayIcon()
        {
            var menu = new ContextMenuStrip();

            _menuStatus = new ToolStripMenuItem("VPN: Checking...") { Enabled = false };
            _menuArmed = new ToolStripMenuItem("Protection Armed") { Checked = _config.Armed, CheckOnClick = false };
            _menuArmed.Click += (s, e) => ToggleArmed();

            var menuKill = new ToolStripMenuItem("Kill AI Apps Now");
            menuKill.Click += (s, e) => ManualKillNow();

            var menuOpen = new ToolStripMenuItem("Open Settings & Log...");
            menuOpen.Font = new Font(menuOpen.Font, FontStyle.Bold);
            menuOpen.Click += (s, e) => RestoreFromTray();

            _menuStartup = new ToolStripMenuItem("Run at Windows Startup")
            {
                Checked = ConfigManager.IsRunAtStartupEnabled(),
                CheckOnClick = false
            };
            _menuStartup.Click += (s, e) =>
            {
                bool next = !_menuStartup.Checked;
                ConfigManager.SetRunAtStartup(next, Application.ExecutablePath);
                _menuStartup.Checked = next;
                _loadingUi = true;
                _chkStartup.Checked = next;
                _loadingUi = false;
                AppendLog(next ? "Enabled run at Windows startup." : "Disabled run at Windows startup.");
            };

            var menuExit = new ToolStripMenuItem("Exit");
            menuExit.Click += (s, e) =>
            {
                _allowExit = true;
                Close();
            };

            menu.Items.Add(_menuStatus);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_menuArmed);
            menu.Items.Add(menuKill);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(menuOpen);
            menu.Items.Add(_menuStartup);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(menuExit);

            var icon = new NotifyIcon
            {
                Icon = _iconConnected,
                Text = "VPN AI Guard",
                ContextMenuStrip = menu,
                Visible = true
            };
            icon.DoubleClick += (s, e) => RestoreFromTray();
            return icon;
        }

        private void LoadConfigIntoUi()
        {
            _loadingUi = true;
            try
            {
                _chkApps.Items.Clear();
                foreach (var app in _config.AiApps)
                {
                    _chkApps.Items.Add(app.ProcessName, app.Enabled);
                }

                _chkNodeCli.Checked = _config.MatchNodeCliTools;
                _txtNodeKeywords.Text = string.Join(", ", _config.NodeCliKeywords);
                _txtIncludeKeywords.Text = string.Join(", ", _config.VpnIncludeKeywords);
                _txtExcludeKeywords.Text = string.Join(", ", _config.VpnExcludeKeywords);
                _numGraceSeconds.Value = Math.Min(_numGraceSeconds.Maximum, Math.Max(_numGraceSeconds.Minimum, _config.GracePeriodSeconds));
                _chkContinuous.Checked = _config.ContinuousGuard;
                _chkNotifications.Checked = _config.ShowNotifications;
                _chkStartup.Checked = ConfigManager.IsRunAtStartupEnabled();
            }
            finally
            {
                _loadingUi = false;
            }
        }

        private void SaveAppsFromUi()
        {
            var list = new List<AppRule>();
            for (int i = 0; i < _chkApps.Items.Count; i++)
            {
                string name = _chkApps.Items[i].ToString();
                bool enabled = _chkApps.GetItemChecked(i);
                list.Add(new AppRule(name, enabled));
            }
            _config.AiApps = list;
            ConfigManager.Save(_config);
        }

        private void SaveSettingsFromUi()
        {
            if (_loadingUi) return;

            _config.MatchNodeCliTools = _chkNodeCli.Checked;
            _config.NodeCliKeywords = ParseCsv(_txtNodeKeywords.Text);
            _config.VpnIncludeKeywords = ParseCsv(_txtIncludeKeywords.Text);
            _config.VpnExcludeKeywords = ParseCsv(_txtExcludeKeywords.Text);
            _config.GracePeriodSeconds = (int)_numGraceSeconds.Value;
            _config.ContinuousGuard = _chkContinuous.Checked;
            _config.ShowNotifications = _chkNotifications.Checked;
            ConfigManager.Save(_config);
        }

        private static List<string> ParseCsv(string text)
        {
            return (text ?? string.Empty)
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private void AddAppFromTextBox()
        {
            string norm = ProcessKiller.NormalizeProcessName(_txtNewApp.Text);
            if (string.IsNullOrEmpty(norm)) return;

            for (int i = 0; i < _chkApps.Items.Count; i++)
            {
                if (_chkApps.Items[i].ToString().Equals(norm, StringComparison.OrdinalIgnoreCase))
                {
                    _chkApps.SetItemChecked(i, true);
                    _txtNewApp.Clear();
                    return;
                }
            }

            _chkApps.Items.Add(norm, true);
            _txtNewApp.Clear();
            SaveAppsFromUi();
            AppendLog("Added AI process rule: " + norm);
        }

        private void RemoveSelectedApp()
        {
            int idx = _chkApps.SelectedIndex;
            if (idx < 0) return;
            string removed = _chkApps.Items[idx].ToString();
            _chkApps.Items.RemoveAt(idx);
            SaveAppsFromUi();
            AppendLog("Removed AI process rule: " + removed);
        }

        private void PickRunningProcess()
        {
            var running = ProcessKiller.GetRunningAppNames();
            using (var dlg = new Form
            {
                Text = "Select Running Process",
                Size = new Size(360, 440),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            })
            {
                var filterBox = new TextBox { Dock = DockStyle.Top };
                var listBox = new ListBox { Dock = DockStyle.Fill };
                var btnOk = new Button { Text = "Add Selected", Dock = DockStyle.Bottom, Height = 34, DialogResult = DialogResult.OK };

                Action populate = () =>
                {
                    string q = (filterBox.Text ?? string.Empty).Trim().ToLowerInvariant();
                    listBox.Items.Clear();
                    foreach (var n in running)
                    {
                        if (q.Length == 0 || n.ToLowerInvariant().Contains(q))
                            listBox.Items.Add(n);
                    }
                };
                populate();
                filterBox.TextChanged += (s, e) => populate();
                listBox.DoubleClick += (s, e) => { if (listBox.SelectedItem != null) dlg.DialogResult = DialogResult.OK; };

                dlg.Controls.Add(listBox);
                dlg.Controls.Add(btnOk);
                dlg.Controls.Add(filterBox);
                dlg.AcceptButton = btnOk;

                if (dlg.ShowDialog(this) == DialogResult.OK && listBox.SelectedItem != null)
                {
                    _txtNewApp.Text = listBox.SelectedItem.ToString();
                    AddAppFromTextBox();
                }
            }
        }

        private void ToggleArmed()
        {
            _config.Armed = !_config.Armed;
            ConfigManager.Save(_config);
            _menuArmed.Checked = _config.Armed;
            AppendLog(_config.Armed ? "Guard ARMED." : "Guard PAUSED.");
            EvaluateVpnState(false);
        }

        private void ManualKillNow()
        {
            var report = ProcessKiller.TerminateConfiguredApps(_config);
            if (report.TotalKilled > 0)
            {
                string summary = report.FormatSummary();
                AppendLog("Manual kill closed: " + summary);
                ShowBalloon("AI Apps Closed", "Closed: " + summary, ToolTipIcon.Warning);
            }
            else
            {
                AppendLog("Manual kill: no matching AI apps were running.");
                ShowBalloon("VPN AI Guard", "No monitored AI apps are currently running.", ToolTipIcon.Info);
            }
        }

        private void OnNetworkChanged(object sender, EventArgs e)
        {
            if (IsHandleCreated && !IsDisposed)
            {
                try { BeginInvoke(new Action(() => EvaluateVpnState(false))); } catch { }
            }
        }

        private void OnNetworkAvailabilityChanged(object sender, NetworkAvailabilityEventArgs e)
        {
            OnNetworkChanged(sender, EventArgs.Empty);
        }

        private void EvaluateVpnState(bool isStartup)
        {
            var status = VpnDetector.Inspect(_config);
            UpdateAdaptersListView(status);

            bool connected = status.IsConnected;

            if (!_hasInitialState || connected != _lastVpnConnected)
            {
                _hasInitialState = true;
                _lastVpnConnected = connected;

                if (connected)
                {
                    _disconnectedSinceUtc = null;
                    _killedForCurrentDisconnect = false;
                    AppendLog(string.Format("RedShield VPN CONNECTED via [{0}] ({1}).",
                        status.ActiveAdapterName, status.ActiveAdapterDescription));
                }
                else
                {
                    _disconnectedSinceUtc = DateTime.UtcNow;
                    _killedForCurrentDisconnect = false;
                    AppendLog("RedShield VPN DISCONNECTED!");
                }
            }

            if (connected)
            {
                _disconnectedSinceUtc = null;
                _killedForCurrentDisconnect = false;
            }
            else if (_config.Armed)
            {
                if (_disconnectedSinceUtc == null)
                {
                    _disconnectedSinceUtc = DateTime.UtcNow;
                }

                double elapsed = (DateTime.UtcNow - _disconnectedSinceUtc.Value).TotalSeconds;
                bool graceElapsed = isStartup || elapsed >= _config.GracePeriodSeconds;

                if (graceElapsed && (_config.ContinuousGuard || !_killedForCurrentDisconnect))
                {
                    var report = ProcessKiller.TerminateConfiguredApps(_config);
                    _killedForCurrentDisconnect = true;

                    if (report.TotalKilled > 0)
                    {
                        string summary = report.FormatSummary();
                        AppendLog("VPN OFF — Closed AI apps: " + summary);
                        ShowBalloon("RedShield VPN Disconnected", "Closed AI apps: " + summary, ToolTipIcon.Warning);
                    }
                }
            }

            UpdateVisualStatus(status);
        }

        private void UpdateVisualStatus(VpnStatusResult status)
        {
            ShieldState state;
            if (!_config.Armed)
            {
                state = ShieldState.Paused;
                _bannerPanel.BackColor = Color.FromArgb(120, 53, 15);
                _bannerTitle.Text = "Guard Paused";
                _bannerSubtitle.Text = status.IsConnected
                    ? "RedShield VPN is connected (" + status.ActiveAdapterName + ") — monitoring paused"
                    : "RedShield VPN is disconnected — monitoring paused";
                _btnToggleArm.Text = "Resume Guard";
                _trayIcon.Icon = _iconPaused;
                _trayIcon.Text = "VPN AI Guard — Paused";
                _menuStatus.Text = "Status: Guard Paused";
            }
            else if (status.IsConnected)
            {
                state = ShieldState.Connected;
                _bannerPanel.BackColor = Color.FromArgb(20, 83, 45);
                _bannerTitle.Text = "RedShield VPN Connected — AI Apps Allowed";
                _bannerSubtitle.Text = string.Format("Active tunnel: {0} ({1})",
                    status.ActiveAdapterName, status.ActiveAdapterDescription);
                _btnToggleArm.Text = "Pause Guard";
                _trayIcon.Icon = _iconConnected;
                _trayIcon.Text = TruncateTrayText("VPN AI Guard — Connected (" + status.ActiveAdapterName + ")");
                _menuStatus.Text = "VPN: Connected (" + status.ActiveAdapterName + ")";
            }
            else
            {
                state = ShieldState.Disconnected;
                _bannerPanel.BackColor = Color.FromArgb(127, 29, 29);
                _bannerTitle.Text = "RedShield VPN Disconnected — AI Apps Blocked";
                _bannerSubtitle.Text = _config.ContinuousGuard
                    ? "Any monitored AI app will be closed automatically until RedShield reconnects."
                    : "Monitored AI apps closed on disconnect.";
                _btnToggleArm.Text = "Pause Guard";
                _trayIcon.Icon = _iconDisconnected;
                _trayIcon.Text = "VPN AI Guard — VPN OFF (AI Blocked)";
                _menuStatus.Text = "VPN: DISCONNECTED (Blocking AI)";
            }

            Icon = state == ShieldState.Connected
                ? _iconConnected
                : (state == ShieldState.Disconnected ? _iconDisconnected : _iconPaused);
            _menuArmed.Checked = _config.Armed;
        }

        private static string TruncateTrayText(string text)
        {
            return text.Length <= 63 ? text : text.Substring(0, 60) + "...";
        }

        private void UpdateAdaptersListView(VpnStatusResult status)
        {
            if (_lvAdapters == null || _lvAdapters.IsDisposed) return;

            _lvAdapters.BeginUpdate();
            try
            {
                _lvAdapters.Items.Clear();
                foreach (var a in status.Adapters)
                {
                    var item = new ListViewItem(a.Name);
                    item.SubItems.Add(a.Description);
                    item.SubItems.Add(a.Status);
                    item.SubItems.Add(a.MatchReason);

                    if (a.IsUp && a.MatchesVpn)
                    {
                        item.BackColor = Color.FromArgb(220, 252, 231);
                    }
                    else if (a.MatchesVpn)
                    {
                        item.BackColor = Color.FromArgb(254, 249, 195);
                    }

                    _lvAdapters.Items.Add(item);
                }
            }
            finally
            {
                _lvAdapters.EndUpdate();
            }
        }

        private void AppendLog(string message)
        {
            if (_txtLog == null || _txtLog.IsDisposed) return;
            string line = string.Format("[{0:HH:mm:ss}] {1}{2}", DateTime.Now, message, Environment.NewLine);
            _txtLog.AppendText(line);
        }

        private void ShowBalloon(string title, string text, ToolTipIcon icon)
        {
            if (!_config.ShowNotifications || _trayIcon == null) return;
            _trayIcon.ShowBalloonTip(3500, title, text, icon);
        }

        private void RestoreFromTray()
        {
            ShowInTaskbar = true;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            EvaluateVpnState(false);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                ShowInTaskbar = false;
                if (!_shownMinimizeHint)
                {
                    _shownMinimizeHint = true;
                    ShowBalloon("VPN AI Guard is still running",
                        "Monitoring RedShield VPN in the system tray. Right-click the shield icon to exit.",
                        ToolTipIcon.Info);
                }
                return;
            }

            _pollTimer.Stop();
            NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
            NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }

            _iconConnected.Dispose();
            _iconDisconnected.Dispose();
            _iconPaused.Dispose();

            base.OnFormClosing(e);
        }
    }
}
