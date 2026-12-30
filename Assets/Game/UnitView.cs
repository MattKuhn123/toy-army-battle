using System;
using System.Collections.Generic;
using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>Draws one unit: shadow, body, turret and muzzle flash, all placed by the same ground point.</summary>
    public sealed class UnitView : MonoBehaviour
    {
        const int ShadowOrder = -20000;

        SpriteLibrary library;
        Side side;
        string unit = "";
        string still = "";
        string playing = "";
        Direction facing;
        float time;
        Action finished;
        List<Vector3> path = new List<Vector3>();
        List<Direction> pathFacing = new List<Direction>();
        SpriteRenderer shadow, body, turretShadow, turret, effect;

        public float VehicleMetresPerSecond = 5f;
        public bool Busy => path.Count > 0 || finished != null;

        public void Setup(SpriteLibrary lib, Side unitSide)
        {
            library = lib;
            side = unitSide;
            shadow = Layer("shadow");
            turretShadow = Layer("turret shadow");
            body = Layer("body");
            turret = Layer("turret");
            effect = Layer("effect");
        }

        SpriteRenderer Layer(string layer)
        {
            var o = new GameObject(layer);
            o.transform.SetParent(transform, false);
            return o.AddComponent<SpriteRenderer>();
        }

        /// <summary>Stands still, showing the first frame of the animation.</summary>
        public void Stand(string unitArt, string animation, Direction direction)
        {
            unit = unitArt; still = animation; playing = ""; facing = direction; time = 0;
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
            playing = animation; facing = direction; time = 0; finished = whenDone ?? (() => { });
            Draw();
        }

        void Update() => Advance(Time.deltaTime);

        /// <summary>Moves the clock on. Also called directly when taking pictures outside play mode.</summary>
        public void Advance(float seconds)
        {
            if (playing == "") return;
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
            else
            {
                SpriteLibrary.Animation a = library[unit].Animations[playing];
                if (time * a.Fps >= a.Frames) Finish();
            }
            Draw();
        }

        /// <summary>Soldiers go exactly as fast as their legs do, so their feet don't slide.</summary>
        float Speed()
        {
            SpriteLibrary.Animation a = library[unit].Animations[playing];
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
            var animations = library[unit].Animations;
            string name = playing == "" ? still : playing;
            SpriteLibrary.Animation a = animations[name];
            int frame = playing == "" ? 0 : (int)(time * a.Fps);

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
            Show(effect, name, "effect", frame, true);

            int order = -Mathf.RoundToInt(transform.position.y * 100);
            shadow.sortingOrder = ShadowOrder;
            turretShadow.sortingOrder = ShadowOrder + 1;
            body.sortingOrder = order;
            turret.sortingOrder = order + 1;
            effect.sortingOrder = order + 2;
        }

        /// <summary>A layer with fewer frames holds its last one, except effects, which end.</summary>
        void Show(SpriteRenderer target, string animation, string layer, int frame, bool endsEarly = false)
        {
            Sprite[] frames = string.IsNullOrEmpty(animation) ? null : library.Frames(unit, animation, facing, layer);
            if (frames == null || frames.Length == 0) { target.sprite = null; return; }
            SpriteLibrary.Animation a = library[unit].Animations[animation];
            int i = a.Loop && a.Frames > 0 ? frame % a.Frames : frame;
            if (i >= frames.Length) i = endsEarly ? -1 : frames.Length - 1;
            target.sprite = i < 0 ? null : frames[i];
        }
    }
}
