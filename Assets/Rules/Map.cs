using System;
using System.Collections.Generic;

namespace ToyArmy.Rules
{
    public sealed class Tile
    {
        public Terrain Terrain = Terrain.Grass;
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
                    int terrain = Letters.IndexOf(char.ToLowerInvariant(cell[0]));
                    if (terrain < 0) throw new FormatException($"Unknown terrain letter '{cell[0]}'.");
                    Tile tile = map[Hex.FromColumnRow(c, r)];
                    tile.Terrain = (Terrain)terrain;
                    tile.Road = char.IsUpper(cell[0]);
                    tile.Height = height;
                }
            }
            return map;
        }

        const string Letters = "gftk"; // in the order of Terrain

        /// <summary>The opposite of Parse.</summary>
        public string[] ToRows()
        {
            var rows = new string[Rows];
            for (int r = 0; r < Rows; r++)
            {
                var cells = new string[Columns];
                for (int c = 0; c < Columns; c++)
                {
                    Tile t = tiles[Hex.FromColumnRow(c, r)];
                    char letter = Letters[(int)t.Terrain];
                    cells[c] = (t.Road ? char.ToUpperInvariant(letter) : letter) + t.Height.ToString();
                }
                rows[r] = string.Join(" ", cells);
            }
            return rows;
        }
    }
}
