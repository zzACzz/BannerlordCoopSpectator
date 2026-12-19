using System;
using System.Collections.Generic;
using System.Reflection;
using CoopSpectator.Network.Messages;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace CoopSpectator.DedicatedServer
{
    // Logical campaign identity for original server naval algorithms. Never
    // register this object or serialize its ID; the native writer uses Template.
    internal sealed class CoopOpenSeaTroopCharacter : BasicCharacterObject
    {
        private static readonly Func<int, bool, bool, float> CampaignPower =
            (Func<int, bool, bool, float>)Delegate.CreateDelegate(typeof(Func<int, bool, bool, float>),
                Type.GetType("TaleWorlds.CampaignSystem.CharacterObject, TaleWorlds.CampaignSystem", true).GetMethod("GetPowerImp", BindingFlags.NonPublic | BindingFlags.Static,
                    null, new[] { typeof(int), typeof(bool), typeof(bool) }, null) ??
                    throw new MissingMethodException("The original campaign character power function is unavailable."));
        internal BasicCharacterObject Template { get; }
        internal string EntryId { get; }
        private readonly bool _hero, _player, _ranged, _mounted;
        private readonly int _tier, _hitPoints, _heroLevel;
        private readonly Equipment _equipment;
        private readonly BodyProperties? _body;
        private readonly TextObject _name;
        private readonly Dictionary<string, int> _skills;

        internal CoopOpenSeaTroopCharacter(BasicCharacterObject template, TroopStackInfo entry,
            Equipment equipment, BodyProperties? body)
        {
            if (template == null || template is CoopOpenSeaTroopCharacter || entry == null ||
                string.IsNullOrWhiteSpace(entry.EntryId) || equipment == null ||
                (entry.IsPlayerCharacter && !entry.IsHero) || (entry.IsHero && !body.HasValue))
                throw new ArgumentException("The naval character requires its exact entry, template and appearance.");
            Template = template;
            EntryId = entry.EntryId;
            FillFrom(template);
            StringId = "coopspectator_naval_" + EntryId;
            _hero = entry.IsHero; _player = entry.IsPlayerCharacter; _ranged = entry.IsRanged; _mounted = entry.IsMounted;
            _tier = entry.Tier;
            _hitPoints = entry.BaseHitPoints > 0 ? entry.BaseHitPoints : template.MaxHitPoints();
            _equipment = equipment.Clone();
            _body = body;
            _name = string.IsNullOrWhiteSpace(entry.TroopName) ? template.Name : new TextObject(entry.TroopName);
            Level = entry.CharacterLevel > 0 ? entry.CharacterLevel : entry.HeroLevel > 0 ? entry.HeroLevel : template.Level;
            _heroLevel = entry.HeroLevel > 0 ? entry.HeroLevel : Level;
            if (_hero) { IsFemale = entry.HeroIsFemale; if (entry.HeroAge > 0) Age = entry.HeroAge; }
            DefaultFormationClass = _mounted ? (_ranged ? FormationClass.HorseArcher : FormationClass.Cavalry)
                : (_ranged ? FormationClass.Ranged : FormationClass.Infantry);
            _skills = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["OneHanded"] = entry.SkillOneHanded, ["TwoHanded"] = entry.SkillTwoHanded,
                ["Polearm"] = entry.SkillPolearm, ["Bow"] = entry.SkillBow,
                ["Crossbow"] = entry.SkillCrossbow, ["Throwing"] = entry.SkillThrowing,
                ["Riding"] = entry.SkillRiding, ["Athletics"] = entry.SkillAthletics,
                ["Roguery"] = entry.SkillRoguery, ["Mariner"] = entry.SkillMariner,
                ["Shipmaster"] = entry.SkillShipmaster
            };
        }

        public override bool IsHero => _hero;
        public override bool IsPlayerCharacter => _player;
        public override bool IsMounted => _mounted;
        public override bool IsRanged => _ranged;
        public override TextObject Name => _name ?? Template?.Name;
        public override Equipment Equipment => _equipment ?? Template?.Equipment;
        public override IEnumerable<Equipment> BattleEquipments { get { yield return Equipment; } }
        public override Equipment FirstBattleEquipment => Equipment;
        public override Equipment RandomBattleEquipment => Equipment;
        public override Equipment GetRandomEquipment => Equipment;
        // Keep original BasicCharacterObject.GetBattleTier (hero=7). Campaign
        // Tier is a different model value and belongs only to the power input.
        public override float GetPower() => CampaignPower(_hero ? _heroLevel / 4 + 1 : _tier, _hero, _mounted);
        public override int MaxHitPoints() => _hitPoints;
        public override int GetSkillValue(SkillObject skill) => skill != null && _skills.TryGetValue(skill.StringId, out int value)
            ? value : Template.GetSkillValue(skill);
        public override BodyProperties GetBodyPropertiesMin(bool returnBaseValue = false) => _body ?? Template.GetBodyPropertiesMin(returnBaseValue);
        public override BodyProperties GetBodyPropertiesMax(bool returnBaseValue = false) => _body ?? Template.GetBodyPropertiesMax(returnBaseValue);
        public override BodyProperties GetBodyProperties(Equipment equipment, int seed = -1) => _body ?? Template.GetBodyProperties(equipment, seed);
    }
}
