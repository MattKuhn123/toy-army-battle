using System;
using System.Collections.Generic;
using System.Linq;

namespace ToyArmy.Rules
{
    public enum Result { Draw, MinorWin, MajorWin }

    public struct SideScore
    {
        public int Flags;
        public int Fighting;
        public int Total => Flags + Fighting;
    }

    public sealed partial class Battle
    {
        readonly int[] flagPoints = new int[2];
        readonly double[] fightingPoints = new double[2];

        public SideScore Score(Side side) => new SideScore
        {
            Flags = flagPoints[(int)side],
            Fighting = (int)Math.Round(fightingPoints[(int)side] / Numbers.FightingPointsPerVictoryPoint, MidpointRounding.AwayFromZero)
        };

        public Flag AddFlag(string name, Hex at, Side? owner, int value)
        {
            if (!Map.Contains(at)) throw new ArgumentException($"The flag {name} is off the map at {at}.");
            var flag = new Flag(name, at, owner, value);
            Flags.Add(flag);
            return flag;
        }

        /// <summary>WIN-1: losses count for more the weaker the unit already is.</summary>
        void ScoreLosses(Unit victim, int losses)
        {
            double worth = losses * (1 + 1 - (double)victim.Men / victim.Type.Men);
            fightingPoints[(int)Other(victim.Side)] += worth * Numbers.PointsPerEnemyLost;
            fightingPoints[(int)victim.Side] -= worth * Numbers.PointsPerOwnLost;
        }

        void ScoreBroken(Unit unit, float enemyGains, float ownLoses)
        {
            fightingPoints[(int)Other(unit.Side)] += unit.Men * enemyGains;
            fightingPoints[(int)unit.Side] -= unit.Men * ownLoses;
        }

        /// <summary>WIN-1: a flag goes to the side whose unit stands on it when that side's turn ends.</summary>
        void TakeFlags(List<BattleEvent> events)
        {
            foreach (Flag flag in Flags)
            {
                Unit on = UnitAt(flag.Position);
                if (on == null || on.Side != Active || on.Routed || flag.Owner == Active) continue;
                flag.Owner = Active;
                events.Add(new BattleEvent { Kind = EventKind.FlagTaken, Unit = on, Flag = flag });
            }
        }

        void PayFlags()
        {
            foreach (Flag flag in Flags)
            {
                if (!(flag.Owner is Side owner)) continue;
                flagPoints[(int)owner] += flag.Value;
                bool enemyNear = Standing(Other(owner)).Any(u => u.Position.DistanceTo(flag.Position) <= Numbers.FlagEnemyNear);
                flag.Value = enemyNear
                    ? Math.Min(Numbers.FlagMostValue, (int)Math.Ceiling(flag.Value * (100 + Numbers.FlagGrowthPercent) / 100.0))
                    : Math.Max(1, flag.Value - 1);
            }
        }

        /// <summary>WIN-2.</summary>
        void CheckSidesLeft(List<BattleEvent> events)
        {
            if (!Over && (!Standing(Side.Green).Any() || !Standing(Side.Tan).Any())) Finish(events);
        }

        void Finish(List<BattleEvent> events)
        {
            Over = true;
            undoUnit = null;
            events.Add(new BattleEvent { Kind = EventKind.BattleOver });
        }

        /// <summary>Who is ahead, and by how much. Final once the battle is over.</summary>
        public (Result Result, Side? Winner) Outcome()
        {
            int lead = Score(Side.Green).Total - Score(Side.Tan).Total;
            Side ahead = lead >= 0 ? Side.Green : Side.Tan;
            bool greenLeft = Standing(Side.Green).Any(), tanLeft = Standing(Side.Tan).Any();
            if (greenLeft != tanLeft)
            {
                // WIN-2: the only side left wins, whatever the points.
                Side left = greenLeft ? Side.Green : Side.Tan;
                bool major = left == ahead && Math.Abs(lead) >= Numbers.LeadForMajorWin;
                return (major ? Result.MajorWin : Result.MinorWin, left);
            }
            if (Math.Abs(lead) < Numbers.LeadForMinorWin) return (Result.Draw, null);
            return (Math.Abs(lead) >= Numbers.LeadForMajorWin ? Result.MajorWin : Result.MinorWin, ahead);
        }
    }
}
