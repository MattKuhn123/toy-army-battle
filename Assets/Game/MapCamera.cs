using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>Looks at the map: drag to move, wheel to zoom.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class MapCamera : MonoBehaviour
    {
        [Tooltip("Half the height of the view, in metres, when zoomed all the way in.")]
        public float Closest = 12;
        [Tooltip("Half the height of the view, in metres, when zoomed all the way out.")]
        public float Farthest = 42;
        public float StartingSize = 26;

        Camera view;
        Rect map;
        Vector3? goal;

        public Camera View => view != null ? view : view = GetComponent<Camera>();

        public void Begin(Map m)
        {
            Vector3 first = HexLayout.Center(Hex.FromColumnRow(0, 0)), last = HexLayout.Center(Hex.FromColumnRow(m.Columns - 1, m.Rows - 1));
            map = Rect.MinMaxRect(first.x, last.y, last.x, first.y);
            View.orthographicSize = StartingSize;
        }

        public void LookAt(Vector3 point, bool atOnce = false)
        {
            goal = Keep(new Vector3(point.x, point.y, transform.position.z));
            if (atOnce) { transform.position = goal.Value; goal = null; }
        }

        /// <summary>Whether a point is comfortably in view, away from the edges.</summary>
        public bool Sees(Vector3 point)
        {
            Vector3 p = View.WorldToViewportPoint(point);
            return p.x > 0.12f && p.x < 0.88f && p.y > 0.22f && p.y < 0.85f;
        }

        public Vector2 WorldAt(Vector2 screenPoint) => View.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, 10));

        public void Drag(Vector2 screenPixels)
        {
            goal = null;
            transform.position = Keep(transform.position - (Vector3)(screenPixels * (2 * View.orthographicSize / Screen.height)));
        }

        /// <summary>Zooms while the point under the pointer stays where it is.</summary>
        public void Zoom(float factor, Vector2 screenPoint)
        {
            goal = null;
            Vector2 before = WorldAt(screenPoint);
            View.orthographicSize = Mathf.Clamp(View.orthographicSize * factor, Closest, Farthest);
            transform.position = Keep(transform.position + (Vector3)(before - WorldAt(screenPoint)));
        }

        Vector3 Keep(Vector3 p) => new Vector3(Mathf.Clamp(p.x, map.xMin, map.xMax), Mathf.Clamp(p.y, map.yMin, map.yMax), p.z);

        void Update()
        {
            if (!(goal is Vector3 to)) return;
            transform.position = Vector3.Lerp(transform.position, to, 1 - Mathf.Exp(-8 * Time.deltaTime));
            if ((transform.position - to).sqrMagnitude < 0.01f) goal = null;
        }
    }
}
