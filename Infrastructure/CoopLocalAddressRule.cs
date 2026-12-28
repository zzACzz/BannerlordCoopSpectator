using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace CoopSpectator.Infrastructure
{
    /// <summary>
    /// A host in VPN mode types the address the server tells players to connect to. When this PC
    /// does not have that address nobody can reach the server, and nothing says why (two-PC run of
    /// 2026-12-27: three joins lost). This rule only compares; the caller reads the adapters.
    /// </summary>
    internal static class CoopLocalAddressRule
    {
        internal const int ListedAddresses = 4;

        internal struct Local
        {
            internal string Address;
            internal string Adapter;

            internal Local(string address, string adapter)
            {
                Address = address;
                Adapter = adapter;
            }
        }

        internal enum Verdict
        {
            /// <summary>A name, an IPv6 address, or no adapter list: nothing to compare with.</summary>
            NotChecked,
            Own,
            Foreign
        }

        internal static Verdict Check(string typed, IList<Local> locals)
        {
            if (locals == null || locals.Count == 0 || !TryParseIpv4(typed, out IPAddress wanted))
                return Verdict.NotChecked;

            foreach (Local local in locals)
            {
                if (TryParseIpv4(local.Address, out IPAddress own) && own.Equals(wanted))
                    return Verdict.Own;
            }

            return Verdict.Foreign;
        }

        internal static string ForeignText(string typed, IList<Local> locals)
        {
            var text = new StringBuilder("This PC has no address ").Append((typed ?? string.Empty).Trim()).Append(". Its addresses: ");
            int listed = 0;
            if (locals != null)
            {
                foreach (Local local in locals)
                {
                    if (listed == ListedAddresses)
                        break;
                    if (listed > 0)
                        text.Append(", ");
                    text.Append(local.Address);
                    if (!string.IsNullOrWhiteSpace(local.Adapter))
                        text.Append(" (").Append(local.Adapter.Trim()).Append(')');
                    listed++;
                }
            }

            return text.Append(". Enter the one from your VPN.").ToString();
        }

        // Four dotted numbers only: IPAddress.TryParse also takes "10.1" or "7" and would turn a name-like text into an address.
        private static bool TryParseIpv4(string text, out IPAddress address)
        {
            address = null;
            string trimmed = (text ?? string.Empty).Trim();
            return trimmed.Split('.').Length == 4 &&
                   IPAddress.TryParse(trimmed, out address) &&
                   address.AddressFamily == AddressFamily.InterNetwork;
        }
    }
}
