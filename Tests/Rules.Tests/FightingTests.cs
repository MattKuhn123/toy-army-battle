using System;
using System.Collections.Generic;
using System.Linq;
using ToyArmy.Rules;
using Xunit;

public class FightingTests
{
    static Battle Field(params string[] rows) => new Battle(
        Map.Parse(rows.Length > 0 ? rows : Enumerable.Repeat(string.Join(" ", Enumerable.Repeat("g0", 13)), 13).ToArray()), Assets.Numbers);

    static Unit Add(Battle b, string type, Side side, int column, int row, int formation = 0) =>
        b.Add($"{type}{b.Units.Count}", Assets.Units[type], side, At(column, row), formation);

    static Hex At(int c, int r) => Hex.FromColumnRow(c, r);
    static BattleEvent[] Volleys(List<BattleEvent> events) => events.Where(e => e.Kind == EventKind.Volley).ToArray();

    /// <summary>Two combat-ready infantry units side by side, green above tan.</summary>
    static (Battle, Unit, Unit) Facing(int tanFormation = 1)
    {
        Battle b = Field();
        return (b, Add(b, "assault", Side.Green, 6, 5, 1), Add(b, "assault", Side.Tan, 6, 6, tanFormation));
    }

    [Fact]
    public void FIGHT_1_the_defender_fires_first_and_its_target_shoots_back_weaker()
    {
        (Battle b, Unit g, Unit t) = Facing();
        Assert.Equal(468, b.Firepower(g, t), 6); // the worked example in the spec
        AttackForecast f = b.Forecast(g, t);
        Assert.Equal(47, f.Taken);
        Assert.True(f.Dealt < f.Taken);
        BattleEvent[] v = Volleys(b.Attack(g, t));
        Assert.Equal(new[] { t, g }, v.Select(e => e.Shooter));
        Assert.All(v, e => Assert.InRange(e.Losses, 34, 54));
        Assert.Equal((1000 - v[0].Losses, 1000 - v[1].Losses), (g.Men, t.Men));
        Assert.Equal((79, 78, 76, 73), (g.Organization, g.Health, t.Organization, t.Health));
    }

    [Fact]
    public void FIGHT_1_attacks_cost_points_by_terrain_and_marching_infantry_changes_first()
    {
        Battle b = Field("g0", "g0", "f0", "f0");
        Unit g = Add(b, "assault", Side.Green, 0, 1), t = Add(b, "assault", Side.Tan, 0, 2, 1);
        Assert.Equal(3 + 10, b.AttackCost(g, t));
        g.FormationIndex = 1;
        Assert.Equal(10, b.AttackCost(g, t));
        b.Attack(g, t);
        Assert.Equal(3, g.Points);
        Assert.Equal((79, 77, 76, 75), (g.Organization, g.Health, t.Organization, t.Health)); // wear in forest

        b = Field();
        g = Add(b, "assault", Side.Green, 6, 5);
        t = Add(b, "assault", Side.Tan, 6, 6, 1);
        Assert.Equal(EventKind.FormationChanged, b.Attack(g, t)[0].Kind);
        Assert.Equal((3, "combat"), (g.Points, g.Formation.Name));
    }

    [Fact]
    public void FIGHT_1_cover_and_digging_in_cut_losses_down_to_a_quarter()
    {
        int Dealt(string cell, bool dug, int formation = 1)
        {
            Battle b = Field("g0", cell);
            Unit g = Add(b, "sniper", Side.Green, 0, 0), t = Add(b, "assault", Side.Tan, 0, 1, formation);
            t.DugIn = dug;
            g.Men = 2000; // enough to see the shares clearly
            return b.Forecast(g, t).Dealt;
        }
        int open = Dealt("g0", false);
        Assert.Equal(open * 0.84, Dealt("f0", false), 0.6);
        Assert.Equal(open * 0.68, Dealt("t0", false), 0.6);
        Assert.Equal(open * 0.84, Dealt("g0", true), 0.6);
        Assert.Equal(open * 0.60, Dealt("f0", true), 0.6);
        Assert.Equal(open, Dealt("f0", false, 0));
        Battle c = Field();
        Unit gun = Add(c, "siege_gun", Side.Tan, 0, 0, 1);
        c.Numbers[Terrain.Grass].Cover = 50;
        try { Assert.Equal(12, c.Forecast(Add(c, "assault", Side.Green, 0, 1, 1), gun).Dealt, 2.0); }
        finally { c.Numbers[Terrain.Grass].Cover = 0; }
    }

    [Fact]
    public void FIGHT_1_one_volley_takes_at_most_15_percent_and_a_tenth_left_is_destroyed()
    {
        Battle b = Field();
        Unit g = Add(b, "assault", Side.Green, 6, 5, 1), gun = Add(b, "siege_gun", Side.Tan, 6, 6);
        b.Attack(g, gun);
        Assert.Equal(90 - 14, gun.Men);
        Battle c = Field();
        g = Add(c, "assault", Side.Green, 6, 5, 1);
        Unit t = Add(c, "assault", Side.Tan, 6, 6);
        Add(c, "commander", Side.Tan, 0, 0);
        t.Men = 105;
        Assert.Contains(c.Attack(g, t), e => e.Kind == EventKind.Destroyed);
        Assert.Null(c.UnitAt(At(6, 7)));
    }

    [Fact]
    public void FIGHT_2_a_beaten_defender_leaves_and_the_attacker_takes_the_hex()
    {
        (Battle b, Unit g, Unit t) = Facing();
        t.Morale = 45;
        b.Attack(g, t);
        Assert.Equal((At(6, 6), 2), (g.Position, t.Position.DistanceTo(At(6, 6))));
        (b, g, t) = Facing();
        b.Attack(g, t);
        Assert.Equal((At(6, 5), At(6, 6)), (g.Position, t.Position));
    }

    [Fact]
    public void FIGHT_3_volleys_use_rounds_and_none_means_no_fire()
    {
        (Battle b, Unit g, Unit t) = Facing();
        t.Rounds = 0;
        Assert.Single(Volleys(b.Attack(g, t)));
        Assert.Equal((7, 0), (g.Rounds, t.Rounds));
        (b, g, t) = Facing();
        g.Rounds = 0;
        Assert.False(b.CanAttack(g, t));
    }

    [Fact]
    public void FIGHT_4_guns_and_snipers_get_no_return_fire_except_gun_against_gun()
    {
        Battle b = Field();
        Unit gun = Add(b, "siege_gun", Side.Green, 6, 2, 1), t = Add(b, "assault", Side.Tan, 6, 7, 1), far = Add(b, "assault", Side.Tan, 6, 8, 1);
        Assert.True(b.CanAttack(gun, t));
        Assert.False(b.CanAttack(gun, far));
        Assert.Equal(gun, Assert.Single(Volleys(b.Attack(gun, t))).Shooter);

        b = Field();
        Unit sniper = Add(b, "sniper", Side.Green, 6, 5);
        t = Add(b, "assault", Side.Tan, 6, 6, 1);
        Assert.Single(Volleys(b.Attack(sniper, t)));
        Assert.Equal(At(6, 5), sniper.Position);

        b = Field();
        gun = Add(b, "siege_gun", Side.Green, 6, 2, 1);
        Unit other = Add(b, "siege_gun", Side.Tan, 6, 6, 1);
        Assert.Equal(new[] { gun, other }, Volleys(b.Attack(gun, other)).Select(e => e.Shooter));
    }

    [Fact]
    public void FIGHT_5_a_second_attack_from_the_opposite_side_is_a_rear_attack()
    {
        Battle b = Field();
        Unit t = Add(b, "assault", Side.Tan, 6, 6, 1);
        Unit front = Add(b, "assault", Side.Green, 6, 5, 1), back = Add(b, "assault", Side.Green, 6, 7, 1), flank = Add(b, "assault", Side.Green, 5, 6, 1);
        Assert.False(b.Forecast(back, t).Rear);
        b.Attack(front, t);
        Assert.False(b.Forecast(flank, t).Rear);
        Assert.True(b.Forecast(back, t).Rear);
        Assert.Equal(70, b.Forecast(back, t).Dealt); // half as much again as 47
        Assert.Equal(back, Volleys(b.Attack(back, t))[0].Shooter);
        b.EndTurn();
        Assert.Empty(t.AttackedFrom);
    }

    [Theory]
    [InlineData("assault", true)] [InlineData("siege_gun", true)] [InlineData("half_track", false)]
    public void FIGHT_6_infantry_and_guns_on_the_move_are_surprised(string type, bool surprised)
    {
        Battle b = Field();
        Unit g = Add(b, "assault", Side.Green, 6, 5, 1), t = Add(b, type, Side.Tan, 6, 6);
        Assert.Equal(surprised, b.Forecast(g, t).Surprised);
        Assert.Equal(surprised ? g : t, Volleys(b.Attack(g, t))[0].Shooter);
    }

    [Fact]
    public void FIGHT_7_each_extra_attack_weakens_the_reply()
    {
        (Battle b, Unit g, Unit t) = Facing();
        t.AttackedFrom.Add(Direction.UpRight);
        Assert.Equal(40, b.Forecast(g, t).Taken); // 47 less 15%
        t.AttackedFrom.AddRange(Enumerable.Repeat(Direction.UpRight, 9));
        Assert.Equal(12, b.Forecast(g, t).Taken); // never below a quarter
    }

    [Theory]
    [InlineData("g0", 468)] [InlineData("g1", 514.8)] [InlineData("g2", 655.2)]
    public void FIGHT_8_height_changes_firepower(string cell, double firepower)
    {
        Battle b = Field(cell, "g0");
        Assert.Equal(firepower, b.Firepower(Add(b, "assault", Side.Green, 0, 0, 1), Add(b, "assault", Side.Tan, 0, 1, 1)), 6);
    }

    [Fact]
    public void FIGHT_8_firing_uphill_is_weaker()
    {
        Battle b = Field("g0", "g2");
        Assert.Equal(468 * 0.6, b.Firepower(Add(b, "assault", Side.Green, 0, 0, 1), Add(b, "assault", Side.Tan, 0, 1, 1)), 6);
    }

    [Fact]
    public void FIGHT_9_a_charge_needs_high_morale_and_two_rounds_and_adds_losses_for_both()
    {
        (Battle b, Unit g, Unit t) = Facing();
        g.Morale = 69;
        Assert.False(b.CanAttack(g, t, true));
        g.Morale = 80;
        g.Rounds = 1;
        Assert.False(b.CanAttack(g, t, true));
        g.Rounds = 8;
        List<BattleEvent> events = b.Attack(g, t, true);
        Assert.Equal(new[] { t, g }, events.Where(e => e.Kind == EventKind.HandToHand).Select(e => e.Unit));
        Assert.Equal((6, 7), (g.Rounds, t.Rounds));
        Assert.False(b.CanAttack(Add(b, "sniper", Side.Green, 5, 6), t, true));
    }

    [Fact]
    public void FIGHT_10_the_commander_never_attacks_and_always_retreats()
    {
        Battle b = Field();
        Unit g = Add(b, "assault", Side.Green, 6, 5, 1), c = Add(b, "commander", Side.Tan, 6, 6, 1);
        Assert.Null(b.AttackCost(c, g));
        List<BattleEvent> events = b.Attack(g, c);
        Assert.Single(Volleys(events));
        Assert.Contains(events, e => e.Kind == EventKind.Retreated && e.Unit == c);
        Assert.Equal(At(6, 6), g.Position);
        Assert.Equal("moving", c.Formation.Name);
    }

    [Fact]
    public void MORALE_1_losses_lower_morale()
    {
        (Battle b, Unit g, Unit t) = Facing();
        int lost = Volleys(b.Attack(g, t))[0].Losses;
        Assert.Equal(80 - 3 - (int)Math.Round(lost / 5.0, MidpointRounding.AwayFromZero), g.Morale);
    }

    [Fact]
    public void MORALE_2_a_routed_unit_runs_ignores_orders_and_rallies_near_its_commander()
    {
        (Battle b, Unit g, Unit t) = Facing();
        Unit c = Add(b, "commander", Side.Tan, 12, 9);
        t.Morale = 22;
        List<BattleEvent> events = b.Attack(g, t);
        Assert.Contains(events, e => e.Kind == EventKind.Routed && e.Unit == t);
        Assert.Equal(3, t.Position.DistanceTo(At(6, 6)));
        int before = t.Position.DistanceTo(c.Position), morale = t.Morale;
        b.EndTurn();
        Assert.True(t.Routed && !b.MayOrder(t));
        Assert.True(t.Position.DistanceTo(c.Position) < before);
        for (int i = 0; i < 6 && t.Routed; i++) b.EndTurn();
        Assert.False(t.Routed);
        Assert.True(t.Morale >= 40 && morale < 20);
    }

    [Fact]
    public void MORALE_2_without_a_commander_a_routed_unit_leaves_the_map()
    {
        Battle b = Field();
        Add(b, "assault", Side.Green, 0, 0, 1);
        Add(b, "assault", Side.Tan, 0, 12, 1);
        Unit t = Add(b, "assault", Side.Tan, 12, 6, 1);
        t.Routed = true;
        t.Morale = 0;
        Assert.Contains(b.EndTurn(), e => e.Kind == EventKind.LeftMap);
        Assert.True(t.Gone);
    }

    [Fact]
    public void MORALE_2_and_3_a_beaten_unit_with_nowhere_to_go_surrenders()
    {
        Battle b = Field("g0", "g0", "g3");
        Unit g = Add(b, "assault", Side.Green, 0, 0, 1), t = Add(b, "assault", Side.Tan, 0, 1, 1);
        Add(b, "commander", Side.Tan, 0, 2);
        t.Morale = 42;
        Assert.Contains(b.Attack(g, t), e => e.Kind == EventKind.Surrendered && e.Unit == t);
        Assert.Equal(At(0, 1), g.Position);
    }

    [Theory]
    [InlineData(1, 3, 10, 10)] [InlineData(1, 8, 5, 5)] [InlineData(1, 9, 0, 0)] [InlineData(0, 3, 0, 10)]
    public void MORALE_4_the_commander_helps_units_nearby(int formation, int distance, int fire, int organization)
    {
        Battle b = Field();
        Add(b, "commander", Side.Green, 6, 0, formation);
        Assert.Equal((fire, organization), b.CommanderHelp(Add(b, "assault", Side.Green, 6, distance, 1)));
    }

    [Fact]
    public void REST_1_only_unspent_units_rest_and_get_strength_back()
    {
        Battle b = Field();
        Unit u = Add(b, "assault", Side.Green, 6, 5);
        u.Rounds = 6;
        u.Morale = 95;
        b.Rest(u);
        Assert.Equal((88, 88, 99, 8, 0), (u.Health, u.Organization, u.Morale, u.Rounds, u.Points));
        Unit v = Add(b, "assault", Side.Green, 1, 1);
        b.Move(v, At(1, 2));
        Assert.False(b.CanRest(v));
        Assert.False(b.CanDigIn(v));
    }

    [Fact]
    public void REST_2_digging_in_lasts_until_the_unit_moves_and_not_in_towns()
    {
        Battle b = Field("g0 g0", "g0 g0", "t0 g0", "g0 g0", "g0 g0");
        Unit u = Add(b, "assault", Side.Green, 0, 0, 1);
        Add(b, "commander", Side.Tan, 1, 4);
        b.DigIn(u);
        Assert.Equal((2, 0), (b.Cover(u), u.Points));
        b.Undo();
        Assert.Equal((0, 13), (b.Cover(u), u.Points));
        b.DigIn(u);
        b.EndTurn();
        b.EndTurn();
        Assert.True(u.DugIn);
        b.Move(u, At(0, 1));
        Assert.False(u.DugIn);
        Assert.False(b.CanDigIn(Add(b, "assault", Side.Green, 0, 2, 1)));
        Assert.False(b.CanDigIn(Add(b, "assault", Side.Green, 0, 0, 0)));
    }

    [Fact]
    public void TURN_2_an_attack_cannot_be_undone()
    {
        (Battle b, Unit g, Unit t) = Facing();
        b.Move(Add(b, "assault", Side.Green, 0, 0), At(0, 1));
        b.Attack(g, t);
        Assert.False(b.CanUndo);
    }

    [Fact]
    public void WIN_1_flags_change_hands_pay_and_change_value()
    {
        Battle b = Field();
        Unit g = Add(b, "assault", Side.Green, 6, 5);
        Unit t = Add(b, "assault", Side.Tan, 12, 12);
        Flag f = b.AddFlag("Hill", At(6, 6), null, 5);
        b.Move(g, At(6, 6));
        Assert.Contains(b.EndTurn(), e => e.Kind == EventKind.FlagTaken);
        Assert.Equal((Side?)Side.Green, f.Owner);
        b.EndTurn();
        Assert.Equal((5, 4), (b.Score(Side.Green).Flags, f.Value));
        t.Position = At(6, 8);
        b.EndTurn();
        b.EndTurn();
        Assert.Equal((9, 5), (b.Score(Side.Green).Flags, f.Value));
    }

    [Fact]
    public void WIN_1_losses_and_broken_units_give_points()
    {
        (Battle b, Unit g, Unit t) = Facing();
        t.Rounds = 0;
        int lost = Volleys(b.Attack(g, t))[0].Losses;
        double worth = lost * (1 + lost / 1000.0);
        Assert.Equal((int)Math.Round(worth / 5), b.Score(Side.Green).Fighting);
        Assert.Equal((int)Math.Round(-worth * 0.75 / 5), b.Score(Side.Tan).Fighting);
        Assert.Equal((Result.Draw, (Side?)null), b.Outcome());
    }

    [Fact]
    public void WIN_2_the_battle_ends_after_the_last_turn()
    {
        (Battle b, Unit g, _) = Facing();
        for (int i = 0; i < 24; i++) { Assert.False(b.Over); b.EndTurn(); }
        Assert.True(b.Over);
        Assert.Equal(12, b.Turn);
        Assert.False(b.MayOrder(g));
        Assert.Throws<InvalidOperationException>(() => b.EndTurn());
    }

    [Fact]
    public void WIN_2_the_last_side_standing_wins()
    {
        (Battle b, Unit g, Unit t) = Facing();
        t.Men = 105;
        b.Attack(g, t);
        Assert.True(b.Over);
        Assert.Equal((Side?)Side.Green, b.Outcome().Winner);
    }
}
