using System;
using System.Diagnostics;
using CoopSpectator.Infrastructure;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Campaign
{
    // Collects the host's left-side campaign messages for the map replica.
    internal static class CoopCampaignMapFeedCapture
    {
        private static readonly CoopCampaignMapFeedBuffer Buffer = new CoopCampaignMapFeedBuffer();
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static bool _hooked;

        internal static void EnsureHooked()
        {
            if (_hooked) return;
            _hooked = true;
            InformationManager.DisplayMessageInternal += OnMessage;
        }

        internal static CoopCampaignMapFeedEntry[] Capture() => Buffer.Capture(Clock.ElapsedMilliseconds);

        private static void OnMessage(InformationMessage message)
        {
            try
            {
                // Only the campaign map is mirrored; a line shown to this
                // process as a network client is never sent back.
                if (message == null || GameNetwork.IsClient || Mission.Current != null ||
                    TaleWorlds.CampaignSystem.Campaign.Current == null) return;
                Buffer.Add(message.Information, message.Color.ToUnsignedInteger(), Clock.ElapsedMilliseconds);
            }
            catch (Exception) { }
        }
    }
}
