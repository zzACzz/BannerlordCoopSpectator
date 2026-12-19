using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace CoopSpectator.Infrastructure
{
    // Mission-owned durability and campaign-derived ship characteristics.
    // Native naval scripts can use this origin without a live campaign owner.
    internal sealed class CoopNavalShipOrigin : IShipOrigin
    {
        private readonly CoopOpenSeaShip _ship;
        private readonly CoopOpenSeaShipParameters _parameters;
        private readonly IReadOnlyDictionary<string, ShipUpgradePiece> _pieces;

        internal CoopNavalShipOrigin(CoopOpenSeaShip ship, ShipHull hull,
            IReadOnlyDictionary<string, ShipUpgradePiece> pieces)
        {
            _ship = ship;
            _parameters = ship.Parameters;
            _pieces = pieces;
            Hull = hull;
            Name = new TextObject(ship.Name);
            HitPoints = ship.HullHealth;
            SailHitPoints = ship.SailHealth;
        }

        public ShipHull Hull { get; }
        public TextObject Name { get; }
        public string OriginShipId => _ship.MissionShipObjectId;
        public bool IsPlayerShip => _parameters.IsPlayerShip;
        public float HitPoints { get; private set; }
        public float MaxHitPoints => _ship.MaxHullHealth;
        public float MaxFireHitPoints => _parameters.MaxFireHitPoints;
        public float SailHitPoints { get; private set; }
        public float MaxSailHitPoints => _ship.MaxSailHealth;
        public int TotalCrewCapacity => _ship.CrewCapacity;
        public int MainDeckCrewCapacity => _parameters.MainDeckCrewCapacity;
        public int SkeletalCrewCapacity => _parameters.SkeletalCrewCapacity;
        public int DefaultFormationGroupIndex => _parameters.FormationGroupIndex;
        public float ForwardDragFactor => _parameters.ForwardDragFactor;
        public float ShipWeightFactor => _parameters.ShipWeightFactor;
        public float RudderSurfaceAreaFactor => _parameters.RudderSurfaceAreaFactor;
        public int RandomValue => _ship.RandomValue;
        public string CustomSailPatternId => _ship.SailPatternId;
        internal string FigureheadId => _ship.FigureheadId ?? string.Empty;
        // Sail force share of the ship's captain; CoopNavalCrewShips keeps it current.
        internal volatile float CaptainSailForceFactor = 1f;
        internal string OwnerId => _ship.OwnerId ?? string.Empty;
        internal bool IsOwnerFlagship => _ship.IsOwnerFlagship;
        internal string OwnerFlagshipFigureheadId => _ship.OwnerFlagshipFigureheadId ?? string.Empty;
        public float MaxRudderForceFactor => _parameters.MaxRudderForceFactor;
        public float MaxOarForceFactor => _parameters.MaxOarForceFactor;
        public float SailForceFactor => _parameters.SailForceFactor;
        public float MaxOarPowerFactor => _parameters.MaxOarPowerFactor;
        public float SailRotationSpeedFactor => _parameters.SailRotationSpeedFactor;
        public float FurlUnfurlSpeedFactor => _parameters.FurlUnfurlSpeedFactor;
        public float CrewShieldHitPointsFactor => _parameters.CrewShieldHitPointsFactor;
        public float CrewMeleeDamageFactor => _parameters.CrewMeleeDamageFactor;
        public int AdditionalArcherQuivers => _parameters.AdditionalArcherQuivers;
        public int AdditionalThrowingWeaponStack => _parameters.AdditionalThrowingWeaponStack;

        internal float CalculateFireDamage(float baseDamage) =>
            baseDamage * (1f - _parameters.FireDamageResistance);

        internal float CalculateFireDamage(float baseDamage, float add, float factor) =>
            (baseDamage + add) * (1f + factor - _parameters.FireDamageResistance);

        public void OnShipDamaged(float rawDamage, IShipOrigin rammingShip, out float modifiedDamage)
        {
            modifiedDamage = 0f;
            if (_ship.IsInvulnerable || HitPoints <= 0f ||
                rawDamage <= 0f || !CoopOpenSeaOpening.IsFinite(rawDamage))
                return;

            float ramBonus = (rammingShip as CoopNavalShipOrigin)?._parameters.RamDamageBonus ?? 0f;
            float damage = rawDamage * (_parameters.IncomingDamageFactor + ramBonus);
            if (!CoopOpenSeaOpening.IsFinite(damage))
                return;

            HitPoints = Math.Max(0f, HitPoints - damage);
            modifiedDamage = damage - rawDamage;
        }

        public void OnSailDamaged(float rawDamage, float inflictedDamage)
        {
            if (!_ship.IsInvulnerable && CoopOpenSeaOpening.IsFinite(rawDamage) && rawDamage > 0f &&
                CoopOpenSeaOpening.IsFinite(inflictedDamage) && inflictedDamage > 0f)
                SailHitPoints = Math.Max(0f, SailHitPoints - inflictedDamage);
        }

        internal void ApplyReplicaHealth(float hullRatio, float sailRatio)
        {
            HitPoints = hullRatio * MaxHitPoints;
            SailHitPoints = sailRatio * MaxSailHitPoints;
        }

        public List<ShipVisualSlotInfo> GetShipVisualSlotInfos()
        {
            var visuals = new List<ShipVisualSlotInfo>(_pieces.Count + 1);
            foreach (var piece in _pieces)
                visuals.Add(new ShipVisualSlotInfo(piece.Key, piece.Value.SlotPrefabChildTagId));
            if (_ship.FigureheadId.Length != 0)
                visuals.Add(new ShipVisualSlotInfo("figurehead", _ship.FigureheadId));
            return visuals;
        }

        public List<ShipSlotAndPieceName> GetShipSlotAndPieceNames()
        {
            var names = new List<ShipSlotAndPieceName>(_pieces.Count);
            foreach (var piece in _pieces)
                names.Add(new ShipSlotAndPieceName(Hull.AvailableSlots[piece.Key].GetSlotTypeName().ToString(),
                    piece.Value.GetName().ToString()));
            return names;
        }
    }
}
