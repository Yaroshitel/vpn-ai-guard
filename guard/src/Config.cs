using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace VpnAiGuard
{
    public class AppRule
    {
        public string ProcessName { get; set; }
        public bool Enabled { get; set; }

        public AppRule() { }

        public AppRule(string processName, bool enabled = true)
        {
            ProcessName = processName;
            Enabled = enabled;
        }
    }

    public class GuardConfig
    {
        public bool Armed { get; set; }
        public bool ContinuousGuard { get; set; }
        public bool ShowNotifications { get; set; }
        public bool MatchNodeCliTools { get; set; }
        public int GracePeriodSeconds { get; set; }
        public int PollIntervalMs { get; set; }
        public List<AppRule> AiApps { get; set; }
        public List<string> NodeCliKeywords { get; set; }
        public List<string> VpnIncludeKeywords { get; set; }
        public List<string> VpnExcludeKeywords { get; set; }

        public static GuardConfig CreateDefault()
        {
            return new GuardConfig
            {
                Armed = true,
                ContinuousGuard = true,
                ShowNotifications = true,
                MatchNodeCliTools = true,
                GracePeriodSeconds = 2,
                PollIntervalMs = 1000,
                AiApps = new List<AppRule>
                {
                    new AppRule("Antigravity", true),
                    new AppRule("Claude", true),
                    new AppRule("codex", true),
                    new AppRule("Cursor", true),
                    new AppRule("ChatGPT", true),
                    new AppRule("Windsurf", true),
                    new AppRule("Perplexity", true),
                    new AppRule("DummyAiApp", true),
                    new AppRule("Copilot", false),
                    new AppRule("ollama", false),
                    new AppRule("LM Studio", false)
                },
                NodeCliKeywords = new List<string>
                {
                    "codex",
                    "claude-code",
                    "@anthropic-ai/claude"
                },
                // Pre-tuned for RedShield VPN (RedLink / sing-tun, WireGuard / AmneziaWG / Wintun, OpenVPN / TAP)
                VpnIncludeKeywords = new List<string>
                {
                    "redlink",
                    "redshield",
                    "sing-tun",
                    "wintun",
                    "tap-windows",
                    "wireguard",
                    "amnezia",
                    "awg",
                    "pnwg"
                },
                // Exclude local virtual/LAN VPN adapters such as Radmin VPN, Hyper-V, WSL
                VpnExcludeKeywords = new List<string>
                {
                    "radmin",
                    "hyper-v",
                    "wsl",
                    "loopback",
                    "vmware",
                    "virtualbox",
                    "vethernet"
                }
            };
        }
    }

    public static class ConfigManager
    {
        private const string StartupRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "VpnAiGuard";

        public static string ConfigDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "VpnAiGuard");
            }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(ConfigDir, "config.json"); }
        }

        public static GuardConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath);
                    var serializer = new JavaScriptSerializer();
                    var cfg = serializer.Deserialize<GuardConfig>(json);
                    if (cfg != null)
                    {
                        EnsureDefaults(cfg);
                        return cfg;
                    }
                }
            }
            catch
            {
                // Fall back to default config if corrupted
            }

            var defaults = GuardConfig.CreateDefault();
            Save(defaults);
            return defaults;
        }

        private static void EnsureDefaults(GuardConfig cfg)
        {
            var def = GuardConfig.CreateDefault();
            if (cfg.AiApps == null) cfg.AiApps = def.AiApps;
            bool hasDummy = false;
            foreach (var r in cfg.AiApps)
            {
                if (r != null && string.Equals(r.ProcessName, "DummyAiApp", StringComparison.OrdinalIgnoreCase))
                {
                    hasDummy = true;
                    break;
                }
            }
            if (!hasDummy)
            {
                cfg.AiApps.Add(new AppRule("DummyAiApp", true));
            }
            if (cfg.NodeCliKeywords == null) cfg.NodeCliKeywords = def.NodeCliKeywords;
            if (cfg.VpnIncludeKeywords == null || cfg.VpnIncludeKeywords.Count == 0) cfg.VpnIncludeKeywords = def.VpnIncludeKeywords;
            if (cfg.VpnExcludeKeywords == null) cfg.VpnExcludeKeywords = def.VpnExcludeKeywords;
            if (cfg.PollIntervalMs < 250) cfg.PollIntervalMs = 1000;
            if (cfg.GracePeriodSeconds < 0) cfg.GracePeriodSeconds = 0;
        }

        public static void Save(GuardConfig cfg)
        {
            try
            {
                Directory.CreateDirectory(ConfigDir);
                var serializer = new JavaScriptSerializer();
                string json = serializer.Serialize(cfg);
                File.WriteAllText(ConfigPath, json);
            }
            catch
            {
                // Ignore transient write errors
            }
        }

        public static bool IsRunAtStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(StartupValueName);
                    return val != null && !string.IsNullOrWhiteSpace(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetRunAtStartup(bool enable, string exePath)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        key.SetValue(StartupValueName, "\"" + exePath + "\" --minimized");
                    }
                    else
                    {
                        key.DeleteValue(StartupValueName, false);
                    }
                }
            }
            catch
            {
                // Ignore registry access issues
            }
        }
    }
}
