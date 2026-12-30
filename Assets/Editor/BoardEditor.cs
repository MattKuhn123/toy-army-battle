using ToyArmy.Game;
using ToyArmy.Rules;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace ToyArmy.EditorTools
{
    /// <summary>The brush for painting the map: select the Map object, press Paint, and drag over hexes in the Scene view.</summary>
    [CustomEditor(typeof(Board))]
    public sealed class BoardEditor : Editor
    {
        enum RoadBrush { Leave, Add, Remove }

        static bool painting;
        static bool paintsTerrain = true;
        static bool paintsHeight;
        static ToyArmy.Rules.Terrain terrain = ToyArmy.Rules.Terrain.Forest;
        static int height;
        static RoadBrush road = RoadBrush.Leave;
        Hex? over;

        public override VisualElement CreateInspectorGUI()
        {
            var all = new VisualElement();
            InspectorElement.FillDefaultInspector(all, serializedObject, this);
            var brush = new Foldout { text = "Brush", value = true };
            all.Add(brush);
            var controls = new VisualElement();
            controls.SetEnabled(painting);
            var paint = new Toggle("Paint in the Scene view") { value = painting };
            paint.RegisterValueChangedCallback(e => { painting = e.newValue; controls.SetEnabled(painting); SceneView.RepaintAll(); });
            brush.Add(paint);
            brush.Add(controls);

            controls.Add(Option("Change terrain", paintsTerrain, v => paintsTerrain = v));
            var kind = new EnumField("Terrain", terrain);
            kind.RegisterValueChangedCallback(e => terrain = (ToyArmy.Rules.Terrain)e.newValue);
            controls.Add(kind);
            controls.Add(Option("Change height", paintsHeight, v => paintsHeight = v));
            var level = new SliderInt("Height", 0, 4) { value = height, showInputField = true };
            level.RegisterValueChangedCallback(e => height = e.newValue);
            controls.Add(level);
            var roads = new EnumField("Road", road);
            roads.RegisterValueChangedCallback(e => road = (RoadBrush)e.newValue);
            controls.Add(roads);
            brush.Add(new HelpBox("Units can't cross a step of more than 2 levels. Undo works as usual.", HelpBoxMessageType.Info));
            return all;
        }

        static Toggle Option(string label, bool value, System.Action<bool> set)
        {
            var toggle = new Toggle(label) { value = value };
            toggle.RegisterValueChangedCallback(e => set(e.newValue));
            return toggle;
        }

        void OnSceneGUI()
        {
            var board = (Board)target;
            Map map = board.Map;
            if (!painting || map == null) return;
            Event e = Event.current;
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive)); // so clicks don't select other objects
            if (e.isMouse)
            {
                Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                if (Mathf.Abs(ray.direction.z) < 0.001f) return;
                over = HexLayout.At(map, ray.GetPoint(-ray.origin.z / ray.direction.z));
                SceneView.RepaintAll();
            }
            if (!(over is Hex h)) return;
            Vector3 c = HexLayout.Center(map, h);
            Handles.color = Color.white;
            for (int i = 0; i < 6; i++) Handles.DrawLine(c + HexLayout.Corner(i), c + HexLayout.Corner(i + 1), 2);
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0 && !e.alt)
            {
                Paint(board, h);
                e.Use();
            }
        }

        static void Paint(Board board, Hex h)
        {
            Map map = board.Asset.Read();
            Tile tile = map[h];
            if (paintsTerrain) tile.Terrain = terrain;
            if (paintsHeight) tile.Height = height;
            if (road != RoadBrush.Leave) tile.Road = road == RoadBrush.Add;
            Undo.RecordObject(board.Asset, "Paint map");
            board.Asset.Rows = map.ToRows();
            EditorUtility.SetDirty(board.Asset);
            board.Redraw();
            EditorApplication.QueuePlayerLoopUpdate(); // lets units on the hex follow its height
        }
    }
}
