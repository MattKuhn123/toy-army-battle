using System;
using System.Collections.Generic;
using System.Linq;
using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>The figures that stand for one unit, drawn around this object: seven soldiers for infantry, one for most others.</summary>
    [ExecuteAlways]
    public sealed class UnitGroup : MonoBehaviour
    {
        const int MostFallen = 60;
        static readonly string[] Deaths = { "death_stand_arm", "death_stand_leg", "death_stand_head" };
        static readonly Queue<GameObject> fallen = new Queue<GameObject>();

        readonly List<UnitView> figures = new List<UnitView>();
        UnitType type;
        Side side;
        int running;
        int nextToFall;

        public int FormationIndex { get; private set; }
        public int Men { get; private set; }
        public Direction Facing { get; private set; }
        public bool Busy => running > 0;
        /// <summary>Where the figures are now, also while they walk.</summary>
        public Vector3 Middle => figures.Count > 0 && figures[0] != null ? figures[0].transform.position : transform.position;
        Formation Formation => type.Formations[FormationIndex];

        /// <summary>Stands the unit where this object is, in a formation and at a strength.</summary>
        public void Show(UnitType unitType, Side unitSide, int formation, int men, Direction facing)
        {
            if (unitSide != side) Clear();
            type = unitType; side = unitSide; FormationIndex = formation; Men = men; Facing = facing;
            running = 0;
            int count = Count(men);
            while (figures.Count > count) { Remove(figures[figures.Count - 1]); figures.RemoveAt(figures.Count - 1); }
            while (figures.Count < count) figures.Add(UnitView.Create($"figure {figures.Count + 1}", transform, side));
            for (int i = 0; i < count; i++)
            {
                figures[i].gameObject.SetActive(true);
                figures[i].transform.position = transform.position + Place(i);
                figures[i].Stand(Formation.Art, Formation.StillAnimation, Formation.StillAnimationPlays, facing);
            }
        }

        public void Show(int formation, int men, Direction facing) => Show(type, side, formation, men, facing);

        /// <summary>Seven at full strength, then five, then three: two fewer for every third of the men lost.</summary>
        int Count(int men)
        {
            int full = Mathf.Max(1, Formation.Figures);
            if (full < 3) return full;
            int thirds = Mathf.Clamp(Mathf.CeilToInt(3f * men / type.Men), 1, 3);
            return Mathf.Max(1, full - 2 * (3 - thirds));
        }

        static Vector3 Place(int i)
        {
            if (i == 0) return Vector3.zero;
            float a = Mathf.PI / 3 * (i - 1) + Mathf.PI / 6;
            return HexLayout.Ground(Mathf.Cos(a) * 2.1f, Mathf.Sin(a) * 2.1f);
        }

        /// <summary>Marches, runs or drives along a path, and takes this object along.</summary>
        public void Walk(Map map, Hex from, IReadOnlyList<Hex> path, Action whenDone = null)
        {
            if (path.Count == 0) { whenDone?.Invoke(); return; }
            var facings = new List<Direction>();
            Hex last = from;
            foreach (Hex h in path) { facings.Add(last.DirectionTo(h)); last = h; }
            Each((view, i, done) => view.Walk(Formation.MoveAnimation,
                path.Select(h => HexLayout.Center(map, h) + Place(i)).ToList(), facings, done), () =>
            {
                transform.position = HexLayout.Center(map, last);
                Show(FormationIndex, Men, facings[facings.Count - 1]);
                whenDone?.Invoke();
            });
        }

        public void Fire(Direction facing, Action whenDone = null)
        {
            Facing = facing;
            if (Formation.FireAnimation == "") { whenDone?.Invoke(); return; }
            Play(Formation.FireAnimation, whenDone);
        }

        /// <summary>Plays any animation of the unit once.</summary>
        public void Play(string animation, Action whenDone = null) =>
            Each((view, i, done) => view.PlayOnce(animation, Facing, done), () => { Show(FormationIndex, Men, Facing); whenDone?.Invoke(); });

        /// <summary>Soldiers fall: at least one for any loss, more when the unit gets visibly smaller. The rest close ranks.</summary>
        public void Lose(int menLeft, Transform ground, Action whenDone = null)
        {
            bool canFall = SpriteLibrary.Shared[Formation.Art].Animations.ContainsKey(Deaths[0]);
            int falling = !canFall || figures.Count < 3 || menLeft == Men ? 0 : Mathf.Max(1, figures.Count - Count(menLeft));
            Men = menLeft;
            FallOver(falling, ground, whenDone);
        }

        /// <summary>The whole unit is lost: everyone falls, or the vehicle blows up.</summary>
        public void Perish(Transform ground, Action whenDone = null)
        {
            Men = 0;
            FallOver(figures.Count, ground, () => { Clear(); whenDone?.Invoke(); });
        }

        void FallOver(int count, Transform ground, Action whenDone)
        {
            var animations = SpriteLibrary.Shared[Formation.Art].Animations;
            string wreck = animations.ContainsKey("destroy") ? "destroy" : null;
            if (count == 0 || (wreck == null && !animations.ContainsKey(Deaths[0]))) { whenDone?.Invoke(); return; }
            running = count;
            for (int k = 0; k < count; k++)
            {
                // Start with the outer figures and go round, so that it isn't always the same one.
                int n = figures.Count, i = n == 1 ? 0 : count == n ? k : 1 + nextToFall++ % (n - 1);
                figures[i].gameObject.SetActive(false);
                UnitView down = UnitView.Create("fallen", ground, side);
                down.transform.position = figures[i].transform.position;
                fallen.Enqueue(down.gameObject);
                down.Fall(Formation.Art, wreck ?? Deaths[nextToFall % Deaths.Length], Facing, () =>
                {
                    if (--running > 0) return;
                    if (Men > 0) Show(FormationIndex, Men, Facing);
                    whenDone?.Invoke();
                });
            }
            while (fallen.Count > MostFallen)
            {
                GameObject oldest = fallen.Dequeue();
                if (oldest != null) Destroy(oldest);
            }
        }

        void Each(Action<UnitView, int, Action> act, Action whenDone)
        {
            running = figures.Count;
            for (int i = 0; i < figures.Count; i++)
                act(figures[i], i, () => { if (--running == 0) whenDone(); });
        }

        /// <summary>Moves the clock on outside play mode, for the Inspector's animation buttons.</summary>
        public void Advance(float seconds) { foreach (UnitView v in figures.ToList()) v.Advance(seconds); }

        void Clear()
        {
            foreach (UnitView v in figures) Remove(v);
            figures.Clear();
        }

        void OnDisable() => Clear();

        static void Remove(UnitView v)
        {
            if (v == null) return;
            if (Application.isPlaying) Destroy(v.gameObject); else DestroyImmediate(v.gameObject);
        }
    }
}
