using System.Collections.Generic;
using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>Draws the map as plain colored hexes, until there is terrain art.</summary>
    public sealed class Board : MonoBehaviour
    {
        const int GroundOrder = -30000;
        const int MarkOrder = -25000;

        Map map;
        Material material;
        MeshRenderer marks;

        static readonly Dictionary<string, Color> Colors = new Dictionary<string, Color>
        {
            ["grass"] = new Color(0.56f, 0.66f, 0.38f),
            ["forest"] = new Color(0.30f, 0.45f, 0.27f),
            ["town"] = new Color(0.72f, 0.62f, 0.52f),
            ["knoll"] = new Color(0.58f, 0.57f, 0.54f)
        };
        static readonly Color RoadColor = new Color(0.80f, 0.72f, 0.52f);
        static readonly Color SideColor = new Color(0.36f, 0.32f, 0.24f);

        public void Setup(Map m)
        {
            map = m;
            material = new Material(Shader.Find("Sprites/Default"));
            // Far hexes first, so near hills cover what is behind them.
            var order = new List<Hex>(m.Hexes);
            order.Sort((a, b) => HexLayout.Center(b).y.CompareTo(HexLayout.Center(a).y));
            var ground = new Shape();
            foreach (Hex h in order)
            {
                Tile tile = m[h];
                Vector3 c = HexLayout.Center(h, tile.Height);
                Color color = Colors[tile.Terrain] * (1 + 0.08f * tile.Height);
                color.a = 1;
                if (tile.Height > 0) ground.Skirt(c, tile.Height * HexLayout.LevelHeight, SideColor);
                ground.Fill(c, 1f, color * 0.86f + new Color(0, 0, 0, 0.14f));
                ground.Fill(c, 0.97f, color);
            }
            foreach (Hex h in order)
            {
                if (!m[h].Road) continue;
                foreach (Hex n in h.Neighbors())
                    if (m.Contains(n) && m[n].Road)
                    {
                        Vector3 a = HexLayout.Center(h, m[h].Height), b = HexLayout.Center(n, m[n].Height);
                        ground.Line(a, (a + b) / 2, 0.55f, RoadColor);
                    }
            }
            Renderer("ground", ground.ToMesh(), GroundOrder);
            marks = Renderer("marks", new Mesh(), MarkOrder);
        }

        /// <summary>Lightens the hexes a unit can reach and rings the selected one.</summary>
        public void Mark(Hex? selected, IEnumerable<Hex> reachable, IEnumerable<Hex> targets)
        {
            var shape = new Shape();
            foreach (Hex h in reachable) shape.Fill(HexLayout.Center(h, map[h].Height), 0.9f, new Color(1, 1, 1, 0.28f));
            foreach (Hex h in targets) shape.Ring(HexLayout.Center(h, map[h].Height), new Color(0.85f, 0.2f, 0.15f, 0.9f));
            if (selected is Hex s) shape.Ring(HexLayout.Center(s, map[s].Height), Color.white);
            marks.GetComponent<MeshFilter>().sharedMesh = shape.ToMesh();
        }

        MeshRenderer Renderer(string label, Mesh mesh, int order)
        {
            var o = new GameObject(label);
            o.transform.SetParent(transform, false);
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.sortingOrder = order;
            return r;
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
                var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(points);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
