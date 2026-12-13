using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace DummyAiApp
{
    internal class TesterForm : Form
    {
        private readonly DateTime _startedAt;
        private readonly Timer _timer;
        private readonly Label _lblUptime;
        private readonly Label _lblStatus;
        private int _tickCount;

        public TesterForm()
        {
            _startedAt = DateTime.Now;

            Text = "Dummy AI App — Safe Kill-Switch Tester";
            Size = new Size(480, 340);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Color.FromArgb(15, 23, 42);
            ForeColor = Color.FromArgb(241, 245, 249);

            var proc = Process.GetCurrentProcess();

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = Color.FromArgb(20, 83, 45),
                Padding = new Padding(16, 12, 16, 12)
            };

            _lblStatus = new Label
            {
                Text = "● ALIVE — Waiting for VPN AI Guard",
                Font = new Font("Segoe UI Semibold", 12.5f),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(16, 12)
            };

            var lblMeta = new Label
            {
                Text = string.Format("Process: {0}.exe   |   PID: {1}   |   Offline (0 network access)",
                    proc.ProcessName, proc.Id),
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(187, 247, 208),
                AutoSize = true,
                Location = new Point(18, 44)
            };

            header.Controls.Add(_lblStatus);
            header.Controls.Add(lblMeta);

            _lblUptime = new Label
            {
                Text = "Running for: 00:00:00",
                Font = new Font("Consolas", 14f, FontStyle.Bold),
                ForeColor = Color.FromArgb(56, 189, 248),
                AutoSize = true,
                Location = new Point(20, 94)
            };

            var lblGuideTitle = new Label
            {
                Text = "How to safely test your RedShield kill switch:",
                Font = new Font("Segoe UI Semibold", 9.5f),
                ForeColor = Color.FromArgb(226, 232, 240),
                AutoSize = true,
                Location = new Point(20, 134)
            };

            var lblGuide = new Label
            {
                Text =
                    "1. Close your real AI apps first (Antigravity, Claude, Codex, etc.).\r\n" +
                    "2. Keep VpnAiGuard running (Green Shield) with 'DummyAiApp' checked.\r\n" +
                    "3. Disconnect RedShield VPN — this window should close automatically\r\n" +
                    "   after your grace period (default 2s) and appear in the Activity Log.\r\n" +
                    "4. Try reopening DummyAiApp while VPN is off to verify Continuous Guard.",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(203, 213, 225),
                Location = new Point(20, 160),
                Size = new Size(430, 105)
            };

            var btnClose = new Button
            {
                Text = "Close Manually",
                Size = new Size(120, 30),
                Location = new Point(328, 262),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) => Close();

            Controls.Add(header);
            Controls.Add(_lblUptime);
            Controls.Add(lblGuideTitle);
            Controls.Add(lblGuide);
            Controls.Add(btnClose);

            _timer = new Timer { Interval = 500 };
            _timer.Tick += (s, e) =>
            {
                _tickCount++;
                var elapsed = DateTime.Now - _startedAt;
                _lblUptime.Text = string.Format("Running for: {0:00}:{1:00}:{2:00}",
                    (int)elapsed.TotalHours, elapsed.Minutes, elapsed.Seconds);
                string dot = (_tickCount % 2 == 0) ? "●" : "○";
                _lblStatus.Text = dot + " ALIVE — Waiting for VPN AI Guard";
            };
            _timer.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _timer.Stop();
            base.OnFormClosing(e);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TesterForm());
        }
    }
}
