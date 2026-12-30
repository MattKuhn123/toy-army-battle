using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>Where hexes sit in the scene. One unit is a metre; the ground is squashed to half height, like the art.</summary>
    public static class HexLayout
    {
        public const float Radius = 4f;
        public const float Squash = 0.5f;
        public const float LevelHeight = 0.6f;
        static readonly float Tall = Mathf.Sqrt(3) * Radius;

        public static Vector3 Ground(float x, float metresUpScreen) => new Vector3(x, metresUpScreen * Squash, 0);

        public static Vector3 Center(Hex h, int height = 0) =>
            Ground(1.5f * Radius * h.Q, -Tall * (h.R + h.Q / 2f)) + new Vector3(0, height * LevelHeight, 0);

        public static Vector3 Center(Map map, Hex h) => Center(h, map[h].Height);

        public static Vector3 Corner(int i, float size = 1f)
        {
            float a = Mathf.PI / 3 * i;
            return Ground(Mathf.Cos(a) * Radius * size, Mathf.Sin(a) * Radius * size);
        }

        /// <summary>The hex drawn under a point, allowing for hills. Null when off the map.</summary>
        public static Hex? At(Map map, Vector2 point)
        {
            Hex? best = null;
            float nearest = Radius * Radius;
            foreach (Hex h in map.Hexes)
            {
                Vector2 gap = point - (Vector2)Center(map, h);
                float d = new Vector2(gap.x, gap.y / Squash).sqrMagnitude;
                if (d <= nearest) { nearest = d; best = h; }
            }
            return best;
        }
    }
}
