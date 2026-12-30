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
        public Color GrassColor = new Color(0.72f, 0.76f, 0.66f);
        public Color ForestColor = new Color(0.48f, 0.58f, 0.50f);
        public Color TownColor = new Color(0.68f, 0.60f, 0.57f);
        public Color KnollColor = new Color(0.60f, 0.60f, 0.63f);
        public Color RoadColor = new Color(0.87f, 0.84f, 0.76f);
        public Color HillsideColor = new Color(0.42f, 0.40f, 0.35f);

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
