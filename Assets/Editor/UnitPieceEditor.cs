using System.Linq;
using ToyArmy.Game;
using ToyArmy.Rules;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace ToyArmy.EditorTools
{
    /// <summary>Buttons under a unit's settings that play its animations in the Scene view or in the open prefab.</summary>
    [CustomEditor(typeof(UnitPiece)), CanEditMultipleObjects]
    public sealed class UnitPieceEditor : Editor
    {
        UnitGroup playing;
        double last;

        public override VisualElement CreateInspectorGUI()
        {
            var all = new VisualElement();
            InspectorElement.FillDefaultInspector(all, serializedObject, this);
            var piece = (UnitPiece)target;
            if (targets.Length > 1 || piece.Type == null || Application.isPlaying || !piece.gameObject.scene.IsValid()) return all;

            var preview = new Foldout { text = "Play an animation", value = true };
            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.flexWrap = Wrap.Wrap;
            preview.Add(buttons);
            all.Add(preview);
            Fill(buttons, piece);
            all.TrackSerializedObjectValue(serializedObject, _ => Fill(buttons, piece));
            return all;
        }

        void Fill(VisualElement buttons, UnitPiece piece)
        {
            buttons.Clear();
            Formation[] formations = piece.Type == null ? new Formation[0] : piece.Type.Rules.Formations;
            if (formations.Length == 0) return;
            Formation f = formations[Mathf.Clamp(piece.StartingFormation, 0, formations.Length - 1)];
            foreach (var a in SpriteLibrary.Shared[f.Art].Animations.Where(a => a.Value.Frames > 1 && a.Value.Draw != "prop" && a.Key != "smoke"))
            {
                string name = a.Key;
                buttons.Add(new Button(() => Play(piece.Group, name)) { text = name.Replace('_', ' ') });
            }
        }

        void Play(UnitGroup group, string animation)
        {
            Stop();
            playing = group;
            last = EditorApplication.timeSinceStartup;
            group.Play(animation, Stop);
            EditorApplication.update += Step;
        }

        void Step()
        {
            if (playing == null) { Stop(); return; }
            double now = EditorApplication.timeSinceStartup;
            playing.Advance((float)(now - last));
            last = now;
            SceneView.RepaintAll();
        }

        void Stop()
        {
            EditorApplication.update -= Step;
            playing = null;
        }

        void OnDisable() => Stop();
    }
}
