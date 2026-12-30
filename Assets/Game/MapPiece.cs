using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>Something placed on the map. Drag it in the Scene view and it settles on the nearest hex.</summary>
    [ExecuteAlways, SelectionBase]
    public abstract class MapPiece : MonoBehaviour
    {
        [Tooltip("Counted from 0 at the left edge of the map. Changes by itself when you drag this in the Scene view.")]
        public int Column;
        [Tooltip("Counted from 0 at the top edge of the map.")]
        public int Row;

        public Hex Hex => Hex.FromColumnRow(Column, Row);

        /// <summary>Draws the piece as it is set up. Called while editing whenever something may have changed.</summary>
        protected abstract void ShowSetup();

        bool changed = true;
        protected virtual void OnValidate() => changed = true;
        protected virtual void OnEnable() => changed = true;

#if UNITY_EDITOR
        Vector3 settled;
        bool placed;
        Board board;
        int seen = -1;

        void Update()
        {
            if (Application.isPlaying) return;
            Settle();
            int now = UnitTypeAsset.Changes + BattleNumbersAsset.Changes;
            if (!changed && now == seen) return;
            changed = false;
            seen = now;
            ShowSetup();
        }

        void Settle()
        {
            // While a prefab is open on its own there is no map to settle on.
            if (UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(gameObject) != null) return;
            if (board == null) board = FindAnyObjectByType<Board>();
            Map map = board != null ? board.Map : null;
            if (map == null) return;
            bool fits = map.Contains(Hex);
            if (fits && (transform.position - HexLayout.Center(map, Hex)).sqrMagnitude < 0.0001f)
            {
                settled = transform.position;
                placed = true;
                return;
            }
            // Moved by hand, or dropped in from the Project window: take the hex under it. Otherwise the numbers or the map changed.
            bool moved = !placed || (transform.position - settled).sqrMagnitude > 0.0001f;
            if (moved && HexLayout.At(map, transform.position) is Hex under)
            {
                Column = under.Column;
                Row = under.Row;
            }
            else if (!fits)
            {
                Column = Mathf.Clamp(Column, 0, map.Columns - 1);
                Row = Mathf.Clamp(Row, 0, map.Rows - 1);
            }
            transform.position = settled = HexLayout.Center(map, Hex);
            placed = true;
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(transform);
        }
#endif
    }
}
