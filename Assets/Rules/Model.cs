using System;
using System.Collections.Generic;

namespace ToyArmy.Rules
{
    public enum Side { Green, Tan }

    /// <summary>One shape a unit can take: marching or combat, mounted or dismounted, moving or deployed.</summary>
    public sealed class Formation
    {
        public string Name = "";
        /// <summary>Points to enter each terrain. A terrain that is missing can't be entered.</summary>
        public Dictionary<string, int> Move = new Dictionary<string, int>();
        /// <summary>Points to enter a hex along a road. 0 means roads give no help in this formation.</summary>
        public int Road;
        /// <summary>Points to change out of this formation, by the terrain the unit stands on.</summary>
        public Dictionary<string, int> Change = new Dictionary<string, int>();
        /// <summary>Whether the unit controls the hexes around it (rule MOVE-4).</summary>
        public bool Controls;
        /// <summary>Which art to show.</summary>
        public string Art = "";
        public string MoveAnimation = "";
        public string StillAnimation = "";
        public string FireAnimation = "";
    }

    public sealed class UnitType
    {
        public string Id = "";
        public string Name = "";
        public int Points;
        public int Range;
        public List<Formation> Formations = new List<Formation>();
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
        public Formation Formation => Type.Formations[FormationIndex];

        public Unit(string id, UnitType type, Side side, Hex position)
        {
            Id = id; Type = type; Side = side; Position = position; TurnStart = position;
            Points = type.Points;
            Facing = side == Side.Green ? Direction.UpRight : Direction.DownLeft;
        }
    }

    public sealed class Tile
    {
        public string Terrain = "grass";
        public int Height;
        public bool Road;
    }

    public sealed class Map
    {
        readonly Dictionary<Hex, Tile> tiles = new Dictionary<Hex, Tile>();
        public int Columns { get; }
        public int Rows { get; }

        public Map(int columns, int rows)
        {
            Columns = columns; Rows = rows;
            for (int c = 0; c < columns; c++)
                for (int r = 0; r < rows; r++)
                    tiles[Hex.FromColumnRow(c, r)] = new Tile();
        }

        public bool Contains(Hex h) => tiles.ContainsKey(h);
        public Tile this[Hex h] => tiles[h];
        public IEnumerable<Hex> Hexes => tiles.Keys;

        /// <summary>
        /// Reads a map drawn as text. Each cell is a terrain letter (g grass, f forest, t town, k rocky knoll)
        /// in upper case when a road runs through it, followed by its height.
        /// </summary>
        public static Map Parse(IReadOnlyList<string> rows)
        {
            if (rows == null || rows.Count == 0) throw new FormatException("The map has no rows.");
            int columns = rows[0].Split(' ').Length;
            var map = new Map(columns, rows.Count);
            for (int r = 0; r < rows.Count; r++)
            {
                string[] cells = rows[r].Split(' ');
                if (cells.Length != columns) throw new FormatException($"Map row {r} has {cells.Length} cells, not {columns}.");
                for (int c = 0; c < columns; c++)
                {
                    string cell = cells[c];
                    if (cell.Length < 2 || !int.TryParse(cell.Substring(1), out int height))
                        throw new FormatException($"Map cell '{cell}' in row {r} is not a letter and a height.");
                    Tile tile = map[Hex.FromColumnRow(c, r)];
                    tile.Terrain = TerrainFor(char.ToLowerInvariant(cell[0]));
                    tile.Road = char.IsUpper(cell[0]);
                    tile.Height = height;
                }
            }
            return map;
        }

        static string TerrainFor(char letter)
        {
            switch (letter)
            {
                case 'g': return "grass";
                case 'f': return "forest";
                case 't': return "town";
                case 'k': return "knoll";
                default: throw new FormatException($"Unknown terrain letter '{letter}'.");
            }
        }
    }
}
