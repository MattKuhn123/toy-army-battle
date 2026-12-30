using System.Collections.Generic;
using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>Draws the map as plain colored hexes, until there is terrain art. Also in the Scene view, where it can be painted.</summary>
    [ExecuteAlways]
    public sealed class Board : MonoBehaviour
    {
        const int GroundOrder = -30000;
        const int MarkOrder = -25000;

        [Tooltip("The map to draw. Select this object and use the brush below to paint it.")]
        public MapAsset Asset;
        [Tooltip("The colors come from here.")]
        public BattleNumbersAsset Numbers;

        Map map;
        Material material;
        MeshRenderer ground, marks;
        int drawn = -1;

        /// <summary>The map as it is now. Null when it can't be read.</summary>
        public Map Map { get { if (map == null) Redraw(); return map; } }

        static int Changes => MapAsset.Changes + BattleNumbersAsset.Changes;

        void OnEnable() => Redraw();
        void OnValidate() => drawn = -1;

        void OnDisable()
        {
            Scrap(ground);
            Scrap(marks);
            ground = marks = null;
            if (material != null) DestroyImmediate(material);
        }

        void Update()
        {
            if (!Application.isPlaying && drawn != Changes) Redraw();
        }

        public void Redraw()
        {
            drawn = Changes;
            if (Asset == null || Numbers == null) { map = null; return; }
            try { map = Asset.Read(); }
            catch (System.FormatException problem)
            {
                map = null;
                Debug.LogError($"{Asset.name}: {problem.Message}", Asset);
                return;
            }
            if (material == null) material = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
            if (ground == null) ground = Renderer("ground", GroundOrder);
            if (marks == null) marks = Renderer("marks", MarkOrder);
            Draw(ground, Ground());
        }

        Shape Ground()
        {
            // Far hexes first, so near hills cover what is behind them.
            var order = new List<Hex>(map.Hexes);
            order.Sort((a, b) => HexLayout.Center(b).y.CompareTo(HexLayout.Center(a).y));
            var shape = new Shape();
            foreach (Hex h in order)
            {
                Tile tile = map[h];
                Vector3 c = HexLayout.Center(h, tile.Height);
                Color color = Numbers.ColorOf(tile.Terrain) * (1 + 0.08f * tile.Height);
                color.a = 1;
                if (tile.Height > 0) shape.Skirt(c, tile.Height * HexLayout.LevelHeight, Numbers.HillsideColor);
                shape.Fill(c, 1f, color * 0.86f + new Color(0, 0, 0, 0.14f));
                shape.Fill(c, 0.97f, color);
            }
            foreach (Hex h in order)
            {
                if (!map[h].Road) continue;
                foreach (Hex n in h.Neighbors())
                    if (map.Contains(n) && map[n].Road)
                    {
                        Vector3 a = HexLayout.Center(map, h), b = HexLayout.Center(map, n);
                        shape.Line(a, (a + b) / 2, 0.55f, Numbers.RoadColor);
                    }
            }
            return shape;
        }

        /// <summary>Lightens the hexes a unit can reach and rings the selected one.</summary>
        public void Mark(Hex? selected, IEnumerable<Hex> reachable, IEnumerable<Hex> targets)
        {
            var shape = new Shape();
            foreach (Hex h in reachable) shape.Fill(HexLayout.Center(map, h), 0.9f, new Color(1, 1, 1, 0.5f));
            foreach (Hex h in targets) shape.Ring(HexLayout.Center(map, h), new Color(0.85f, 0.2f, 0.15f, 0.9f));
            if (selected is Hex s) shape.Ring(HexLayout.Center(map, s), new Color(0.13f, 0.17f, 0.13f));
            Draw(marks, shape);
        }

        MeshRenderer Renderer(string label, int order)
        {
            // Made again whenever the scene opens, so it isn't saved. Hidden, so a click selects the Map itself.
            var o = new GameObject(label) { hideFlags = HideFlags.HideAndDontSave };
            o.transform.SetParent(transform, false);
            o.AddComponent<MeshFilter>();
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.sortingOrder = order;
            return r;
        }

        static void Draw(MeshRenderer target, Shape shape)
        {
            var filter = target.GetComponent<MeshFilter>();
            if (filter.sharedMesh != null) DestroyImmediate(filter.sharedMesh);
            filter.sharedMesh = shape.ToMesh();
        }

        static void Scrap(MeshRenderer old)
        {
            if (old == null) return;
            DestroyImmediate(old.GetComponent<MeshFilter>().sharedMesh);
            DestroyImmediate(old.gameObject);
        }

        sealed class Shape
        {
            readonly List<Vector3> points = new List<Vector3>();
            readonly List<Color> colors = new List<Color>();
            readonly List<int> triangles = new List<int>();

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
            {
                int i = points.Count;
                points.AddRange(new[] { a, b, c, d });
                for (int k = 0; k < 4; k++) colors.Add(color);
                triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            public void Fill(Vector3 center, float size, Color color)
            {
                Vector3 P(int i) => center + HexLayout.Corner(i, size);
                Quad(P(0), P(1), P(2), P(3), color);
                Quad(P(0), P(3), P(4), P(5), color);
            }

            public void Skirt(Vector3 center, float drop, Color color)
            {
                var down = new Vector3(0, -drop, 0);
                for (int i = 3; i < 6; i++)
                {
                    Vector3 a = center + HexLayout.Corner(i), b = center + HexLayout.Corner(i + 1);
                    Quad(a, b, b + down, a + down, color);
                }
            }

            public void Ring(Vector3 center, Color color)
            {
                for (int i = 0; i < 6; i++)
                    Quad(center + HexLayout.Corner(i, 0.96f), center + HexLayout.Corner(i + 1, 0.96f),
                         center + HexLayout.Corner(i + 1, 0.88f), center + HexLayout.Corner(i, 0.88f), color);
            }

            public void Line(Vector3 a, Vector3 b, float halfWidth, Color color)
            {
                Vector3 along = (b - a).normalized;
                var side = new Vector3(-along.y, along.x * HexLayout.Squash + along.x * 0.2f, 0) * halfWidth;
                Quad(a + side, b + side, b - side, a - side, color);
            }

            public Mesh ToMesh()
            {
                var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
                mesh.SetVertices(points);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
