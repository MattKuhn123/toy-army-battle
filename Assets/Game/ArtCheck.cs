using System.Collections.Generic;
using System.Linq;
using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>Stage 1: a small map where units can be selected, moved and fired. Firing shows the art only; nobody is hurt yet.</summary>
    public sealed class ArtCheck : MonoBehaviour
    {
        public Battle Battle { get; private set; }
        public Camera Camera { get; private set; }
        readonly Dictionary<Unit, UnitGroup> groups = new Dictionary<Unit, UnitGroup>();
        Board board;
        Unit selected;
        string message = "Click a green unit.";
        Vector2Int framed;
        bool panel;
        const float PanelWidth = 330, PanelHeight = 190;
        static float GuiScale => Mathf.Max(1f, Screen.height / 720f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (FindAnyObjectByType<ArtCheck>() == null) Create(true);
        }

        public static ArtCheck Create(bool useSceneCamera)
        {
            var check = new GameObject("Art check").AddComponent<ArtCheck>();
            check.Build(useSceneCamera);
            return check;
        }

        /// <summary>From Resources, because a browser can't open files on disk.</summary>
        static string Data(string file)
        {
            var asset = Resources.Load<TextAsset>("data/" + file);
            if (asset == null) throw new System.Exception($"Missing data file: Assets/Resources/data/{file}.json");
            return asset.text;
        }

        void Build(bool useSceneCamera)
        {
            panel = useSceneCamera;      // the pictures are taken without it
            Battle = DataFiles.ReadBattle(Data("art_check"), DataFiles.ReadUnits(Data("units")));
            var library = new SpriteLibrary();
            board = new GameObject("Board").AddComponent<Board>();
            board.transform.SetParent(transform);
            board.Setup(Battle.Map);
            foreach (Unit u in Battle.Units)
            {
                var g = new GameObject(u.Id).AddComponent<UnitGroup>();
                g.transform.SetParent(transform);
                g.Setup(library, Battle.Map, u);
                groups[u] = g;
            }
            Camera = useSceneCamera ? Camera.main : null;
            if (Camera == null) Camera = new GameObject("Camera").AddComponent<Camera>();
            Frame();
        }

        void Frame()
        {
            var points = Battle.Map.Hexes.Select(h => HexLayout.Center(h, Battle.Map[h].Height)).ToList();
            float left = points.Min(p => p.x), right = points.Max(p => p.x), low = points.Min(p => p.y), high = points.Max(p => p.y);
            framed = new Vector2Int(Screen.width, Screen.height);
            Camera.orthographic = true;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(0.20f, 0.23f, 0.20f);
            Camera.transform.position = new Vector3((left + right) / 2, (low + high) / 2, -10);
            Camera.transform.rotation = Quaternion.identity;
            float width = right - left + HexLayout.Radius * 2.4f, tall = high - low + HexLayout.Radius * 2f;
            // The panel takes a strip of the screen: on the left in a wide window, across the top in a tall one.
            float aspect = Mathf.Max(0.1f, Camera.aspect);
            float side = !panel ? 0 : Mathf.Min(0.5f, (PanelWidth + 20) * GuiScale / Screen.width);
            float top = !panel ? 0 : Mathf.Min(0.6f, (PanelHeight + 20) * GuiScale / Screen.height);
            float beside = Mathf.Max(tall / 2, width / 2 / (aspect * (1 - side)));
            float below = Mathf.Max(tall / 2 / (1 - top), width / 2 / aspect);
            Camera.orthographicSize = Mathf.Min(beside, below);
            Camera.transform.position += beside <= below
                ? new Vector3(-side * beside * aspect, 0, 0)
                : new Vector3(0, top * below, 0);
        }

        /// <summary>Keeps the whole map in view when the window changes shape.</summary>
        void LateUpdate()
        {
            if (framed.x != Screen.width || framed.y != Screen.height) Frame();
        }

        public UnitGroup Group(Unit u) => groups[u];
        bool Busy => groups.Values.Any(g => g.Busy);

        public void Select(Unit u)
        {
            selected = u;
            var none = Enumerable.Empty<Hex>();
            bool mine = u != null && u.Side == Battle.Active;
            board.Mark(u?.Position, mine ? Battle.Reachable(u).Keys : none, mine ? Targets(u) : none);
            message = u == null ? "Click a unit." : $"{u.Type.Name}, {u.Formation.Name}: {u.Points} points left.";
        }

        /// <summary>Only for showing the firing art; the real attack rules come with the first battle.</summary>
        IEnumerable<Hex> Targets(Unit u)
        {
            if (!u.Formation.Controls || u.Formation.FireAnimation == "") return Enumerable.Empty<Hex>();
            int range = Mathf.Max(1, u.Type.Range);
            return Battle.Units.Where(e => e.Side != u.Side && e.Position.DistanceTo(u.Position) <= range).Select(e => e.Position);
        }

        public void Click(Hex h)
        {
            Unit there = Battle.UnitAt(h);
            if (selected != null && selected.Side == Battle.Active)
            {
                if (there != null && Targets(selected).Contains(h)) { FireAt(selected, h); return; }
                if (there == null && Battle.Reachable(selected).ContainsKey(h)) { MoveTo(selected, h); return; }
            }
            Select(there);
        }

        public void MoveTo(Unit u, Hex h)
        {
            Hex from = u.Position;
            MovePath path = Battle.Move(u, h);
            groups[u].Walk(from, path, () => Select(u));
        }

        public void FireAt(Unit u, Hex target)
        {
            u.Facing = u.Position.DirectionTo(target);
            groups[u].Refresh();
            groups[u].Fire(() => Select(u));
        }

        void ChangeFormation()
        {
            if (selected == null || selected.Side != Battle.Active || !Battle.CanChangeFormation(selected)) return;
            Battle.ChangeFormation(selected);
            groups[selected].Refresh();
            Select(selected);
        }

        void OnGUI()
        {
            float scale = GuiScale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUILayout.BeginArea(new Rect(10, 10, PanelWidth, PanelHeight), GUI.skin.box);
            GUILayout.Label($"Turn {Battle.Turn}: {(Battle.Active == Side.Green ? "green" : "tan")} to move");
            GUILayout.Label(message);
            GUILayout.Label(Busy ? "Click to skip ahead." : "Click a pale hex to move. Red rings are targets.");
            GUI.enabled = !Busy;
            if (GUILayout.Button("Change formation (F)")) ChangeFormation();
            if (GUILayout.Button("Undo (U)")) Undo();
            if (GUILayout.Button("End turn (Enter)")) EndTurn();
            GUI.enabled = true;
            GUILayout.EndArea();
            GUI.matrix = Matrix4x4.identity;

            Event e = Event.current;
            if (Busy)
            {
                // A click hurries a unit to the end of what it is doing.
                if (e.type == EventType.MouseDown && e.button == 0) { Hurry(); e.Use(); }
                return;
            }
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.F) ChangeFormation();
                else if (e.keyCode == KeyCode.U) Undo();
                else if (e.keyCode == KeyCode.Return) EndTurn();
                else return;
                e.Use();
            }
            else if (e.type == EventType.MouseDown && e.button == 0)
            {
                // GUI coordinates run down the screen; the camera's run up.
                Vector2 world = Camera.ScreenToWorldPoint(new Vector3(e.mousePosition.x, Screen.height - e.mousePosition.y, 10));
                if (HexLayout.At(Battle.Map, world) is Hex h) Click(h); else Select(null);
                e.Use();
            }
        }

        void Hurry()
        {
            foreach (UnitGroup g in groups.Values.ToList())
                for (int i = 0; i < 100 && g.Busy; i++) g.Advance(60);
        }

        void Undo()
        {
            if (!Battle.CanUndo) return;
            Unit u = Battle.Undo();
            groups[u].Refresh();
            Select(u);
        }

        void EndTurn()
        {
            Battle.EndTurn();
            Select(null);
        }
    }
}
