using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace ToyArmy.Rules
{
    /// <summary>Reads the data files: unit types and battles.</summary>
    public static class DataFiles
    {
        sealed class UnitsFile { public List<UnitType> Units = new List<UnitType>(); }

        sealed class BattleFile
        {
            public string Name = "";
            public List<string> Map = new List<string>();
            public List<Placement> Units = new List<Placement>();
        }

        sealed class Placement
        {
            public string Type = "";
            public Side Side;
            public int Column;
            public int Row;
        }

        public static Dictionary<string, UnitType> ReadUnits(string json)
        {
            var types = JsonConvert.DeserializeObject<UnitsFile>(json).Units.ToDictionary(u => u.Id);
            foreach (UnitType t in types.Values)
                if (t.Formations.Count == 0) throw new FormatException($"{t.Id} has no formations.");
            return types;
        }

        public static Battle ReadBattle(string json, IReadOnlyDictionary<string, UnitType> types)
        {
            BattleFile file = JsonConvert.DeserializeObject<BattleFile>(json);
            var battle = new Battle(ToyArmy.Rules.Map.Parse(file.Map));
            foreach (Placement p in file.Units)
            {
                if (!types.TryGetValue(p.Type, out UnitType type)) throw new FormatException($"Unknown unit type '{p.Type}'.");
                Hex at = Hex.FromColumnRow(p.Column, p.Row);
                if (!battle.Map.Contains(at)) throw new FormatException($"{p.Type} is off the map at {at}.");
                if (battle.UnitAt(at) != null) throw new FormatException($"Two units share {at}.");
                battle.Units.Add(new Unit($"{p.Type}_{battle.Units.Count + 1}", type, p.Side, at));
            }
            return battle;
        }
    }
}
