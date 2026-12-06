using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CoopSpectator.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    // Input adapter for the original naval allocator. It never selects a ship,
    // creates an agent or treats supply/removal of a physical agent as a casualty.
    internal sealed class CoopOpenSeaTroopSupplier : IMissionTroopSupplier
    {
        private readonly ReadOnlyCollection<CoopOpenSeaTroopOrigin> _troops;
        private readonly BasicCharacterObject _general;
        private readonly bool _isPlayerSide;
        private int _supplied;

        internal BattleSideEnum Side { get; }
        internal IReadOnlyList<CoopOpenSeaTroopOrigin> Troops => _troops;
        public int NumRemovedTroops { get; private set; }
        public int NumTroopsNotSupplied => _troops.Count - _supplied;
        public bool AnyTroopRemainsToBeSupplied => _supplied < _troops.Count;

        internal CoopOpenSeaTroopSupplier(BattleSideEnum side, bool isPlayerSide,
            IEnumerable<CoopOpenSeaDuelCrew> crew, uint color, uint color2, Banner banner,
            BasicCharacterObject general)
            : this(side, isPlayerSide, crew, color, color2, banner, general, null)
        { }

        internal CoopOpenSeaTroopSupplier(BattleSideEnum side, bool isPlayerSide,
            IEnumerable<CoopOpenSeaDuelCrew> crew, uint color, uint color2, Banner banner,
            BasicCharacterObject general, IReadOnlyList<string> entryOrder)
        {
            if (side != BattleSideEnum.Attacker && side != BattleSideEnum.Defender)
                throw new ArgumentOutOfRangeException(nameof(side));
            var members = (crew ?? throw new ArgumentNullException(nameof(crew))).ToArray();
            if (members.Any(member => member == null || member.Side != side || member.Entry == null ||
                    string.IsNullOrWhiteSpace(member.Entry.EntryId) ||
                    !(member.Character is CoopOpenSeaTroopCharacter character) || character.EntryId != member.Entry.EntryId ||
                    character.IsHero != member.Entry.IsHero || character.IsPlayerCharacter != member.Entry.IsPlayerCharacter ||
                    (character.IsPlayerCharacter && !isPlayerSide) ||
                    member.Entry.Count <= member.Entry.WoundedCount || member.Entry.WoundedCount < 0 ||
                    (member.Entry.IsHero && member.Entry.Count != 1)) ||
                members.Select(member => member.Entry.EntryId).Distinct(StringComparer.OrdinalIgnoreCase).Count() != members.Length ||
                (general != null && !members.Any(member => ReferenceEquals(member.Character, general))))
                throw new ArgumentException("The naval supplier requires unique healthy entries from its exact side and general.");

            Side = side;
            _isPlayerSide = isPlayerSide;
            _general = general;
            var troops = new List<CoopOpenSeaTroopOrigin>();
            foreach (var member in members)
                for (int ordinal = 0; ordinal < member.Entry.Count - member.Entry.WoundedCount; ordinal++)
                    troops.Add(new CoopOpenSeaTroopOrigin(member, ordinal, isPlayerSide, color, color2, banner,
                        () => NumRemovedTroops++));
            _troops = (entryOrder == null ? troops : OrderCapturedTroops(troops, entryOrder)).AsReadOnly();
        }

        private static List<CoopOpenSeaTroopOrigin> OrderCapturedTroops(List<CoopOpenSeaTroopOrigin> troops,
            IReadOnlyList<string> entryOrder)
        {
            var byEntry = troops.GroupBy(troop => troop.EntryId, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => new Queue<CoopOpenSeaTroopOrigin>(group), StringComparer.Ordinal);
            var ordered = new List<CoopOpenSeaTroopOrigin>(entryOrder.Count);
            foreach (string entryId in entryOrder)
            {
                if (!byEntry.TryGetValue(entryId, out var available) || available.Count == 0)
                    throw new InvalidOperationException("The captured raid order exceeds the protected crew entries.");
                ordered.Add(available.Dequeue());
            }
            return ordered;
        }

        public IAgentOriginBase SupplyOneTroop() => AnyTroopRemainsToBeSupplied ? _troops[_supplied++] : null;

        public IEnumerable<IAgentOriginBase> SupplyTroops(int numberToAllocate)
        {
            if (numberToAllocate <= 0 || !AnyTroopRemainsToBeSupplied)
                return Array.Empty<IAgentOriginBase>();
            var result = new IAgentOriginBase[Math.Min(numberToAllocate, NumTroopsNotSupplied)];
            for (int index = 0; index < result.Length; index++) result[index] = SupplyOneTroop();
            return result;
        }

        public IEnumerable<IAgentOriginBase> GetAllTroops() => _troops;
        public BasicCharacterObject GetGeneralCharacter() => _general;
        public int GetNumberOfPlayerControllableTroops() => _isPlayerSide ? _troops.Count : 0;
    }

    internal sealed class CoopOpenSeaTroopOrigin : IAgentOriginBase
    {
        internal enum RemovalOutcome { None, Wounded, Killed, Routed }

        private readonly IAgentOriginBase _presentation;
        private readonly Action _onTerminalOutcome;
        internal CoopOpenSeaDuelCrew Crew { get; }
        internal string EntryId { get; }
        internal int Ordinal { get; }
        internal RemovalOutcome Outcome { get; private set; }
        internal bool IsOrderRetreat { get; private set; }
        internal float? LastHealth { get; private set; }
        internal event Action<CoopOpenSeaTroopOrigin> TerminalOutcome;

        internal CoopOpenSeaTroopOrigin(CoopOpenSeaDuelCrew crew, int ordinal, bool isPlayerSide,
            uint color, uint color2, Banner banner, Action onTerminalOutcome)
        {
            Crew = crew ?? throw new ArgumentNullException(nameof(crew));
            if (ordinal < 0 || ordinal >= crew.Entry.Count - crew.Entry.WoundedCount)
                throw new ArgumentOutOfRangeException(nameof(ordinal));
            EntryId = crew.Entry.EntryId;
            Ordinal = ordinal;
            _onTerminalOutcome = onTerminalOutcome ?? throw new ArgumentNullException(nameof(onTerminalOutcome));
            string troopId = string.IsNullOrEmpty(crew.Entry.OriginalCharacterId)
                ? crew.Entry.CharacterId : crew.Entry.OriginalCharacterId;
            int seed = 17;
            unchecked
            {
                foreach (char value in EntryId + "|" + troopId + "|" + (crew.Entry.SideId ?? crew.Side.ToString()))
                    seed = seed * 31 + value;
                seed = seed * 31 + ordinal;
            }
            _presentation = new ExactCampaignSnapshotAgentOrigin(null, crew.Character, EntryId, troopId,
                crew.Side, isPlayerSide, color, color2, banner, seed);
            LastHealth = crew.Entry.CurrentHitPoints > 0 ? (float?)crew.Entry.CurrentHitPoints : null;
        }

        public bool IsUnderPlayersCommand => _presentation.IsUnderPlayersCommand;
        public bool IsInSameArmyAsPlayer => _presentation.IsInSameArmyAsPlayer;
        public uint FactionColor => _presentation.FactionColor;
        public uint FactionColor2 => _presentation.FactionColor2;
        public IBattleCombatant BattleCombatant => _presentation.BattleCombatant;
        public int UniqueSeed => _presentation.UniqueSeed;
        public int Seed => _presentation.Seed;
        public Banner Banner => _presentation.Banner;
        public BasicCharacterObject Troop => _presentation.Troop;
        public bool HasThrownWeapon => _presentation.HasThrownWeapon;
        public bool HasHeavyArmor => _presentation.HasHeavyArmor;
        public bool HasShield => _presentation.HasShield;
        public bool HasSpear => _presentation.HasSpear;
        public TroopTraitsMask GetTraitsMask() => _presentation.GetTraitsMask();
        public void SetBanner(Banner banner) => _presentation.SetBanner(banner);

        public void SetWounded() => SetOutcome(RemovalOutcome.Wounded, false);
        public void SetKilled() => SetOutcome(RemovalOutcome.Killed, false);
        public void SetRouted(bool isOrderRetreat) => SetOutcome(RemovalOutcome.Routed, isOrderRetreat);

        private void SetOutcome(RemovalOutcome outcome, bool isOrderRetreat)
        {
            if (Outcome != RemovalOutcome.None) return;
            Outcome = outcome;
            IsOrderRetreat = isOrderRetreat;
            _onTerminalOutcome();
            TerminalOutcome?.Invoke(this);
        }

        public void OnAgentRemoved(float agentHealth)
        {
            // The original engine calls this for service fades too. A terminal
            // outcome arrives separately; deployment can later reuse this origin.
            if (float.IsNaN(agentHealth) || float.IsInfinity(agentHealth))
                throw new ArgumentOutOfRangeException(nameof(agentHealth));
            LastHealth = Math.Max(0, agentHealth);
        }

        public void OnScoreHit(BasicCharacterObject victim, BasicCharacterObject formationCaptain,
            int damage, bool isFatal, bool isTeamKill, WeaponComponentData attackerWeapon)
        {
            // Combat events remain owned by the mission result ledger.
        }
    }
}
