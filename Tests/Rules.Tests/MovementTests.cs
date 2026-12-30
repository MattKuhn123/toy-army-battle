using System;
using System.IO;
using System.Linq;
using ToyArmy.Rules;
using Xunit;

public class MovementTests
{
    static string Data(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", name));
    static readonly System.Collections.Generic.Dictionary<string, UnitType> Types = DataFiles.ReadUnits(Data("units.json"));

    static Battle Field(params string[] rows) =>
        new Battle(Map.Parse(rows.Length > 0 ? rows : Enumerable.Repeat(string.Join(" ", Enumerable.Repeat("g0", 9)), 9).ToArray()));

    static Unit Add(Battle b, string type, Side side, int column, int row, int formation = 0)
    {
        var u = new Unit($"{type}{b.Units.Count}", Types[type], side, Hex.FromColumnRow(column, row)) { FormationIndex = formation };
        b.Units.Add(u);
        return u;
    }

    static Hex At(int c, int r) => Hex.FromColumnRow(c, r);

    [Theory]
    [InlineData(Direction.Down)] [InlineData(Direction.DownRight)] [InlineData(Direction.UpRight)]
    [InlineData(Direction.Up)] [InlineData(Direction.UpLeft)] [InlineData(Direction.DownLeft)]
    public void HEX_facing_matches_the_neighbor_on_that_side(Direction d)
    {
        var h = new Hex(3, 2);
        Assert.Equal(d, h.DirectionTo(h.Neighbor(d)));
        Assert.Equal(h, h.Neighbor(d).Neighbor(Hex.Opposite(d)));
    }

    [Fact]
    public void HEX_columns_and_rows_survive_the_round_trip()
    {
        for (int c = 0; c < 5; c++)
            for (int r = 0; r < 5; r++)
                Assert.Equal((c, r), (At(c, r).Column, At(c, r).Row));
    }

    [Fact]
    public void TURN_1_points_come_back_when_the_sides_turn_starts()
    {
        Battle b = Field();
        Unit green = Add(b, "assault", Side.Green, 1, 1), tan = Add(b, "assault", Side.Tan, 7, 7);
        b.Move(green, At(1, 2));
        Assert.Throws<InvalidOperationException>(() => b.Move(tan, At(7, 6)));
        b.EndTurn();
        Assert.Equal(10, green.Points);
        Assert.Equal((Side.Tan, 1), (b.Active, b.Turn));
        b.EndTurn();
        Assert.Equal(13, green.Points);
        Assert.Equal((Side.Green, 2), (b.Active, b.Turn));
    }

    [Fact]
    public void TURN_2_undo_takes_back_only_the_last_order()
    {
        Battle b = Field();
        Unit u = Add(b, "assault", Side.Green, 4, 4);
        b.Move(u, At(4, 5));
        b.ChangeFormation(u);
        b.Undo();
        Assert.Equal((At(4, 5), 0, 10), (u.Position, u.FormationIndex, u.Points));
        Assert.False(b.CanUndo);
    }

    [Theory]
    [InlineData("g0", 3)] [InlineData("f0", 6)] [InlineData("k0", 8)] [InlineData("t0", 3)] [InlineData("g1", 4)] [InlineData("g2", 5)]
    public void MOVE_1_terrain_and_climb_cost_points(string cell, int cost)
    {
        Battle b = Field("g0", cell);
        Unit u = Add(b, "assault", Side.Green, 0, 0);
        Assert.Equal(cost, b.StepCost(u, At(0, 0), At(0, 1)));
    }

    [Fact]
    public void MOVE_1_three_levels_is_too_steep()
    {
        Battle b = Field("g0", "g3");
        Assert.Null(b.StepCost(Add(b, "assault", Side.Green, 0, 0), At(0, 0), At(0, 1)));
    }

    [Fact]
    public void MOVE_2_roads_help_only_marching_units_and_only_when_both_hexes_have_one()
    {
        Battle b = Field("G0", "F0", "f0");
        Unit u = Add(b, "assault", Side.Green, 0, 0);
        Assert.Equal(2, b.StepCost(u, At(0, 0), At(0, 1)));
        Assert.Equal(6, b.StepCost(u, At(0, 1), At(0, 2)));
        u.FormationIndex = 1;
        Assert.Equal(8, b.StepCost(u, At(0, 0), At(0, 1)));
    }

    [Fact]
    public void MOVE_3_units_pass_through_friends_but_never_stop_on_them_or_cross_enemies()
    {
        Battle b = Field("g0", "g0", "g0", "g0");
        Unit u = Add(b, "assault", Side.Green, 0, 0);
        Unit other = Add(b, "commander", Side.Green, 0, 1);
        var reach = b.Reachable(u);
        Assert.False(reach.ContainsKey(At(0, 1)));
        Assert.True(reach.ContainsKey(At(0, 2)));
        b.Units.Remove(other);
        Add(b, "commander", Side.Tan, 0, 1);
        Assert.Empty(b.Reachable(u));
    }

    [Fact]
    public void MOVE_4_a_unit_stops_after_entering_a_controlled_hex()
    {
        // A corridor two hexes wide, so there is no way round.
        Battle b = Field("g0 g0", "g0 g0", "g0 g0", "g0 g0", "g0 g0");
        Unit u = Add(b, "assault", Side.Green, 0, 0);
        Add(b, "assault", Side.Tan, 1, 2, 1); // in combat formation
        Assert.True(b.IsControlled(u, At(0, 2)));
        Assert.True(b.IsControlled(u, At(0, 3)));
        var reach = b.Reachable(u);
        Assert.True(reach.ContainsKey(At(0, 2)));
        Assert.False(reach.ContainsKey(At(0, 3)));
        // Giving two orders must not get round the rule.
        b.Move(u, At(0, 2));
        Assert.False(b.Reachable(u).ContainsKey(At(0, 3)));
        // Next turn it began in a controlled hex, so it may push on.
        b.EndTurn();
        b.EndTurn();
        Assert.True(b.Reachable(u).ContainsKey(At(0, 3)));
    }

    [Fact]
    public void MOVE_4_a_unit_that_began_its_turn_in_control_may_take_one_step()
    {
        Battle b = Field();
        Unit u = Add(b, "assault", Side.Green, 4, 3);
        Add(b, "assault", Side.Tan, 5, 3, 1);
        Assert.True(b.Reachable(u).ContainsKey(At(4, 4)));
    }

    [Fact]
    public void MOVE_4_marching_units_control_nothing()
    {
        Battle b = Field();
        Unit u = Add(b, "assault", Side.Green, 4, 1);
        Add(b, "assault", Side.Tan, 5, 3);
        Assert.False(b.IsControlled(u, At(4, 3)));
    }

    [Fact]
    public void FORM_1_changing_costs_points_and_needs_enough_of_them()
    {
        Battle b = Field();
        Unit u = Add(b, "assault", Side.Green, 4, 4);
        b.ChangeFormation(u);
        Assert.Equal(("combat", 10), (u.Formation.Name, u.Points));
        u.Points = 3;
        Assert.False(b.CanChangeFormation(u));
        Unit sniper = Add(b, "sniper", Side.Green, 0, 0);
        Assert.False(b.CanChangeFormation(sniper));
    }

    [Fact]
    public void FORM_2_a_deployed_siege_gun_cannot_move()
    {
        Battle b = Field();
        Unit gun = Add(b, "siege_gun", Side.Green, 4, 4);
        Assert.NotEmpty(b.Reachable(gun));
        b.ChangeFormation(gun);
        Assert.Empty(b.Reachable(gun));
    }

    [Fact]
    public void DATA_the_art_check_battle_loads()
    {
        Battle b = DataFiles.ReadBattle(Data("art_check.json"), Types);
        Assert.Equal(4, b.Units.Count);
        Assert.All(b.Units.Where(u => u.Side == Side.Green), u => Assert.NotEmpty(b.Reachable(u)));
    }
}
