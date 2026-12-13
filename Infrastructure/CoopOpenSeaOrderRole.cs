using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    // A possession-scoped binding. Client projection touches managed role fields
    // only; server formation ownership uses the original AI handover setter.
    internal sealed class CoopOpenSeaOrderRole
    {
        private static readonly FieldInfo GeneralFlag = RequireField(typeof(Team), "<IsPlayerGeneral>k__BackingField", typeof(bool));
        private static readonly FieldInfo SergeantFlag = RequireField(typeof(Team), "<IsPlayerSergeant>k__BackingField", typeof(bool));
        private static readonly FieldInfo PlayerOwner = RequireField(typeof(Formation), "_playerOwner", typeof(Agent));
        private readonly Team _team;
        private readonly OrderController _controller;
        private readonly Agent _previousControllerOwner, _previousGeneral;
        private readonly bool _previousGeneralFlag, _previousSergeantFlag, _previousRemote;
        private readonly bool _general;
        private readonly bool _ownsTeamRole;
        private readonly Dictionary<Formation, Agent> _previousOwners = new Dictionary<Formation, Agent>();
        private bool _released;

        internal Agent Agent { get; }
        internal Team Team => _team;
        internal OrderController Controller => _controller;
        internal int[] FormationIndices { get; }
        internal bool IsGeneral => _general;
        internal bool OwnsTeamRole => _ownsTeamRole;

        internal CoopOpenSeaOrderRole(Team team, Agent agent, int[] indices, bool general, bool authoritative,
            bool ownsTeamRole = true)
        {
            if (team == null || agent == null || !ReferenceEquals(agent.Team, team) || indices == null || indices.Length == 0)
                throw new ArgumentException("A naval role requires its exact agent, team and authorized formations.");
            _team = team; Agent = agent; FormationIndices = (int[])indices.Clone(); _general = general;
            _ownsTeamRole = ownsTeamRole;
            _controller = team.PlayerOrderController ?? throw new InvalidOperationException("The naval player controller is missing.");
            _previousControllerOwner = _controller.Owner; _previousGeneral = team.GeneralAgent;
            _previousGeneralFlag = team.IsPlayerGeneral; _previousSergeantFlag = team.IsPlayerSergeant;
            _previousRemote = agent.CanLeadFormationsRemotely;
            var formations = indices.Select(index => team.FormationsIncludingEmpty.Single(f => f.Index == index && ReferenceEquals(f.Team, team))).ToArray();
            if (formations.Distinct().Count() != indices.Length) throw new ArgumentException("Duplicate naval role formations.");
            try
            {
                foreach (var formation in formations)
                {
                    _previousOwners.Add(formation, formation.PlayerOwner);
                    SetOwner(formation, agent, authoritative);
                }
                if (_ownsTeamRole)
                {
                    GeneralFlag.SetValue(team, general); SergeantFlag.SetValue(team, !general);
                    if (general) team.GeneralAgent = agent;
                    _controller.Owner = agent;
                }
                agent.SetCanLeadFormationsRemotely(true);
            }
            catch (Exception failure)
            {
                try { Release(authoritative); }
                catch (Exception cleanup) { throw new AggregateException(failure, cleanup); }
                throw;
            }
        }

        internal void Release(bool authoritative)
        {
            if (_released) return;
            _released = true;
            List<Exception> failures = null;
            foreach (var pair in _previousOwners)
            {
                try
                {
                    if (ReferenceEquals(pair.Key.PlayerOwner, Agent)) SetOwner(pair.Key, pair.Value, authoritative);
                }
                catch (Exception failure)
                {
                    // The original setter writes PlayerOwner before its AI
                    // handover. Continue releasing the other formations and
                    // managed role state, then report the native failure.
                    if (failures == null) failures = new List<Exception>();
                    failures.Add(failure);
                }
            }
            if (_ownsTeamRole)
            {
                if (ReferenceEquals(_controller.Owner, Agent)) _controller.Owner = _previousControllerOwner;
                if (_general && ReferenceEquals(_team.GeneralAgent, Agent)) _team.GeneralAgent = _previousGeneral;
                if (_team.IsPlayerGeneral == _general && _team.IsPlayerSergeant == !_general)
                {
                    GeneralFlag.SetValue(_team, _previousGeneralFlag);
                    SergeantFlag.SetValue(_team, _previousSergeantFlag);
                }
            }
            if (Agent.CanLeadFormationsRemotely) Agent.SetCanLeadFormationsRemotely(_previousRemote);
            if (failures != null) throw new AggregateException("Naval formation ownership cleanup failed.", failures);
        }

        internal static OrderController[] CreateClientControllers(Mission mission, Team team, Type nativeController)
        {
            var constructor = nativeController?.GetConstructor(new[] { typeof(Mission), typeof(Team), typeof(Agent) });
            if (constructor == null || !typeof(OrderController).IsAssignableFrom(nativeController))
                throw new MissingMethodException("The original naval order-controller constructor is unavailable.");
            bool wasGeneral = team.IsPlayerGeneral;
            try
            {
                // Original OrderController ctor otherwise assigns PlayerOwner=null,
                // which calls SetControlledByAI. No such client simulation side effect.
                GeneralFlag.SetValue(team, false);
                return new[] { (OrderController)constructor.Invoke(new object[] { mission, team, null }),
                    (OrderController)constructor.Invoke(new object[] { mission, team, null }) };
            }
            finally { GeneralFlag.SetValue(team, wasGeneral); }
        }

        // The original OrderController constructor hands every formation of a
        // player-general team to the new controller's owner.
        internal static void EnsureOwnedController(Team team, Agent agent)
        {
            bool wasGeneral = team.IsPlayerGeneral;
            try
            {
                GeneralFlag.SetValue(team, false);
                team.GetOrderControllerOf(agent);
            }
            finally { GeneralFlag.SetValue(team, wasGeneral); }
        }

        private static void SetOwner(Formation formation, Agent agent, bool authoritative)
        {
            if (authoritative) formation.PlayerOwner = agent;
            else PlayerOwner.SetValue(formation, agent);
        }

        private static FieldInfo RequireField(Type type, string name, Type expected)
        {
            var field = AccessTools.DeclaredField(type, name);
            if (field?.FieldType != expected) throw new MissingFieldException(type.FullName, name);
            return field;
        }
    }
}
