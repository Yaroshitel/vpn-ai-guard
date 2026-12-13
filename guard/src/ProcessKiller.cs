using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;

namespace VpnAiGuard
{
    public class KillReport
    {
        public Dictionary<string, int> KilledByName { get; private set; }
        public List<string> Errors { get; private set; }

        public KillReport()
        {
            KilledByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Errors = new List<string>();
        }

        public int TotalKilled
        {
            get { return KilledByName.Values.Sum(); }
        }

        public void RecordKill(string name)
        {
            int count;
            if (KilledByName.TryGetValue(name, out count))
            {
                KilledByName[name] = count + 1;
            }
            else
            {
                KilledByName[name] = 1;
            }
        }

        public string FormatSummary()
        {
            if (KilledByName.Count == 0) return string.Empty;
            var parts = KilledByName.Select(kv =>
                kv.Value > 1 ? string.Format("{0} ({1})", kv.Key, kv.Value) : kv.Key);
            return string.Join(", ", parts);
        }
    }

    public static class ProcessKiller
    {
        public static string NormalizeProcessName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string trimmed = raw.Trim();
            if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - 4);
            }
            return trimmed;
        }

        public static KillReport TerminateConfiguredApps(GuardConfig config)
        {
            var report = new KillReport();
            int selfPid = Process.GetCurrentProcess().Id;

            var targetNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (config.AiApps != null)
            {
                foreach (var rule in config.AiApps)
                {
                    if (rule != null && rule.Enabled)
                    {
                        string norm = NormalizeProcessName(rule.ProcessName);
                        if (!string.IsNullOrEmpty(norm) &&
                            !norm.Equals("VpnAiGuard", StringComparison.OrdinalIgnoreCase))
                        {
                            targetNames.Add(norm);
                        }
                    }
                }
            }

            if (targetNames.Count > 0)
            {
                Process[] allProcesses;
                try
                {
                    allProcesses = Process.GetProcesses();
                }
                catch
                {
                    allProcesses = new Process[0];
                }

                foreach (var proc in allProcesses)
                {
                    try
                    {
                        if (proc.Id == selfPid) continue;
                        string pname = proc.ProcessName;
                        if (targetNames.Contains(pname))
                        {
                            try
                            {
                                proc.Kill();
                                report.RecordKill(pname);
                            }
                            catch (Exception ex)
                            {
                                report.Errors.Add(pname + " (" + proc.Id + "): " + ex.Message);
                            }
                        }
                    }
                    catch
                    {
                        // Process may have exited between enumeration and access
                    }
                    finally
                    {
                        try { proc.Dispose(); } catch { }
                    }
                }
            }

            if (config.MatchNodeCliTools && config.NodeCliKeywords != null && config.NodeCliKeywords.Count > 0)
            {
                KillMatchingNodeCliProcesses(config.NodeCliKeywords, selfPid, report);
            }

            return report;
        }

        private static void KillMatchingNodeCliProcesses(List<string> keywords, int selfPid, KillReport report)
        {
            var loweredKeywords = keywords
                .Where(k => !string.IsNullOrWhiteSpace(k))
                .Select(k => k.Trim().ToLowerInvariant())
                .ToList();

            if (loweredKeywords.Count == 0) return;

            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name = 'node.exe'"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        try
                        {
                            object pidObj = obj["ProcessId"];
                            object cmdObj = obj["CommandLine"];
                            if (pidObj == null || cmdObj == null) continue;

                            int pid = Convert.ToInt32(pidObj);
                            if (pid == selfPid) continue;

                            string cmdLower = cmdObj.ToString().ToLowerInvariant();
                            string matchedKw = loweredKeywords.FirstOrDefault(kw => cmdLower.Contains(kw));
                            if (matchedKw != null)
                            {
                                try
                                {
                                    using (var proc = Process.GetProcessById(pid))
                                    {
                                        proc.Kill();
                                        report.RecordKill("node:" + matchedKw);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    report.Errors.Add("node:" + matchedKw + " (" + pid + "): " + ex.Message);
                                }
                            }
                        }
                        finally
                        {
                            obj.Dispose();
                        }
                    }
                }
            }
            catch
            {
                // Ignore WMI transient failures
            }
        }

        public static List<string> GetRunningAppNames()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        if (!string.IsNullOrWhiteSpace(p.ProcessName) &&
                            !p.ProcessName.Equals("VpnAiGuard", StringComparison.OrdinalIgnoreCase) &&
                            !p.ProcessName.Equals("svchost", StringComparison.OrdinalIgnoreCase) &&
                            !p.ProcessName.Equals("Idle", StringComparison.OrdinalIgnoreCase) &&
                            !p.ProcessName.Equals("System", StringComparison.OrdinalIgnoreCase))
                        {
                            names.Add(p.ProcessName);
                        }
                    }
                    catch { }
                    finally
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
            }
            catch { }

            var list = names.ToList();
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }
    }
}
