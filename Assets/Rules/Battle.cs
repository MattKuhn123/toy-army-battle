using System;
using System.Collections.Generic;
using System.Linq;

namespace ToyArmy.Rules
{
    /// <summary>The state of a battle and the orders that change it. Rule codes refer to the spec.</summary>
    public sealed class Battle
    {
        public Map Map { get; }
        public List<Unit> Units { get; } = new List<Unit>();
        public Side Active { get; private set; } = Side.Green;
        public int Turn { get; private set; } = 1;

        const int SteepestClimb = 2; // MOVE-1

        // TURN-2: enough to put the last move or formation change back.
        Unit undoUnit;
        Hex undoPosition;
        Direction undoFacing;
        int undoPoints;
        int undoFormation;

        public Battle(Map map) { Map = map; }

        public Unit UnitAt(Hex h) => Units.FirstOrDefault(u => u.Position == h);

        /// <summary>TURN-1: green moves, then tan. A side's units get full points when its turn starts.</summary>
        public void EndTurn()
        {
            if (Active == Side.Tan) Turn++;
            Active = Active == Side.Green ? Side.Tan : Side.Green;
            foreach (Unit u in Units.Where(u => u.Side == Active))
            {
                u.Points = u.Type.Points;
                u.TurnStart = u.Position;
            }
            undoUnit = null;
        }

        /// <summary>MOVE-1 and MOVE-2: points to step into a neighboring hex, or null if the unit can't.</summary>
        public int? StepCost(Unit unit, Hex from, Hex to)
        {
            if (from.DistanceTo(to) != 1 || !Map.Contains(from) || !Map.Contains(to)) return null;
            Tile a = Map[from], b = Map[to];
            int climb = Math.Abs(a.Height - b.Height);
            if (climb > SteepestClimb) return null;
            if (!unit.Formation.Move.TryGetValue(b.Terrain, out int cost)) return null;
            if (a.Road && b.Road && unit.Formation.Road > 0) cost = unit.Formation.Road;
            return cost + climb;
        }

        /// <summary>MOVE-4: whether an enemy of this unit controls the hex.</summary>
        public bool IsControlled(Unit unit, Hex h) =>
            Units.Any(e => e.Side != unit.Side && e.Formation.Controls && e.Position.DistanceTo(h) == 1);

        /// <summary>Every hex the unit can stop in this turn, with the cheapest path to it.</summary>
        public Dictionary<Hex, MovePath> Reachable(Unit unit)
        {
            var best = new Dictionary<Hex, MovePath> { [unit.Position] = new MovePath(new List<Hex>(), 0) };
            var open = new List<Hex> { unit.Position };
            while (open.Count > 0)
            {
                Hex here = open.OrderBy(h => best[h].Cost).ThenBy(h => h.Q).ThenBy(h => h.R).First();
                open.Remove(here);
                bool hereControlled = IsControlled(unit, here);
                foreach (Hex next in here.Neighbors())
                {
                    int? step = StepCost(unit, here, next);
                    if (step == null) continue;
                    int cost = best[here].Cost + step.Value;
                    if (cost > unit.Points) continue;
                    Unit other = UnitAt(next);
                    if (other != null && other.Side != unit.Side) continue;
                    // MOVE-4: never from one controlled hex to another, unless the unit began the turn in the first.
                    if (hereControlled && here != unit.TurnStart && IsControlled(unit, next)) continue;
                    if (best.TryGetValue(next, out MovePath old) && old.Cost <= cost) continue;
                    best[next] = new MovePath(new List<Hex>(best[here].Hexes) { next }, cost);
                    if (!open.Contains(next)) open.Add(next);
                }
            }
            // MOVE-3: units pass through friends but can't stop on them.
            best.Remove(unit.Position);
            foreach (Hex h in best.Keys.Where(h => UnitAt(h) != null).ToList()) best.Remove(h);
            return best;
        }

        public MovePath Move(Unit unit, Hex target)
        {
            RequireActive(unit);
            if (!Reachable(unit).TryGetValue(target, out MovePath path))
                throw new InvalidOperationException($"{unit.Type.Name} can't reach {target}.");
            Remember(unit);
            Hex before = path.Hexes.Count > 1 ? path.Hexes[path.Hexes.Count - 2] : unit.Position;
            unit.Facing = before.DirectionTo(target);
            unit.Position = target;
            unit.Points -= path.Cost;
            return path;
        }

        /// <summary>FORM-1: points to change formation here, or null if the unit has only one.</summary>
        public int? ChangeCost(Unit unit) =>
            unit.Type.Formations.Count > 1 && unit.Formation.Change.TryGetValue(Map[unit.Position].Terrain, out int cost)
                ? cost : (int?)null;

        public bool CanChangeFormation(Unit unit) => ChangeCost(unit) is int cost && cost <= unit.Points;

        public void ChangeFormation(Unit unit)
        {
            RequireActive(unit);
            if (!CanChangeFormation(unit)) throw new InvalidOperationException($"{unit.Type.Name} can't change formation now.");
            Remember(unit);
            unit.Points -= ChangeCost(unit).Value;
            unit.FormationIndex = (unit.FormationIndex + 1) % unit.Type.Formations.Count;
        }

        public bool CanUndo => undoUnit != null;

        /// <summary>TURN-2: takes back the last move or formation change.</summary>
        public Unit Undo()
        {
            if (undoUnit == null) throw new InvalidOperationException("There is nothing to undo.");
            Unit unit = undoUnit;
            unit.Position = undoPosition;
            unit.Facing = undoFacing;
            unit.Points = undoPoints;
            unit.FormationIndex = undoFormation;
            undoUnit = null;
            return unit;
        }

        void Remember(Unit unit)
        {
            undoUnit = unit;
            undoPosition = unit.Position;
            undoFacing = unit.Facing;
            undoPoints = unit.Points;
            undoFormation = unit.FormationIndex;
        }

        void RequireActive(Unit unit)
        {
            if (unit.Side != Active) throw new InvalidOperationException($"It is not {unit.Side}'s turn.");
        }
    }

    public sealed class MovePath
    {
        public readonly IReadOnlyList<Hex> Hexes;
        public readonly int Cost;
        public MovePath(IReadOnlyList<Hex> hexes, int cost) { Hexes = hexes; Cost = cost; }
    }
}
