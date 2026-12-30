using System.Collections.Generic;
using System.Linq;
using ToyArmy.Rules;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ToyArmy.Game
{
    /// <summary>Turns the pieces placed in a scene into a battle, and says what is wrong when it can't.</summary>
    public sealed class BattleSetup
    {
        public Battle Battle { get; private set; }
        public readonly Dictionary<Unit, UnitPiece> Units = new Dictionary<Unit, UnitPiece>();
        public readonly Dictionary<Flag, FlagPiece> Flags = new Dictionary<Flag, FlagPiece>();
        public readonly List<string> Problems = new List<string>();

        /// <summary>In the order of the Hierarchy, so the same scene always gives the same battle.</summary>
        static IEnumerable<T> InOrder<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<T>());

        public static BattleSetup Read(Scene scene, uint seed)
        {
            var setup = new BattleSetup();
            BattleGame game = InOrder<BattleGame>(scene).FirstOrDefault();
            if (game == null) { setup.Problems.Add("The scene has no Battle object."); return setup; }
            if (game.Numbers == null) setup.Problems.Add("The Battle object has no battle numbers.");
            if (game.Board == null || game.Board.Asset == null) setup.Problems.Add("The Map object has no map.");
            if (setup.Problems.Count > 0) return setup;
            Map map;
            try { map = game.Board.Asset.Read(); }
            catch (System.FormatException e) { setup.Problems.Add($"{game.Board.Asset.name}: {e.Message}"); return setup; }

            var battle = new Battle(map, game.Numbers.Rules, Mathf.Max(1, game.Turns), seed);
            foreach (UnitPiece piece in InOrder<UnitPiece>(scene))
            {
                string name = piece.gameObject.name;
                if (piece.Type == null || piece.Type.Rules.Formations.Length == 0) { setup.Problems.Add($"{name} has no unit type with formations."); continue; }
                if (piece.StartingFormation < 0 || piece.StartingFormation >= piece.Type.Rules.Formations.Length)
                {
                    setup.Problems.Add($"{name} starts in formation {piece.StartingFormation}, but has only {piece.Type.Rules.Formations.Length}.");
                    continue;
                }
                if (!setup.OnMap(map, piece)) continue;
                Unit there = battle.UnitAt(piece.Hex);
                if (there != null) { setup.Problems.Add($"{name} and {there.Id} are on the same hex, column {piece.Column}, row {piece.Row}."); continue; }
                Unit unit = battle.Add(name, piece.Type.Rules, piece.Side, piece.Hex, piece.StartingFormation);
                unit.Facing = piece.Facing;
                setup.Units[unit] = piece;
            }
            foreach (FlagPiece piece in InOrder<FlagPiece>(scene))
            {
                if (!setup.OnMap(map, piece)) continue;
                int value = piece.Value > 0 ? piece.Value : game.Numbers.Rules.FlagStartValue;
                setup.Flags[battle.AddFlag(piece.gameObject.name, piece.Hex, piece.Owner, value)] = piece;
            }
            foreach (Side side in new[] { Side.Green, Side.Tan })
                if (!battle.Standing(side).Any()) setup.Problems.Add($"{side} has no units.");
            if (setup.Problems.Count == 0) setup.Battle = battle;
            return setup;
        }

        bool OnMap(Map map, MapPiece piece)
        {
            if (map.Contains(piece.Hex)) return true;
            Problems.Add($"{piece.gameObject.name} is off the map, at column {piece.Column}, row {piece.Row}.");
            return false;
        }
    }
}
