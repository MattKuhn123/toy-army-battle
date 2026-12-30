using System.Linq;
using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>
    /// A map, as rows of cells. Paint it in the Scene view with the Map object selected.
    /// Each cell is a terrain letter (g grass, f forest, t town, k rocky knoll), in upper case where a road runs, and a height.
    /// </summary>
    [CreateAssetMenu(menuName = "Toy Army/Map", fileName = "New map")]
    public sealed class MapAsset : ScriptableObject
    {
        public string[] Rows = Enumerable.Repeat(string.Join(" ", Enumerable.Repeat("g0", 25)), 20).ToArray();

        public Map Read() => Map.Parse(Rows);

        /// <summary>Goes up on every change, so the map in the Scene view redraws.</summary>
        public static int Changes { get; private set; }
        void OnValidate() => Changes++;
    }
}
