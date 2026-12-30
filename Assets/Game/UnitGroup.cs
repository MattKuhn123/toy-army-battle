using System;
using System.Collections.Generic;
using System.Linq;
using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>The figures that stand for one unit: seven soldiers for infantry, one for everything else.</summary>
    public sealed class UnitGroup : MonoBehaviour
    {
        static readonly HashSet<string> Squads = new HashSet<string> { "assault" };

        readonly List<UnitView> figures = new List<UnitView>();
        readonly List<Vector3> places = new List<Vector3>();
        SpriteLibrary library;
        Map map;
        int running;

        public Unit Unit { get; private set; }
        public bool Busy => running > 0;

        public void Setup(SpriteLibrary lib, Map m, Unit unit)
        {
            library = lib; map = m; Unit = unit;
            Refresh();
        }

        /// <summary>Shows the unit where the rules say it is, in its formation.</summary>
        public void Refresh()
        {
            Formation f = Unit.Formation;
            bool squad = Squads.Contains(f.Art);
            int count = squad ? 7 : 1;
            while (figures.Count > count) { Remove(figures[figures.Count - 1].gameObject); figures.RemoveAt(figures.Count - 1); }
            while (figures.Count < count)
            {
                var o = new GameObject($"{Unit.Id} figure {figures.Count + 1}");
                o.transform.SetParent(transform, false);
                var view = o.AddComponent<UnitView>();
                view.Setup(library, Unit.Side);
                figures.Add(view);
            }
            places.Clear();
            places.Add(Vector3.zero);
            for (int i = 0; i < count - 1; i++)
            {
                float a = Mathf.PI / 3 * i + Mathf.PI / 6;
                places.Add(HexLayout.Ground(Mathf.Cos(a) * 2.1f, Mathf.Sin(a) * 2.1f));
            }
            Vector3 center = HexLayout.Center(Unit.Position, map[Unit.Position].Height);
            for (int i = 0; i < count; i++)
            {
                figures[i].transform.position = center + places[i];
                figures[i].Stand(f.Art, f.StillAnimation, Unit.Facing);
            }
        }

        public void Walk(Hex from, MovePath path, Action whenDone)
        {
            var facings = new List<Direction>();
            Hex last = from;
            foreach (Hex h in path.Hexes) { facings.Add(last.DirectionTo(h)); last = h; }
            Each((view, i, done) => view.Walk(Unit.Formation.MoveAnimation,
                path.Hexes.Select(h => HexLayout.Center(h, map[h].Height) + places[i]).ToList(), facings, done), whenDone);
        }

        public void Fire(Action whenDone) =>
            Each((view, i, done) => view.PlayOnce(Unit.Formation.FireAnimation, Unit.Facing, done), whenDone);

        void Each(Action<UnitView, int, Action> act, Action whenDone)
        {
            running = figures.Count;
            for (int i = 0; i < figures.Count; i++)
                act(figures[i], i, () => { if (--running == 0) { Refresh(); whenDone?.Invoke(); } });
        }

        public void Advance(float seconds) { foreach (UnitView v in figures) v.Advance(seconds); }

        static void Remove(GameObject o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
