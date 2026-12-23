using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PhoneInput
{
    internal sealed class NetworkOption
    {
        public string InterfaceName;
        public string Address;
        public int Score;

        public string Label
        {
            get { return InterfaceName + " · " + Address; }
        }
    }

    internal static class NetworkHelper
    {
        private static readonly string[] ExcludedKeywords = new string[]
        {
            "vethernet", "hyper-v", "wsl", "docker", "loopback", "tailscale", "zerotier",
            "wireguard", "openvpn", "nordlynx", "tap-windows", "wintun", "vpn", "anyconnect",
            "globalprotect", "easyconnect", "sangfor", "vmware", "virtualbox", "vbox",
            "npcap", "bluetooth", "hamachi", "radmin", "clash", "mihomo", "sing-box",
            "isatap", "teredo", "6to4", "kernel debugger", "wan miniport"
        };

        public static List<NetworkOption> GetCandidates()
        {
            List<NetworkOption> result = new List<NetworkOption>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            NetworkInterface[] adapters;

            try
            {
                adapters = NetworkInterface.GetAllNetworkInterfaces();
            }
            catch
            {
                return result;
            }

            foreach (NetworkInterface adapter in adapters)
            {
                try
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up)
                    {
                        continue;
                    }

                    NetworkInterfaceType type = adapter.NetworkInterfaceType;
                    if (type == NetworkInterfaceType.Loopback || type == NetworkInterfaceType.Tunnel ||
                        type == NetworkInterfaceType.Ppp)
                    {
                        continue;
                    }

                    string name = (adapter.Name ?? string.Empty).Trim();
                    string description = adapter.Description ?? string.Empty;
                    string identity = (name + " " + description).ToLowerInvariant();

                    bool excluded = false;
                    for (int i = 0; i < ExcludedKeywords.Length; i++)
                    {
                        if (identity.IndexOf(ExcludedKeywords[i], StringComparison.Ordinal) >= 0)
                        {
                            excluded = true;
                            break;
                        }
                    }
                    if (excluded)
                    {
                        continue;
                    }

                    IPInterfaceProperties properties = adapter.GetIPProperties();
                    bool hasGateway = false;
                    foreach (GatewayIPAddressInformation gateway in properties.GatewayAddresses)
                    {
                        if (gateway.Address != null &&
                            gateway.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !gateway.Address.Equals(IPAddress.Any))
                        {
                            hasGateway = true;
                            break;
                        }
                    }

                    foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
                    {
                        if (unicast.Address.AddressFamily != AddressFamily.InterNetwork)
                        {
                            continue;
                        }

                        IPAddress ip = unicast.Address;
                        string address = ip.ToString();
                        if (IPAddress.IsLoopback(ip) || address == "0.0.0.0" || address.StartsWith("169.254.", StringComparison.Ordinal))
                        {
                            continue;
                        }
                        if (!seen.Add(address))
                        {
                            continue;
                        }

                        int score = hasGateway ? 60 : 0;
                        if (type == NetworkInterfaceType.Wireless80211)
                        {
                            score += 30;
                        }
                        else if (type == NetworkInterfaceType.Ethernet ||
                                 type == NetworkInterfaceType.GigabitEthernet ||
                                 type == NetworkInterfaceType.FastEthernetT ||
                                 type == NetworkInterfaceType.FastEthernetFx)
                        {
                            score += 24;
                        }
                        else
                        {
                            score += 4;
                        }

                        if (IsPrivate(ip))
                        {
                            score += 40;
                        }
                        if (IsCgnat(ip))
                        {
                            score -= 90;
                        }

                        result.Add(new NetworkOption
                        {
                            InterfaceName = string.IsNullOrEmpty(name) ? "网络" : name,
                            Address = address,
                            Score = score
                        });
                    }
                }
                catch
                {
                    // A virtual or half-initialized adapter should not stop discovery.
                }
            }

            return result
                .OrderByDescending(o => o.Score)
                .ThenBy(o => o.InterfaceName, StringComparer.CurrentCulture)
                .ThenBy(o => o.Address, StringComparer.Ordinal)
                .ToList();
        }

        private static bool IsPrivate(IPAddress ip)
        {
            byte[] b = ip.GetAddressBytes();
            if (b.Length != 4)
            {
                return false;
            }
            return b[0] == 10 ||
                   (b[0] == 172 && b[1] >= 16 && b[1] <= 31) ||
                   (b[0] == 192 && b[1] == 168);
        }

        private static bool IsCgnat(IPAddress ip)
        {
            byte[] b = ip.GetAddressBytes();
            return b.Length == 4 && b[0] == 100 && b[1] >= 64 && b[1] <= 127;
        }
    }
}
