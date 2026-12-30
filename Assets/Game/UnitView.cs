using System;
using System.Collections.Generic;
using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>Draws one figure: shadow, body, turret and muzzle flash, all placed by the same ground point.</summary>
    public sealed class UnitView : MonoBehaviour
    {
        const int ShadowOrder = -20000;
        const int LyingOrder = -15000;
        const float VehicleMetresPerSecond = 9f;

        /// <summary>1 is normal speed. Raised for a moment when the player skips ahead.</summary>
        public static float Pace = 1;

        Side side;
        string unit = "";
        string still = "";
        bool stillPlays;
        string playing = "";
        string lying = "";
        Direction facing;
        float time;
        Action finished;
        List<Vector3> path = new List<Vector3>();
        List<Direction> pathFacing = new List<Direction>();
        SpriteRenderer shadow, body, turretShadow, turret, effect;

        public static UnitView Create(string label, Transform parent, Side side)
        {
            // Made again from the unit's setup every time, so it isn't saved with the scene.
            var o = new GameObject(label) { hideFlags = Application.isPlaying ? HideFlags.DontSave : HideFlags.HideAndDontSave };
            o.transform.SetParent(parent, false);
            var view = o.AddComponent<UnitView>();
            view.side = side;
            view.shadow = view.Layer("shadow");
            view.turretShadow = view.Layer("turret shadow");
            view.body = view.Layer("body");
            view.turret = view.Layer("turret");
            view.effect = view.Layer("effect");
            return view;
        }

        SpriteRenderer Layer(string layer)
        {
            var o = new GameObject(layer) { hideFlags = gameObject.hideFlags };
            o.transform.SetParent(transform, false);
            return o.AddComponent<SpriteRenderer>();
        }

        /// <summary>Stands still, showing the first frame of the animation, or all of it over and over.</summary>
        public void Stand(string unitArt, string animation, bool plays, Direction direction)
        {
            unit = unitArt; still = animation; stillPlays = plays; playing = ""; facing = direction; time = 0;
            path.Clear(); pathFacing.Clear(); finished = null;
            Draw();
        }

        public void Walk(string animation, IReadOnlyList<Vector3> points, IReadOnlyList<Direction> facings, Action whenDone)
        {
            path = new List<Vector3>(points);
            pathFacing = new List<Direction>(facings);
            playing = animation; time = 0; finished = whenDone;
            if (pathFacing.Count > 0) facing = pathFacing[0];
            Draw();
        }

        /// <summary>Plays the animation once through, then stands still again.</summary>
        public void PlayOnce(string animation, Direction direction, Action whenDone)
        {
            playing = animation; facing = direction; time = 0; finished = whenDone;
            Draw();
        }

        /// <summary>Falls or blows up, and stays on the ground like that. A wreck keeps smoking.</summary>
        public void Fall(string unitArt, string animation, Direction direction, Action whenDone)
        {
            unit = unitArt; still = lying = animation;
            PlayOnce(animation, direction, whenDone);
        }

        void Update() => Advance(Time.deltaTime * Pace);

        /// <summary>Moves the clock on. Also called directly when playing animations outside play mode.</summary>
        public void Advance(float seconds)
        {
            if (playing == "" && !stillPlays && lying == "") return;
            time += seconds;
            if (path.Count > 0)
            {
                float left = Speed() * seconds;
                while (path.Count > 0 && left > 0)
                {
                    // Distance on the ground: the map is squashed to half height on screen.
                    Vector3 gap = path[0] - transform.position;
                    float metres = new Vector2(gap.x, gap.y / HexLayout.Squash).magnitude;
                    if (metres > left)
                    {
                        transform.position += gap * (left / metres);
                        left = 0;
                    }
                    else
                    {
                        transform.position = path[0];
                        left -= metres;
                        path.RemoveAt(0);
                        pathFacing.RemoveAt(0);
                        if (pathFacing.Count > 0) facing = pathFacing[0];
                    }
                }
                if (path.Count == 0) Finish();
            }
            else if (playing != "")
            {
                SpriteLibrary.Animation a = SpriteLibrary.Shared[unit].Animations[playing];
                if (time * a.Fps >= a.Frames) Finish();
            }
            Draw();
        }

        /// <summary>Soldiers go exactly as fast as their legs do, so their feet don't slide.</summary>
        float Speed()
        {
            SpriteLibrary.Animation a = SpriteLibrary.Shared[unit].Animations[playing];
            return a.GroundMetresPerLoop is float metres && metres > 0 ? metres * a.Fps / a.Frames : VehicleMetresPerSecond;
        }

        void Finish()
        {
            playing = "";
            time = 0;
            Action done = finished;
            finished = null;
            done?.Invoke();
        }

        void Draw()
        {
            string color = side == Side.Green ? "green" : "tan";
            var animations = SpriteLibrary.Shared[unit].Animations;
            bool down = lying != "" && playing == "";
            string name = playing == "" ? still : playing;
            SpriteLibrary.Animation a = animations[name];
            int frame = down ? a.Frames - 1 : playing == "" && !stillPlays ? 0 : (int)(time * a.Fps);

            string under = name, over = null;
            int underFrame = frame;
            if (a.Draw == "over_base") { under = still; underFrame = 0; over = name; }        // a turret firing
            else if (a.Draw == "over_unit") { under = still; underFrame = 0; }                // a flash on its own
            string turretStill = animations[under].Add;
            if (over == null && !string.IsNullOrEmpty(turretStill)) over = turretStill;

            Show(shadow, under, "shadow", underFrame);
            Show(body, under, color, underFrame);
            int overFrame = over == name ? frame : 0;
            Show(turretShadow, over, "shadow", overFrame);
            Show(turret, over, color, overFrame);
            if (!down) Show(effect, name, "effect", frame, true);
            else if (string.IsNullOrEmpty(a.Then)) effect.sprite = null;
            else Show(effect, a.Then, "smoke", (int)(time * animations[a.Then].Fps));

            int order = -Mathf.RoundToInt(transform.position.y * 100);
            shadow.sortingOrder = ShadowOrder;
            turretShadow.sortingOrder = ShadowOrder + 1;
            // The fallen lie under everyone still standing.
            body.sortingOrder = down ? LyingOrder + order / 10 : order;
            turret.sortingOrder = order + 1;
            effect.sortingOrder = order + 2;
        }

        /// <summary>A layer with fewer frames holds its last one, except effects, which end.</summary>
        void Show(SpriteRenderer target, string animation, string layer, int frame, bool endsEarly = false)
        {
            Sprite[] frames = string.IsNullOrEmpty(animation) ? null : SpriteLibrary.Shared.Frames(unit, animation, facing, layer);
            if (frames == null || frames.Length == 0) { target.sprite = null; return; }
            SpriteLibrary.Animation a = SpriteLibrary.Shared[unit].Animations[animation];
            int i = a.Loop && a.Frames > 0 ? frame % a.Frames : frame;
            if (i >= frames.Length) i = endsEarly ? -1 : frames.Length - 1;
            target.sprite = i < 0 ? null : frames[i];
        }
    }
}
