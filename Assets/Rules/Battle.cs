using System;
using System.Collections.Generic;
using System.Linq;

namespace ToyArmy.Rules
{
    /// <summary>
    /// The state of a battle and the orders that change it: turns, movement, formations and rest.
    /// Fighting is in Battle.Fighting.cs, morale in Battle.Morale.cs, scoring in Battle.Scoring.cs.
    /// Rule codes refer to the spec.
    /// </summary>
    public sealed partial class Battle
    {
        public Map Map { get; }
        public BattleNumbers Numbers { get; }
        public List<Unit> Units { get; } = new List<Unit>();
        public List<Flag> Flags { get; } = new List<Flag>();
        public Side Active { get; private set; } = Side.Green;
        public int Turn { get; private set; } = 1;
        public int LastTurn { get; }
        public bool Over { get; private set; }
        /// <summary>Every order given so far. The same orders on the same setup and seed give the same battle.</summary>
        public List<Order> Orders { get; } = new List<Order>();

        const int SteepestClimb = 2; // MOVE-1
        const int Most = 99;         // MORALE-1

        Dice dice;

        // TURN-2: enough to put the last order back, unless it was an attack.
        Unit undoUnit;
        Unit undoCopy;

        public Battle(Map map, BattleNumbers numbers, int lastTurn = 12, uint seed = 1)
        {
            Map = map; Numbers = numbers; LastTurn = lastTurn;
            dice = new Dice(seed);
        }

        public Unit Add(string id, UnitType type, Side side, Hex at, int formation = 0)
        {
            if (!Map.Contains(at)) throw new ArgumentException($"{id} is off the map at {at}.");
            if (UnitAt(at) != null) throw new ArgumentException($"{id} and {UnitAt(at).Id} share the hex {at}.");
            var unit = new Unit(id, type, side, at)
            {
                FormationIndex = formation,
                Health = Numbers.StartingHealth,
                Organization = Numbers.StartingOrganization,
                Morale = Numbers.StartingMorale
            };
            Units.Add(unit);
            return unit;
        }

        public Unit UnitAt(Hex h) => Units.FirstOrDefault(u => !u.Gone && u.Position == h);
        public IEnumerable<Unit> Standing(Side side) => Units.Where(u => !u.Gone && u.Side == side);
        public static Side Other(Side side) => side == Side.Green ? Side.Tan : Side.Green;

        /// <summary>TURN-1: green moves, then tan. A side's units get full points when its turn starts.</summary>
        public List<BattleEvent> EndTurn()
        {
            RequireRunning();
            Orders.Add(new Order { Kind = OrderKind.EndTurn });
            var events = new List<BattleEvent>();
            undoUnit = null;
            TakeFlags(events);
            if (Active == Side.Tan)
            {
                PayFlags();
                if (Turn >= LastTurn)
                {
                    Finish(events);
                    return events;
                }
                Turn++;
            }
            Active = Other(Active);
            foreach (Unit u in Units) u.AttackedFrom.Clear();
            foreach (Unit u in Standing(Active))
            {
                u.Points = u.Type.PointsPerTurn;
                u.TurnStart = u.Position;
            }
            RunRouted(events);
            CheckSidesLeft(events);
            return events;
        }

        /// <summary>MOVE-1 and MOVE-2: points to step into a neighboring hex, or null if the unit can't.</summary>
        public int? StepCost(Unit unit, Hex from, Hex to)
        {
            if (from.DistanceTo(to) != 1 || !Map.Contains(from) || !Map.Contains(to)) return null;
            Tile a = Map[from], b = Map[to];
            int climb = Math.Abs(a.Height - b.Height);
            if (climb > SteepestClimb) return null;
            int cost = unit.Formation.Move[b.Terrain];
            if (cost == 0) return null;
            if (a.Road && b.Road && unit.Formation.Road > 0) cost = unit.Formation.Road;
            return cost + climb;
        }

        /// <summary>MOVE-4: whether an enemy of this unit controls the hex.</summary>
        public bool IsControlled(Unit unit, Hex h) =>
            Units.Any(e => !e.Gone && !e.Routed && e.Side != unit.Side && e.Formation.CombatReady && e.Position.DistanceTo(h) == 1);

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
            RequireOrders(unit);
            if (!Reachable(unit).TryGetValue(target, out MovePath path))
                throw new InvalidOperationException($"{unit.Type.Name} can't reach {target}.");
            Remember(unit);
            Log(OrderKind.Move, unit, target);
            unit.Points -= path.Cost;
            Follow(unit, path.Hexes);
            return path;
        }

        static void Follow(Unit unit, IReadOnlyList<Hex> path)
        {
            foreach (Hex h in path)
            {
                unit.Facing = unit.Position.DirectionTo(h);
                unit.Position = h;
                unit.DugIn = false; // REST-2
            }
        }

        /// <summary>FORM-1: points to change formation here, or null if the unit has only one.</summary>
        public int? ChangeCost(Unit unit)
        {
            int cost = unit.Formation.Change[Map[unit.Position].Terrain];
            return unit.Type.Formations.Length > 1 && cost > 0 ? cost : (int?)null;
        }

        public bool CanChangeFormation(Unit unit) => MayOrder(unit) && ChangeCost(unit) is int cost && cost <= unit.Points;

        public void ChangeFormation(Unit unit)
        {
            RequireOrders(unit);
            if (!CanChangeFormation(unit)) throw new InvalidOperationException($"{unit.Type.Name} can't change formation now.");
            Remember(unit);
            Log(OrderKind.ChangeFormation, unit, unit.Position);
            unit.Points -= ChangeCost(unit).Value;
            NextFormation(unit);
        }

        static void NextFormation(Unit unit)
        {
            unit.FormationIndex = (unit.FormationIndex + 1) % unit.Type.Formations.Length;
            unit.DugIn = false;
        }

        /// <summary>REST-1: only a unit that has done nothing yet this turn.</summary>
        public bool CanRest(Unit unit) => MayOrder(unit) && unit.Unspent;

        public void Rest(Unit unit)
        {
            RequireOrders(unit);
            if (!CanRest(unit)) throw new InvalidOperationException($"{unit.Type.Name} has already spent points this turn.");
            Remember(unit);
            Log(OrderKind.Rest, unit, unit.Position);
            unit.Points = 0;
            unit.Health = Math.Min(Most, unit.Health + unit.Formation.Rest[Map[unit.Position].Terrain]);
            unit.Organization = Math.Min(Most, unit.Organization + unit.Formation.Rest[Map[unit.Position].Terrain]);
            unit.Morale = Math.Min(Most, unit.Morale + Numbers.MoraleFromRest);
            unit.Rounds = Math.Min(unit.Type.Rounds, unit.Rounds + Numbers.RoundsFromRest);
        }

        /// <summary>REST-2: takes the whole turn, and not in towns.</summary>
        public bool CanDigIn(Unit unit) =>
            MayOrder(unit) && unit.Unspent && !unit.DugIn && unit.Formation.CombatReady && Numbers[Map[unit.Position].Terrain].CanDigIn;

        public void DigIn(Unit unit)
        {
            RequireOrders(unit);
            if (!CanDigIn(unit)) throw new InvalidOperationException($"{unit.Type.Name} can't dig in now.");
            Remember(unit);
            Log(OrderKind.DigIn, unit, unit.Position);
            unit.Points = 0;
            unit.DugIn = true;
            unit.Health = Math.Min(Most, unit.Health + Numbers.HealthFromDiggingIn);
            unit.Organization = Math.Min(Most, unit.Organization + Numbers.OrganizationFromDiggingIn);
        }

        public bool CanUndo => undoUnit != null && !Over;

        /// <summary>TURN-2: takes back the last move, formation change, rest or digging in.</summary>
        public Unit Undo()
        {
            if (!CanUndo) throw new InvalidOperationException("There is nothing to undo.");
            Unit unit = undoUnit;
            unit.Restore(undoCopy);
            undoUnit = null;
            Orders.RemoveAt(Orders.Count - 1);
            return unit;
        }

        void Remember(Unit unit)
        {
            undoUnit = unit;
            undoCopy = unit.Copy();
        }

        void Log(OrderKind kind, Unit unit, Hex target) =>
            Orders.Add(new Order { Kind = kind, Unit = Units.IndexOf(unit), Column = target.Column, Row = target.Row });

        /// <summary>Gives one logged order again.</summary>
        public void Give(Order order)
        {
            Hex target = Hex.FromColumnRow(order.Column, order.Row);
            switch (order.Kind)
            {
                case OrderKind.Move: Move(Units[order.Unit], target); break;
                case OrderKind.ChangeFormation: ChangeFormation(Units[order.Unit]); break;
                case OrderKind.Rest: Rest(Units[order.Unit]); break;
                case OrderKind.DigIn: DigIn(Units[order.Unit]); break;
                case OrderKind.Attack: Attack(Units[order.Unit], UnitAt(target), false); break;
                case OrderKind.Charge: Attack(Units[order.Unit], UnitAt(target), true); break;
                default: EndTurn(); break;
            }
        }

        /// <summary>Whether the unit takes orders now. A routed unit doesn't (MORALE-2).</summary>
        public bool MayOrder(Unit unit) => !Over && !unit.Gone && !unit.Routed && unit.Side == Active;

        void RequireRunning()
        {
            if (Over) throw new InvalidOperationException("The battle is over.");
        }

        void RequireOrders(Unit unit)
        {
            RequireRunning();
            if (unit.Side != Active) throw new InvalidOperationException($"It is not {unit.Side}'s turn.");
            if (!MayOrder(unit)) throw new InvalidOperationException($"{unit.Type.Name} doesn't take orders now.");
        }

        /// <summary>Everything that matters about the state, to compare two battles.</summary>
        public string Describe() =>
            $"turn {Turn} {Active} over {Over} green {Score(Side.Green).Total} tan {Score(Side.Tan).Total}\n" +
            string.Join("\n", Units.Select(u => u.ToString())) + "\n" + string.Join("\n", Flags.Select(f => f.ToString()));
    }

    public sealed class MovePath
    {
        public readonly IReadOnlyList<Hex> Hexes;
        public readonly int Cost;
        public MovePath(IReadOnlyList<Hex> hexes, int cost) { Hexes = hexes; Cost = cost; }
    }

    public enum OrderKind { Move, ChangeFormation, Rest, DigIn, Attack, Charge, EndTurn }

    [Serializable]
    public sealed class Order
    {
        public OrderKind Kind;
        public int Unit;
        public int Column;
        public int Row;
    }

    public enum EventKind { FormationChanged, Volley, HandToHand, Retreated, Routed, Destroyed, Surrendered, LeftMap, Advanced, Rallied, FlagTaken, BattleOver }

    /// <summary>One thing that happened while an order was carried out, in order, so the screen can show it.</summary>
    public sealed class BattleEvent
    {
        public EventKind Kind;
        Unit unit;
        /// <summary>Who it happened to. For a volley, who was hit.</summary>
        public Unit Unit
        {
            get => unit;
            set
            {
                // Later events may change the unit again, so keep how it was at this moment.
                unit = value;
                MenLeft = value.Men;
                Formation = value.FormationIndex;
            }
        }
        /// <summary>Who fired.</summary>
        public Unit Shooter;
        public int Losses;
        public int MenLeft { get; private set; }
        public int Formation { get; private set; }
        public Hex From;
        public IReadOnlyList<Hex> Path = new Hex[0];
        public Flag Flag;
    }

    /// <summary>A small random number maker that gives the same rolls on every computer.</summary>
    struct Dice
    {
        uint state;
        public Dice(uint seed) { state = seed; }

        uint Next()
        {
            unchecked
            {
                state += 0x9E3779B9;
                uint z = state;
                z = (z ^ (z >> 16)) * 0x21F0AAAD;
                z = (z ^ (z >> 15)) * 0x735A2D97;
                return z ^ (z >> 15);
            }
        }

        /// <summary>From -percent to +percent, as a multiplier around 1.</summary>
        public double Shift(int percent) => 1 + ((int)(Next() % (uint)(2 * percent + 1)) - percent) / 100.0;
    }
}
