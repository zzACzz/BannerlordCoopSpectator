#if !COOPSPECTATOR_DEDICATED
using System;
using System.Linq;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.MissionBehaviors
{
    internal sealed partial class CoopOpenSeaDuelClient
    {
        private CoopOpenSeaOrderAuthority _orderAuthority;
        private Agent _orderAuthorityAgent;

        private void HandleOrderAuthority(GameNetworkMessage raw)
        {
            var state = (CoopOpenSeaOrderAuthority)raw;
            if (!GameNetwork.IsClient || !ReferenceEquals(Mission.Current, Mission) || state?.IsValid() != true ||
                state.OpeningId != _openingId || state.Revision <= (_orderAuthority?.Revision ?? 0) ||
                (_orderAuthority != null && state.Phase < _orderAuthority.Phase)) return;
            _orderAuthority = state;
            _orderAuthorityAgent = null;
        }

        internal bool TryGetOrderAuthority(out Agent agent, out CoopOpenSeaOrderAuthority authority)
        {
            authority = _orderAuthority;
            var peer = GameNetwork.MyPeer;
            var missionPeer = peer?.GetComponent<MissionPeer>();
            agent = missionPeer?.ControlledAgent;
            // Raid ships follow the native landing plan. Phase and H start still use the server stamp.
            if (_isRaid || !GameNetwork.IsClient || !ReferenceEquals(Mission.Current, Mission) || !_readySent || Mission.MissionEnded ||
                _deploymentPresentationFailed || _fleetAssignmentFailed || _fleetAssignmentRevision <= 0 ||
                authority == null || authority.Role == 0 || peer?.IsSynchronized != true ||
                agent?.IsActive() != true || agent.Index != authority.OwnerIndex || !ReferenceEquals(agent, Mission.MainAgent) ||
                !ReferenceEquals(agent.Team, missionPeer.Team) || !ReferenceEquals(agent.Team, Mission.PlayerTeam) ||
                agent.Team.Side != authority.Side || (_orderAuthorityAgent != null && !ReferenceEquals(_orderAuthorityAgent, agent)) ||
                !ReferenceEquals(agent.Team, authority.Side == BattleSideEnum.Attacker ? Mission.AttackerTeam : Mission.DefenderTeam)) return false;
            var state = authority;
            bool ready = _ships.All(ship => ship.Removed || ship.InReserve || (LiveReplica(ship) && ship.Revision > 0)) &&
                state.Formations.All(index => _ships.Any(ship => CurrentReplicaFormation(ship) is Formation formation &&
                    formation.Team.Side == state.Side && formation.Index == index));
            if (ready) _orderAuthorityAgent = agent;
            return ready;
        }
    }
}
#endif
