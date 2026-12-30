using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>The numbers behind the fighting, and the colors of the map, to edit in the Inspector.</summary>
    [CreateAssetMenu(menuName = "Toy Army/Battle numbers", fileName = "Battle numbers")]
    public sealed class BattleNumbersAsset : ScriptableObject
    {
        public BattleNumbers Rules = new BattleNumbers();

        [Header("Map colors")]
        public Color GrassColor = new Color(0.56f, 0.66f, 0.38f);
        public Color ForestColor = new Color(0.30f, 0.45f, 0.27f);
        public Color TownColor = new Color(0.72f, 0.62f, 0.52f);
        public Color KnollColor = new Color(0.58f, 0.57f, 0.54f);
        public Color RoadColor = new Color(0.80f, 0.72f, 0.52f);
        public Color HillsideColor = new Color(0.36f, 0.32f, 0.24f);

        public Color ColorOf(ToyArmy.Rules.Terrain terrain)
        {
            switch (terrain)
            {
                case ToyArmy.Rules.Terrain.Grass: return GrassColor;
                case ToyArmy.Rules.Terrain.Forest: return ForestColor;
                case ToyArmy.Rules.Terrain.Town: return TownColor;
                default: return KnollColor;
            }
        }

        /// <summary>Goes up on every change in the Inspector, so the map in the Scene view redraws.</summary>
        public static int Changes { get; private set; }
        void OnValidate() => Changes++;
    }
}
