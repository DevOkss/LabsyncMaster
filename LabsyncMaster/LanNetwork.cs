using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace LabsyncMaster
{
    public static class LanNetwork
    {
        public static List<string> GetLocalIPv4Addresses()
        {
            var result = new List<string>();
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up)
                    {
                        continue;
                    }
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }

                    foreach (var address in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (address.Address.AddressFamily != AddressFamily.InterNetwork)
                        {
                            continue;
                        }
                        var text = address.Address.ToString();
                        if (!result.Contains(text))
                        {
                            result.Add(text);
                        }
                    }
                }
            }
            catch
            {
            }

            if (result.Count == 0)
            {
                try
                {
                    result.AddRange(Dns.GetHostAddresses(Dns.GetHostName())
                        .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
                        .Select(a => a.ToString())
                        .Distinct());
                }
                catch
                {
                }
            }

            return result;
        }

        public static string GetPreferredAddress()
        {
            var addresses = GetLocalIPv4Addresses();
            return addresses.FirstOrDefault() ?? "127.0.0.1";
        }
    }
}
