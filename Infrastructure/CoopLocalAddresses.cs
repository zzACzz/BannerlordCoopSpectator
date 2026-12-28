using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace CoopSpectator.Infrastructure
{
    /// <summary>Reads the IPv4 addresses of this PC's working network adapters for <see cref="CoopLocalAddressRule"/>.</summary>
    internal static class CoopLocalAddresses
    {
        internal static List<CoopLocalAddressRule.Local> Read()
        {
            var found = new List<CoopLocalAddressRule.Local>();
            try
            {
                foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up ||
                        adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;

                    foreach (UnicastIPAddressInformation entry in adapter.GetIPProperties().UnicastAddresses)
                    {
                        IPAddress address = entry.Address;
                        if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address))
                            continue;

                        byte[] bytes = address.GetAddressBytes();
                        if (bytes[0] == 169 && bytes[1] == 254)
                            continue; // an adapter with no address of its own

                        found.Add(new CoopLocalAddressRule.Local(address.ToString(), adapter.Name));
                    }
                }
            }
            catch (Exception ex)
            {
                // No list means no check: the server window then works as before.
                ModLogger.Info("CoopLocalAddresses: could not read the network adapters: " + ex.Message);
                found.Clear();
            }

            return found;
        }
    }
}
