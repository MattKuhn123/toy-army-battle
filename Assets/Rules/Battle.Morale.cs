using System;
using System.Collections.Generic;
using System.Linq;

namespace ToyArmy.Rules
{
    public sealed partial class Battle
    {
        /// <summary>MORALE-2, MORALE-3 and FIGHT-10: whether the unit gives way after being hit. Moves it if so.</summary>
        bool Breaks(Unit unit, Hex enemy, List<BattleEvent> events)
        {
            if (unit.Men * 100 < unit.Type.Men * Numbers.DestroyedBelowPercent)
            {
                Remove(unit, EventKind.Destroyed, events);
                return true;
            }
            bool routs = unit.Routed || unit.Morale < Numbers.RoutBelowMorale;
            if (!routs && !unit.Type.IsCommander && unit.Morale >= Numbers.RetreatBelowMorale) return false;

            GetMoving(unit);
            Hex from = unit.Position;
            if (!routs)
            {
                List<Hex> path = WayOut(unit, enemy, Numbers.RetreatHexes, false);
                if (path.Count > 0)
                {
                    ScoreBroken(unit, Numbers.PointsEnemyRetreats, Numbers.PointsOwnRetreats);
                    Follow(unit, path);
                    events.Add(new BattleEvent { Kind = EventKind.Retreated, Unit = unit, From = from, Path = path });
                    return true;
                }
            }
            List<Hex> run = WayOut(unit, enemy, Numbers.RoutHexes, true);
            if (run.Count == 0)
            {
                Remove(unit, EventKind.Surrendered, events);
                return true;
            }
            if (!unit.Routed) ScoreBroken(unit, Numbers.PointsEnemyRouts, Numbers.PointsOwnRouts);
            unit.Routed = true;
            unit.Points = 0;
            // A unit that found no way to retreat also loses heart, or it would rally at once.
            unit.Morale = Math.Min(unit.Morale, Numbers.RoutBelowMorale - 1);
            Follow(unit, run);
            events.Add(new BattleEvent { Kind = EventKind.Routed, Unit = unit, From = from, Path = run });
            return true;
        }

        /// <summary>A deployed gun or an established Commander has to pack up before it can run.</summary>
        static void GetMoving(Unit unit)
        {
            for (int i = 0; i < unit.Type.Formations.Length && !unit.Formation.CanMove; i++) NextFormation(unit);
        }

        /// <summary>Free hexes leading away from an enemy. A routed unit takes any free hex when none leads away.</summary>
        List<Hex> WayOut(Unit unit, Hex enemy, int steps, bool anyWay)
        {
            var path = new List<Hex>();
            Hex here = unit.Position;
            for (int i = 0; i < steps; i++)
            {
                Hex at = here;
                List<Hex> free = at.Neighbors()
                    .Where(n => StepCost(unit, at, n) != null && UnitAt(n) == null && !path.Contains(n) && n != unit.Position)
                    .OrderBy(n => IsControlled(unit, n) ? 1 : 0)
                    .ThenByDescending(n => n.DistanceTo(enemy))
                    .ThenBy(n => Math.Abs(n.Column - HomeColumn(unit.Side)))
                    .ThenBy(n => n.Q).ThenBy(n => n.R).ToList();
                List<Hex> away = free.Where(n => n.DistanceTo(enemy) > at.DistanceTo(enemy)).ToList();
                if (away.Count == 0 && !(anyWay && path.Count == 0 && free.Count > 0)) break;
                here = away.Count > 0 ? away[0] : free[0];
                path.Add(here);
            }
            return path;
        }

        /// <summary>Green comes from the left edge of the map and tan from the right.</summary>
        int HomeColumn(Side side) => side == Side.Green ? 0 : Map.Columns - 1;

        /// <summary>MORALE-2: at the start of a side's turn its routed units rally, or run on.</summary>
        void RunRouted(List<BattleEvent> events)
        {
            foreach (Unit unit in Standing(Active).Where(u => u.Routed).ToList())
            {
                Unit commander = Standing(Active).FirstOrDefault(c => c.Type.IsCommander && c != unit && !c.Routed);
                bool near = commander != null && commander.Position.DistanceTo(unit.Position) <= Numbers.CommanderNear;
                unit.Morale = Math.Min(Most, unit.Morale + (near ? Numbers.MoraleRegainedNearCommander : Numbers.MoraleRegainedRouted));
                if (unit.Morale >= Numbers.RetreatBelowMorale)
                {
                    unit.Routed = false;
                    events.Add(new BattleEvent { Kind = EventKind.Rallied, Unit = unit });
                    continue;
                }
                int Gap(Hex h) => commander != null ? h.DistanceTo(commander.Position) : Math.Abs(h.Column - HomeColumn(unit.Side));
                if (commander == null && Gap(unit.Position) == 0)
                {
                    Remove(unit, EventKind.LeftMap, events);
                    continue;
                }
                // MORALE-3: nowhere to step at all.
                if (!unit.Position.Neighbors().Any(n => StepCost(unit, unit.Position, n) != null && UnitAt(n) == null))
                {
                    Remove(unit, EventKind.Surrendered, events);
                    continue;
                }
                Hex from = unit.Position;
                var way = Reachable(unit).Where(w => Gap(w.Key) < Gap(from))
                    .OrderBy(w => Gap(w.Key)).ThenBy(w => w.Value.Cost).ThenBy(w => w.Key.Q).ThenBy(w => w.Key.R)
                    .Select(w => w.Value).FirstOrDefault();
                unit.Points = 0;
                if (way == null) continue;
                Follow(unit, way.Hexes);
                events.Add(new BattleEvent { Kind = EventKind.Routed, Unit = unit, From = from, Path = way.Hexes });
            }
        }

        void Remove(Unit unit, EventKind how, List<BattleEvent> events)
        {
            // A unit that runs off the map was already counted when it routed.
            if (how != EventKind.LeftMap) ScoreBroken(unit, Numbers.PointsEnemyDestroyed, Numbers.PointsOwnDestroyed);
            unit.Gone = true;
            events.Add(new BattleEvent { Kind = how, Unit = unit, From = unit.Position });
        }
    }
}
