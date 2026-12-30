using System;
using System.Collections.Generic;
using System.Linq;

namespace ToyArmy.Rules
{
    public sealed partial class Battle
    {
        /// <summary>Points this attack would cost, or null if the unit can never make it from here.</summary>
        public int? AttackCost(Unit unit, Unit target)
        {
            if (target == null || target.Gone || target.Side == unit.Side) return null;
            Formation f = unit.Formation;
            int cost = 0;
            if (!f.CanAttack)
            {
                if (!f.ChangesToAttack || !(ChangeCost(unit) is int change)) return null;
                cost = change;
                f = unit.Type.Formations[(unit.FormationIndex + 1) % unit.Type.Formations.Length];
            }
            if (!f.CanAttack || unit.Position.DistanceTo(target.Position) > unit.Type.Range) return null;
            Tile there = Map[target.Position];
            cost += f.Attack[there.Terrain];
            if (unit.Type.FiresFromDistance) return cost;
            if (Math.Abs(there.Height - Map[unit.Position].Height) > SteepestClimb || f.Move[there.Terrain] == 0) return null;
            return cost;
        }

        public bool CanAttack(Unit unit, Unit target, bool charge = false)
        {
            if (!MayOrder(unit) || !(AttackCost(unit, target) is int cost) || cost > unit.Points) return false;
            if (unit.Rounds < (charge ? 2 : 1)) return false;                                      // FIGHT-3, FIGHT-9
            if (unit.Morale < (charge ? Numbers.MoraleToCharge : Numbers.MoraleToAttack)) return false;
            return !charge || AttackFormation(unit).CanCharge;
        }

        Formation AttackFormation(Unit unit) => !unit.Formation.CanAttack && unit.Formation.ChangesToAttack
            ? unit.Type.Formations[(unit.FormationIndex + 1) % unit.Type.Formations.Length] : unit.Formation;

        public IEnumerable<Unit> Targets(Unit unit) => Units.Where(e => CanAttack(unit, e));

        /// <summary>What an attack will probably do, before the dice.</summary>
        public AttackForecast Forecast(Unit unit, Unit target, bool charge = false)
        {
            // Try it on a copy of the shooter, because marching infantry changes formation first.
            Unit attacker = unit.Copy();
            if (!attacker.Formation.CanAttack) NextFormation(attacker);
            Exchange x = Plan(attacker, target);
            var f = new AttackForecast { Rear = x.Rear, Surprised = x.Surprised };
            if (x.DefenderFirst)
            {
                f.Taken = Expected(target, attacker, x.Reply);
                attacker.Men -= f.Taken;
                f.Dealt = Expected(attacker, target, x.Attack);
            }
            else
            {
                f.Dealt = Expected(attacker, target, x.Attack);
                Unit weaker = target.Copy();
                weaker.Men -= f.Dealt;
                if (x.Replies) f.Taken = Expected(weaker, attacker, x.Reply);
            }
            if (charge)
            {
                f.Dealt += Expected(attacker, target, 1, true);
                f.Taken += Expected(target, attacker, 1, true);
            }
            return f;
        }

        struct Exchange { public bool Rear, Surprised, Replies, DefenderFirst; public double Attack, Reply; }

        /// <summary>Who fires first, and how well: FIGHT-1, 4, 5, 6, 7 and 10.</summary>
        Exchange Plan(Unit attacker, Unit target)
        {
            var x = new Exchange { Attack = 1, Reply = 1 };
            int distance = attacker.Position.DistanceTo(target.Position);
            if (distance == 1)
                x.Rear = target.AttackedFrom.Contains(Hex.Opposite(target.Position.DirectionTo(attacker.Position)));
            x.Surprised = target.Formation.CanBeSurprised;
            x.Replies = !target.Type.IsCommander && !target.Routed && target.Rounds > 0 && target.Formation.FirePercent > 0;
            if (attacker.Type.FiresFromDistance)
                x.Replies &= attacker.Type.Guns > 0 && target.Type.Guns > 0 && distance <= target.Type.Range;
            x.DefenderFirst = x.Replies && !x.Rear && !x.Surprised && !attacker.Type.FiresFromDistance;
            if (x.Rear) x.Attack += Numbers.RearAttackPercent / 100.0;
            x.Reply = Math.Max(Numbers.LeastReplyPercent, 100 - Numbers.LessReplyPerAttackPercent * target.AttackedFrom.Count) / 100.0;
            if (x.Rear || x.Surprised) x.Reply = Math.Max(Numbers.LeastReplyPercent / 100.0, x.Reply * Numbers.WeakReplyPercent / 100.0);
            return x;
        }

        public List<BattleEvent> Attack(Unit attacker, Unit target, bool charge = false)
        {
            RequireOrders(attacker);
            if (!CanAttack(attacker, target, charge))
                throw new InvalidOperationException($"{attacker.Type.Name} can't {(charge ? "charge" : "attack")} there.");
            undoUnit = null; // TURN-2: attacks can't be taken back
            Log(charge ? OrderKind.Charge : OrderKind.Attack, attacker, target.Position);
            var events = new List<BattleEvent>();

            attacker.Points -= AttackCost(attacker, target).Value;
            if (!attacker.Formation.CanAttack)
            {
                NextFormation(attacker);
                events.Add(new BattleEvent { Kind = EventKind.FormationChanged, Unit = attacker });
            }
            Exchange x = Plan(attacker, target);
            Hex from = attacker.Position, ground = target.Position;
            Formation attackerForm = attacker.Formation, targetForm = target.Formation; // before anyone packs up and runs
            attacker.Facing = from.DirectionTo(ground);
            if (from.DistanceTo(ground) == 1) target.AttackedFrom.Add(ground.DirectionTo(from));
            if (x.Replies) target.Facing = ground.DirectionTo(from);

            // Each volley can break the unit it hits, which ends the exchange.
            bool fighting = true;
            void Fire(Unit shooter, Unit victim, double factor)
            {
                if (!fighting) return;
                shooter.Rounds--; // FIGHT-3
                Hit(shooter, victim, Roll(shooter, victim, factor), EventKind.Volley, events);
                if (Breaks(victim, shooter.Position, events)) fighting = false;
            }
            if (x.DefenderFirst) Fire(target, attacker, x.Reply);
            Fire(attacker, target, x.Attack);
            if (x.Replies && !x.DefenderFirst) Fire(target, attacker, x.Reply);

            // FIGHT-9: hand-to-hand, both at once.
            if (charge && fighting)
            {
                attacker.Rounds--;
                int dealt = Roll(attacker, target, 1, true), taken = Roll(target, attacker, 1, true);
                Hit(attacker, target, dealt, EventKind.HandToHand, events);
                Hit(target, attacker, taken, EventKind.HandToHand, events);
                Breaks(target, from, events);
                Breaks(attacker, ground, events);
            }

            // A unit fired at from a distance doesn't fight back, so only the shooter wears.
            Terrain field = Map[ground].Terrain;
            Wear(attacker, attackerForm.OrganizationLostAttacking[field], attackerForm.HealthLostAttacking[field]);
            if (!attacker.Type.FiresFromDistance) Wear(target, targetForm.OrganizationLostDefending[field], targetForm.HealthLostDefending[field]);

            // FIGHT-2: the attacker takes the hex if the defender left it.
            bool stands = !attacker.Gone && attacker.Position == from && !attacker.Routed;
            if (stands && !attacker.Type.FiresFromDistance && UnitAt(ground) == null)
            {
                Follow(attacker, new[] { ground });
                events.Add(new BattleEvent { Kind = EventKind.Advanced, Unit = attacker, From = from, Path = new[] { ground } });
            }
            CheckSidesLeft(events);
            return events;
        }

        static void Wear(Unit u, int organization, int health)
        {
            u.Organization = Math.Max(0, u.Organization - organization);
            u.Health = Math.Max(0, u.Health - health);
        }

        /// <summary>MORALE-1: losses lower morale. They also give points to both sides.</summary>
        void Hit(Unit shooter, Unit victim, int losses, EventKind kind, List<BattleEvent> events)
        {
            double percent = 100.0 * losses / victim.Type.Men;
            victim.Men -= losses;
            victim.Morale = Math.Max(0, victim.Morale - Numbers.MoraleLostPerVolley
                - (int)Math.Round(percent * Numbers.MoraleLostPerPercentOfMen, MidpointRounding.AwayFromZero));
            ScoreLosses(victim, losses);
            events.Add(new BattleEvent { Kind = kind, Unit = victim, Shooter = shooter, Losses = losses });
        }

        int Roll(Unit shooter, Unit target, double factor, bool handToHand = false) =>
            Limit(target, RawLosses(shooter, target, factor, handToHand) * dice.Shift(Numbers.DicePercent));

        int Expected(Unit shooter, Unit target, double factor, bool handToHand = false) =>
            Limit(target, RawLosses(shooter, target, factor, handToHand));

        int Limit(Unit target, double losses)
        {
            int most = (int)Math.Ceiling(target.Men * Numbers.MostOfTargetPercent / 100.0);
            return Math.Max(0, Math.Min(most, (int)Math.Round(losses, MidpointRounding.AwayFromZero)));
        }

        double RawLosses(Unit shooter, Unit target, double factor, bool handToHand)
        {
            double share = Math.Max(Numbers.LeastLossPercent, 100 - Numbers.LossPercentLessPerCover * Cover(target)) / 100.0;
            return Firepower(shooter, target, handToHand) * factor * Numbers.LossPercentOfFirepower / 100.0 * share;
        }

        /// <summary>Only combat-ready formations get cover; digging in adds to it.</summary>
        public int Cover(Unit unit)
        {
            if (!unit.Formation.CombatReady || unit.Routed) return 0;
            TerrainRules t = Numbers[Map[unit.Position].Terrain];
            return unit.DugIn ? t.CoverDugIn : t.Cover;
        }

        public double Firepower(Unit shooter, Unit target, bool handToHand = false)
        {
            UnitType type = shooter.Type;
            double strength;
            if (handToHand) strength = shooter.Men * type.HandToHand / 100.0;
            else if (type.Guns > 0)
            {
                int distance = Math.Max(1, shooter.Position.DistanceTo(target.Position));
                if (distance > type.Range) return 0;
                strength = GunsLeft(shooter) * type.GunPowerByRange[distance - 1] * Numbers.GunFactor;
            }
            else strength = shooter.Men * type.WeaponPower / 100.0;

            (int fireHelp, int organizationHelp) = CommanderHelp(shooter);
            double organization = Math.Min(Most, shooter.Organization + organizationHelp);
            return strength * shooter.Formation.FirePercent / 100.0
                * (shooter.Health + organization) / 200.0
                * (0.5 + shooter.Morale / 200.0)
                * (1 + fireHelp / 100.0)
                * HeightFactor(Map[shooter.Position].Height - Map[target.Position].Height);
        }

        public static int GunsLeft(Unit u) => (int)Math.Ceiling(u.Type.Guns * (double)u.Men / u.Type.Men);

        /// <summary>FIGHT-8.</summary>
        double HeightFactor(int levelsHigher)
        {
            int percent = Math.Abs(levelsHigher) >= 2 ? Numbers.TwoLevelsHigherPercent
                : levelsHigher != 0 ? Numbers.OneLevelHigherPercent : 0;
            return 1 + Math.Sign(levelsHigher) * percent / 100.0;
        }

        /// <summary>MORALE-4: extra firepower in percent, and extra organization.</summary>
        public (int Fire, int Organization) CommanderHelp(Unit unit)
        {
            if (unit.Type.IsCommander) return (0, 0);
            int fire = 0, organization = 0;
            foreach (Unit c in Standing(unit.Side).Where(c => c.Type.IsCommander && !c.Routed))
            {
                int distance = c.Position.DistanceTo(unit.Position);
                int half = distance <= Numbers.CommanderNear ? 1 : distance <= Numbers.CommanderFar ? 2 : 0;
                if (half == 0) continue;
                bool established = !c.Formation.CanMove;
                fire = Math.Max(fire, established ? Numbers.CommanderFirePercent / half : 0);
                organization = Math.Max(organization, Numbers.CommanderOrganization / half);
            }
            return (fire, organization);
        }
    }

    public sealed class AttackForecast
    {
        public int Dealt;
        public int Taken;
        public bool Rear;
        public bool Surprised;
    }
}
