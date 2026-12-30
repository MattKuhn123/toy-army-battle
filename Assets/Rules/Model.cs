using System;
using System.Collections.Generic;

namespace ToyArmy.Rules
{
    public enum Side { Green, Tan }
    public enum Terrain { Grass, Forest, Town, Knoll }

    /// <summary>A number of points for each terrain. 0 means it can't be done there.</summary>
    [Serializable]
    public sealed class TerrainCosts
    {
        public int Grass;
        public int Forest;
        public int Town;
        public int Knoll;

        public int this[Terrain t]
        {
            get
            {
                switch (t)
                {
                    case Terrain.Grass: return Grass;
                    case Terrain.Forest: return Forest;
                    case Terrain.Town: return Town;
                    default: return Knoll;
                }
            }
        }
    }

    /// <summary>One shape a unit can take: marching or combat, mounted or dismounted, moving or deployed.</summary>
    [Serializable]
    public sealed class Formation
    {
        public string Name = "";
        /// <summary>Points to enter each terrain.</summary>
        public TerrainCosts Move = new TerrainCosts();
        /// <summary>Points to enter a hex along a road. 0 means roads give no help in this formation.</summary>
        public int Road;
        /// <summary>Points to change out of this formation, by the terrain the unit stands on.</summary>
        public TerrainCosts Change = new TerrainCosts();
        /// <summary>Points to attack, by the terrain the target stands on. 0 means it can't attack in this formation.</summary>
        public TerrainCosts Attack = new TerrainCosts();
        /// <summary>Changes to the next formation, and pays for it, when ordered to attack.</summary>
        public bool ChangesToAttack;
        public bool CanCharge;
        /// <summary>Controls the hexes around it (MOVE-4), gets cover, and can dig in.</summary>
        public bool CombatReady;
        /// <summary>Attackers fire first at this formation (FIGHT-6).</summary>
        public bool CanBeSurprised;
        /// <summary>Firepower in this formation, in percent. 0 means it can't fire.</summary>
        public int FirePercent = 100;
        /// <summary>Wear from a fight, by the terrain it is fought on, which is the defender's.</summary>
        public TerrainCosts OrganizationLostAttacking = new TerrainCosts();
        public TerrainCosts HealthLostAttacking = new TerrainCosts();
        public TerrainCosts OrganizationLostDefending = new TerrainCosts();
        public TerrainCosts HealthLostDefending = new TerrainCosts();
        /// <summary>Health and organization, each, that a turn of rest gives back.</summary>
        public TerrainCosts Rest = new TerrainCosts();
        /// <summary>Which art to show.</summary>
        public string Art = "";
        /// <summary>How many figures stand on the hex at full strength.</summary>
        public int Figures = 1;
        public string MoveAnimation = "";
        public string StillAnimation = "";
        /// <summary>Keeps the still animation running, instead of showing its first picture.</summary>
        public bool StillAnimationPlays;
        public string FireAnimation = "";

        public bool CanMove => Move.Grass > 0;
        public bool CanAttack => Attack.Grass > 0;
    }

    [Serializable]
    public sealed class UnitType
    {
        public string Id = "";
        public string Name = "";
        public int Men;
        public int PointsPerTurn;
        public int WeaponPower;
        public int HandToHand;
        public int Rounds;
        /// <summary>Guns when at full strength. 0 for units that fight with rifles.</summary>
        public int Guns;
        /// <summary>Power per gun at 1 hex, 2 hexes and so on. Empty for units that fight with rifles.</summary>
        public int[] GunPowerByRange = new int[0];
        /// <summary>Shoots without closing in: gets no return fire and never advances (FIGHT-4).</summary>
        public bool FiresFromDistance;
        public bool IsCommander;
        public Formation[] Formations = new Formation[0];

        public int Range => Guns > 0 ? GunPowerByRange.Length : 1;
    }

    [Serializable]
    public sealed class TerrainRules
    {
        public Terrain Terrain;
        public int Cover;
        public int CoverDugIn;
        public bool CanDigIn = true;
    }

    /// <summary>The numbers behind the fighting. The spec says where each comes from.</summary>
    [Serializable]
    public sealed class BattleNumbers
    {
        public TerrainRules[] Terrains = new TerrainRules[0];

        public int StartingHealth = 80;
        public int StartingOrganization = 80;
        public int StartingMorale = 80;

        public int LossPercentOfFirepower = 10;
        public int LossPercentLessPerCover = 8;
        public int LeastLossPercent = 25;
        public int DicePercent = 15;
        public int MostOfTargetPercent = 15;
        public int DestroyedBelowPercent = 10;
        public int GunFactor = 4;

        public int OneLevelHigherPercent = 10;
        public int TwoLevelsHigherPercent = 40;
        public int RearAttackPercent = 50;
        public int WeakReplyPercent = 50;
        public int LessReplyPerAttackPercent = 15;
        public int LeastReplyPercent = 25;

        public int MoraleLostPerVolley = 3;
        public int MoraleLostPerPercentOfMen = 2;

        public int MoraleToAttack = 45;
        public int MoraleToCharge = 70;
        public int RetreatBelowMorale = 40;
        public int RoutBelowMorale = 20;
        public int RetreatHexes = 2;
        public int RoutHexes = 3;
        public int MoraleRegainedRouted = 10;
        public int MoraleRegainedNearCommander = 20;

        public int MoraleFromRest = 10;
        public int RoundsFromRest = 4;
        public int HealthFromDiggingIn = 5;
        public int OrganizationFromDiggingIn = 5;

        public int CommanderNear = 3;
        public int CommanderFar = 8;
        public int CommanderFirePercent = 10;
        public int CommanderOrganization = 10;

        public int FlagStartValue = 5;
        public int FlagGrowthPercent = 5;
        public int FlagMostValue = 100;
        public int FlagEnemyNear = 3;

        public float PointsPerEnemyLost = 1f;
        public float PointsPerOwnLost = 0.75f;
        public float PointsEnemyRetreats = 0.2f;
        public float PointsEnemyRouts = 0.3f;
        public float PointsEnemyDestroyed = 0.4f;
        public float PointsOwnRetreats = 0.1f;
        public float PointsOwnRouts = 0.15f;
        public float PointsOwnDestroyed = 0.2f;
        /// <summary>How many points from fighting make one victory point.</summary>
        public float FightingPointsPerVictoryPoint = 5f;
        public int LeadForMinorWin = 75;
        public int LeadForMajorWin = 250;

        public TerrainRules this[Terrain t]
        {
            get
            {
                foreach (TerrainRules r in Terrains) if (r.Terrain == t) return r;
                throw new InvalidOperationException($"The battle numbers don't mention {t}.");
            }
        }
    }

    public sealed class Unit
    {
        public readonly string Id;
        public readonly UnitType Type;
        public readonly Side Side;
        public Hex Position;
        /// <summary>Where the unit stood when its side's turn began (rule MOVE-4).</summary>
        public Hex TurnStart;
        public Direction Facing;
        public int Points;
        public int FormationIndex;
        public int Men;
        public int Rounds;
        public int Health;
        public int Organization;
        public int Morale;
        public bool DugIn;
        public bool Routed;
        /// <summary>The sides this unit was attacked from this turn, from the next hex (FIGHT-5 and FIGHT-7).</summary>
        public List<Direction> AttackedFrom = new List<Direction>();
        /// <summary>Destroyed, surrendered or run off the map.</summary>
        public bool Gone;

        public Formation Formation => Type.Formations[FormationIndex];
        public bool Unspent => Points == Type.PointsPerTurn;

        public Unit(string id, UnitType type, Side side, Hex position)
        {
            Id = id; Type = type; Side = side; Position = position; TurnStart = position;
            Points = type.PointsPerTurn;
            Men = type.Men;
            Rounds = type.Rounds;
            Facing = side == Side.Green ? Direction.UpRight : Direction.DownLeft;
        }

        internal Unit Copy()
        {
            var copy = (Unit)MemberwiseClone();
            copy.AttackedFrom = new List<Direction>(AttackedFrom);
            return copy;
        }

        /// <summary>Goes back to an earlier copy, for undo.</summary>
        internal void Restore(Unit old)
        {
            Position = old.Position; TurnStart = old.TurnStart; Facing = old.Facing; Points = old.Points;
            FormationIndex = old.FormationIndex; Men = old.Men; Rounds = old.Rounds; Health = old.Health;
            Organization = old.Organization; Morale = old.Morale; DugIn = old.DugIn; Routed = old.Routed;
            AttackedFrom = new List<Direction>(old.AttackedFrom); Gone = old.Gone;
        }

        public override string ToString() =>
            $"{Id} {Position} {Facing} f{FormationIndex} p{Points} men{Men} r{Rounds} h{Health} o{Organization} m{Morale}" +
            (DugIn ? " dug" : "") + (Routed ? " routed" : "") + (Gone ? " gone" : "");
    }

    public sealed class Flag
    {
        public readonly string Name;
        public readonly Hex Position;
        public Side? Owner;
        public int Value;
        public Flag(string name, Hex position, Side? owner, int value) { Name = name; Position = position; Owner = owner; Value = value; }
        public override string ToString() => $"{Name} {Position} {Owner} {Value}";
    }
}
