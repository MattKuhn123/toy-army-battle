using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using ToyArmy.Rules;
using YamlDotNet.RepresentationModel;

/// <summary>Reads the game's own Unity assets, so the tests check the numbers people edit in the Inspector.</summary>
static class Assets
{
    public static readonly string Root = Find();
    public static readonly Dictionary<string, UnitType> Units = Directory.GetFiles(Path.Combine(Root, "Units"), "*.asset")
        .Select(f => (UnitType)Fill(typeof(UnitType), Fields(f)["Rules"])).ToDictionary(t => t.Id);
    public static readonly BattleNumbers Numbers =
        (BattleNumbers)Fill(typeof(BattleNumbers), Fields(Path.Combine(Root, "Numbers", "Battle numbers.asset"))["Rules"]);

    static string Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "Assets", "Units"))) return Path.Combine(d.FullName, "Assets");
        throw new DirectoryNotFoundException("Can't find the project's Assets folder.");
    }

    static YamlNode Fields(string file) => Documents(file).Single().Body["MonoBehaviour"];

    /// <summary>The objects in a Unity file, with their numbers inside it.</summary>
    static List<(string Id, YamlNode Body)> Documents(string file)
    {
        var found = new List<(string, YamlNode)>();
        foreach (string part in File.ReadAllText(file).Replace("\r", "").Split("\n--- ").Skip(1))
        {
            int end = part.IndexOf('\n');
            var yaml = new YamlStream();
            yaml.Load(new StringReader(part.Substring(end + 1)));
            found.Add((part.Substring(0, end).Split('&')[1].Split(' ')[0], yaml.Documents[0].RootNode));
        }
        return found;
    }

    static object Fill(Type type, YamlNode node)
    {
        if (type == typeof(string)) return ((YamlScalarNode)node).Value ?? "";
        if (type == typeof(bool)) return ((YamlScalarNode)node).Value == "1";
        if (type == typeof(int)) return int.Parse(((YamlScalarNode)node).Value, CultureInfo.InvariantCulture);
        if (type == typeof(float)) return float.Parse(((YamlScalarNode)node).Value, CultureInfo.InvariantCulture);
        if (type.IsEnum) return Enum.ToObject(type, int.Parse(((YamlScalarNode)node).Value));
        if (type.IsArray)
        {
            Type item = type.GetElementType();
            var items = new List<object>();
            if (node is YamlScalarNode packed) // Unity packs whole numbers as hexadecimal, lowest byte first
                for (int i = 0; i + 8 <= (packed.Value ?? "").Length; i += 8)
                    items.Add(BitConverter.ToInt32(Convert.FromHexString(packed.Value.Substring(i, 8))));
            else items.AddRange(((YamlSequenceNode)node).Select(n => Fill(item, n)));
            var array = Array.CreateInstance(item, items.Count);
            ((ICollection)items).CopyTo(array, 0);
            return array;
        }
        object made = Activator.CreateInstance(type);
        foreach (FieldInfo f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            f.SetValue(made, Fill(f.FieldType, node[f.Name]));
        return made;
    }

    static string Guid(string file) => File.ReadLines(file + ".meta").First(l => l.StartsWith("guid:")).Substring(6).Trim();

    /// <summary>The battle as it is laid out in its scene, with the map, units and flags placed there.</summary>
    public static Battle FirstBattle(uint seed)
    {
        var prefabs = Directory.GetFiles(Path.Combine(Root, "Units"), "*.prefab").ToDictionary(Guid, f => f);
        string flag = Guid(Path.Combine(Root, "Battles", "Flag.prefab"));
        YamlNode map = Fields(Path.Combine(Root, "Battles", "First battle map.asset"));
        var battle = new Battle(Map.Parse(((YamlSequenceNode)map["Rows"]).Select(n => ((YamlScalarNode)n).Value).ToList()), Numbers, 12, seed);
        foreach (var (_, body) in Documents(Path.Combine(Root, "Battles", "First battle.unity")))
        {
            if (!((YamlMappingNode)body).Children.ContainsKey("PrefabInstance")) continue;
            YamlNode piece = body["PrefabInstance"];
            var set = new Dictionary<string, string>();
            foreach (YamlNode m in (YamlSequenceNode)piece["m_Modification"]["m_Modifications"])
                set[((YamlScalarNode)m["propertyPath"]).Value] = ((YamlScalarNode)m["value"]).Value;
            int Get(string name) => set.TryGetValue(name, out string v) ? int.Parse(v) : 0;
            string prefab = ((YamlScalarNode)piece["m_SourcePrefab"]["guid"]).Value;
            Hex at = Hex.FromColumnRow(Get("Column"), Get("Row"));
            if (prefab == flag)
            {
                int holder = Get("Holder");
                battle.AddFlag(set["m_Name"], at, holder == 0 ? (Side?)null : (Side)(holder - 1), Numbers.FlagStartValue);
            }
            else if (prefabs.TryGetValue(prefab, out string file))
                battle.Add(set["m_Name"], Units.Values.Single(u => u.Name == Path.GetFileNameWithoutExtension(file)), (Side)Get("Side"), at, Get("StartingFormation"));
        }
        return battle;
    }
}
