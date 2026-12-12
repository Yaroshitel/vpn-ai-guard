using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;

namespace VpnAiGuard
{
    public class AdapterSnapshot
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public string Status { get; set; }
        public bool IsUp { get; set; }
        public bool MatchesVpn { get; set; }
        public string MatchReason { get; set; }
    }

    public class VpnStatusResult
    {
        public bool IsConnected { get; set; }
        public string ActiveAdapterName { get; set; }
        public string ActiveAdapterDescription { get; set; }
        public List<AdapterSnapshot> Adapters { get; set; }

        public VpnStatusResult()
        {
            Adapters = new List<AdapterSnapshot>();
        }
    }

    public static class VpnDetector
    {
        public static VpnStatusResult Inspect(GuardConfig config)
        {
            var result = new VpnStatusResult();
            NetworkInterface[] interfaces;

            try
            {
                interfaces = NetworkInterface.GetAllNetworkInterfaces();
            }
            catch
            {
                return result;
            }

            foreach (var ni in interfaces)
            {
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                string name = ni.Name ?? string.Empty;
                string desc = ni.Description ?? string.Empty;
                string combined = (name + " " + desc).ToLowerInvariant();
                bool isUp = ni.OperationalStatus == OperationalStatus.Up;

                string excludedBy = FindKeywordMatch(combined, config.VpnExcludeKeywords);
                string includedBy = excludedBy == null ? FindKeywordMatch(combined, config.VpnIncludeKeywords) : null;

                bool matches = excludedBy == null && includedBy != null;
                string reason = excludedBy != null
                    ? "Excluded (" + excludedBy + ")"
                    : (includedBy != null ? "Matched (" + includedBy + ")" : "Not VPN");

                result.Adapters.Add(new AdapterSnapshot
                {
                    Name = name,
                    Description = desc,
                    Status = ni.OperationalStatus.ToString(),
                    IsUp = isUp,
                    MatchesVpn = matches,
                    MatchReason = reason
                });

                if (isUp && matches && !result.IsConnected)
                {
                    result.IsConnected = true;
                    result.ActiveAdapterName = name;
                    result.ActiveAdapterDescription = desc;
                }
            }

            return result;
        }

        private static string FindKeywordMatch(string haystackLower, List<string> keywords)
        {
            if (keywords == null) return null;
            foreach (string raw in keywords)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string kw = raw.Trim().ToLowerInvariant();
                if (haystackLower.Contains(kw))
                {
                    return raw.Trim();
                }
            }
            return null;
        }
    }
}
