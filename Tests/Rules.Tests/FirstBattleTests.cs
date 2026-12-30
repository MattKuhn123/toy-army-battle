using System;
using System.Collections.Generic;
using System.Linq;
using ToyArmy.Rules;
using Xunit;
using Xunit.Abstractions;

/// <summary>Plays the battle laid out in the scene, from the first turn to the last.</summary>
public class FirstBattleTests
{
    readonly ITestOutputHelper output;
    public FirstBattleTests(ITestOutputHelper output) { this.output = output; }

    [Fact]
    public void SCENE_has_the_map_and_units_the_spec_asks_for()
    {
        Battle b = Assets.FirstBattle(1);
        Assert.Equal((25, 20, 3), (b.Map.Columns, b.Map.Rows, b.Flags.Count));
        var expected = new Dictionary<string, int> { ["commander"] = 1, ["assault"] = 3, ["half_track"] = 1, ["sniper"] = 1, ["siege_gun"] = 1 };
        foreach (Side side in new[] { Side.Green, Side.Tan })
            Assert.Equal(expected.OrderBy(e => e.Key), b.Standing(side).GroupBy(u => u.Type.Id).ToDictionary(g => g.Key, g => g.Count()).OrderBy(e => e.Key));
        Assert.All(b.Standing(Side.Green), u => Assert.NotEmpty(b.Reachable(u)));
        Assert.Equal(b.Map.ToRows(), Map.Parse(b.Map.ToRows()).ToRows());
    }

    [Fact]
    public void REPLAY_the_same_orders_give_the_same_battle()
    {
        for (uint seed = 1; seed <= 10; seed++)
        {
            Battle played = Play(seed);
            Battle again = Assets.FirstBattle(seed);
            foreach (Order o in played.Orders.ToList()) again.Give(o);
            Assert.Equal(played.Describe(), again.Describe());
        }
    }

    [Fact]
    public void BATTLES_end_with_a_winner_often_enough_and_favor_neither_side()
    {
        var results = new Dictionary<string, int>();
        int games = 100, volleys = 0, broken = 0;
        for (uint seed = 1; seed <= games; seed++)
        {
            Battle b = Play(seed);
            (Result r, Side? w) = b.Outcome();
            string key = $"{r} {w}";
            results[key] = results.TryGetValue(key, out int n) ? n + 1 : 1;
            volleys += b.Orders.Count(o => o.Kind == OrderKind.Attack || o.Kind == OrderKind.Charge);
            broken += b.Units.Count(u => u.Gone);
            if (seed <= 5) output.WriteLine($"{key} on turn {b.Turn}: {b.Score(Side.Green).Flags}+{b.Score(Side.Green).Fighting} to {b.Score(Side.Tan).Flags}+{b.Score(Side.Tan).Fighting}");
        }
        output.WriteLine(string.Join(", ", results.OrderBy(r => r.Key).Select(r => $"{r.Key} {r.Value}")));
        output.WriteLine($"attacks a game {volleys / (double)games:0.0}, units lost a game {broken / (double)games:0.0}");
        int Wins(Side s) => results.Where(r => r.Key.EndsWith(s.ToString())).Sum(r => r.Value);
        Assert.True(Wins(Side.Green) + Wins(Side.Tan) > games / 3);
        Assert.InRange(Wins(Side.Green) - Wins(Side.Tan), -games / 4, games / 4);
    }

    /// <summary>A simple player for both sides: attacks when it looks worthwhile, otherwise heads for a flag it doesn't hold.</summary>
    static Battle Play(uint seed)
    {
        Battle b = Assets.FirstBattle(seed);
        var random = new Random((int)seed);
        while (!b.Over)
        {
            foreach (Unit u in b.Standing(b.Active).OrderBy(_ => random.Next()).ToList())
            {
                for (int i = 0; i < 4 && !b.Over && b.MayOrder(u); i++) if (!Act(b, u, random)) break;
                if (b.Over) return b;
            }
            Check(b);
            b.EndTurn();
            Check(b);
        }
        return b;
    }

    static bool Act(Battle b, Unit u, Random random)
    {
        var target = b.Targets(u).Select(t => (Unit: t, F: b.Forecast(u, t))).OrderByDescending(t => t.F.Dealt - 0.7 * t.F.Taken).FirstOrDefault();
        if (target.Unit != null && target.F.Dealt >= 0.6 * target.F.Taken)
        {
            b.Attack(u, target.Unit, b.CanAttack(u, target.Unit, true) && random.Next(4) == 0);
            return true;
        }
        if ((u.Morale < 50 || u.Rounds < 2) && b.CanRest(u)) { b.Rest(u); return false; }
        if (u.Type.IsCommander) return false;
        List<Unit> enemies = b.Standing(Battle.Other(u.Side)).ToList();
        int nearest = enemies.Min(e => e.Position.DistanceTo(u.Position));
        if (u.Formation.Move.Grass == 0) { if (nearest <= u.Type.Range || !b.CanChangeFormation(u)) return false; b.ChangeFormation(u); return true; }
        if (u.Type.Guns > 0 && nearest <= 4 && b.CanChangeFormation(u)) { b.ChangeFormation(u); return true; }
        List<Hex> goals = b.Flags.Where(f => f.Owner != u.Side).Select(f => f.Position).Concat(enemies.Select(e => e.Position)).ToList();
        Hex goal = goals.OrderBy(h => h.DistanceTo(u.Position)).ThenBy(_ => random.Next()).First();
        var move = b.Reachable(u).Where(m => m.Key.DistanceTo(goal) < u.Position.DistanceTo(goal))
            .OrderBy(m => m.Key.DistanceTo(goal)).ThenBy(m => m.Value.Cost).ThenBy(_ => random.Next()).Select(m => (Hex?)m.Key).FirstOrDefault();
        if (move == null) { if (b.CanDigIn(u)) b.DigIn(u); return false; }
        b.Move(u, move.Value);
        return true;
    }

    /// <summary>Things that must be true after any order.</summary>
    static void Check(Battle b)
    {
        List<Unit> standing = b.Units.Where(u => !u.Gone).ToList();
        Assert.Equal(standing.Count, standing.Select(u => u.Position).Distinct().Count());
        Assert.All(standing, u =>
        {
            Assert.True(b.Map.Contains(u.Position));
            Assert.InRange(u.Morale, 0, 99);
            Assert.InRange(u.Health, 0, 99);
            Assert.InRange(u.Organization, 0, 99);
            Assert.InRange(u.Rounds, 0, u.Type.Rounds);
            Assert.InRange(u.Men, 1, u.Type.Men);
            Assert.True(u.Points >= 0);
        });
    }
}
