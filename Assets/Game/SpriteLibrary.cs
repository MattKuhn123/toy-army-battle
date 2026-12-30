using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>
    /// Reads the toy_army art pack. manifest.json says which sheet holds each animation;
    /// each sheet's own .json says where the frames are and which point stands on the ground.
    /// </summary>
    public sealed class SpriteLibrary
    {
        public const string Root = "toy_army/half_size/";
        public const float PixelsPerMetre = 49.23f;

        public sealed class Animation
        {
            public string Sheet = "";
            public int Directions = 6;
            public float Fps = 10;
            public int Frames = 1;
            public bool Loop;
            public string Draw = "unit";
            public string Add;
            public string Then;
            [JsonProperty("ground_metres_per_loop")] public float? GroundMetresPerLoop;
            public Dictionary<string, int> Layers = new Dictionary<string, int>();
        }

        public sealed class Art
        {
            public string Id = "";
            public Dictionary<string, Dictionary<string, string>> Sheets = new Dictionary<string, Dictionary<string, string>>();
            public Dictionary<string, Animation> Animations = new Dictionary<string, Animation>();
        }

        sealed class Manifest { public List<Art> Units = new List<Art>(); }
        sealed class Rect4 { public int X, Y, W, H; }
        sealed class Point2 { public float X, Y; }
        sealed class Frame { [JsonProperty("frame")] public Rect4 Area = new Rect4(); public Point2 Pivot = new Point2(); }
        sealed class Sheet
        {
            public Dictionary<string, Frame> Frames = new Dictionary<string, Frame>();
            public Dictionary<string, List<string>> Animations = new Dictionary<string, List<string>>();
        }

        static readonly string[] DirectionNames = { "down", "down_right", "up_right", "up", "up_left", "down_left" };
        static readonly Sprite[] None = new Sprite[0];

        readonly Dictionary<string, Art> art;
        readonly Dictionary<string, Dictionary<string, Sprite[]>> sheets = new Dictionary<string, Dictionary<string, Sprite[]>>();

        static SpriteLibrary shared;
        /// <summary>One for the whole game, and for the Scene view.</summary>
        public static SpriteLibrary Shared => shared ??= new SpriteLibrary();

        /// <summary>Forgets everything, so changed art is read again.</summary>
        public static void Forget() => shared = null;

        SpriteLibrary()
        {
            art = JsonConvert.DeserializeObject<Manifest>(Load<TextAsset>("toy_army/manifest").text).Units.ToDictionary(u => u.Id);
        }

        public Art this[string unit] => art.TryGetValue(unit, out Art found) ? found
            : throw new Exception($"The art pack has no unit called '{unit}'.");

        /// <summary>The frames of one layer. Empty when the animation has no such layer.</summary>
        public Sprite[] Frames(string unit, string animation, Direction direction, string layer)
        {
            Art u = this[unit];
            Animation a = u.Animations[animation];
            if (!u.Sheets[a.Sheet].TryGetValue(layer, out string path)) return None;
            string suffix = a.Directions == 12 ? ((int)direction * 60).ToString("000") : DirectionNames[(int)direction];
            return Slice(path).TryGetValue(animation + "_" + suffix, out Sprite[] frames) ? frames : None;
        }

        Dictionary<string, Sprite[]> Slice(string path)
        {
            if (sheets.TryGetValue(path, out var done)) return done;
            var texture = Load<Texture2D>(Root + path);
            var sheet = JsonConvert.DeserializeObject<Sheet>(Load<TextAsset>(Root + path).text);
            var sprites = new Dictionary<string, Sprite>();
            foreach (var f in sheet.Frames)
            {
                Rect4 r = f.Value.Area;
                if (r.X + r.W > texture.width || r.Y + r.H > texture.height)
                    throw new Exception($"{path} was imported at {texture.width}x{texture.height}, smaller than its frames need.");
                // The files count from the top left; Unity counts from the bottom left.
                var area = new Rect(r.X, texture.height - r.Y - r.H, r.W, r.H);
                var pivot = new Vector2(f.Value.Pivot.X, 1 - f.Value.Pivot.Y);
                Sprite sprite = Sprite.Create(texture, area, pivot, PixelsPerMetre, 0, SpriteMeshType.FullRect);
                sprite.hideFlags = HideFlags.DontSave; // keep it when another scene opens
                sprites[f.Key] = sprite;
            }
            done = sheet.Animations.ToDictionary(a => a.Key, a => a.Value.Select(n => sprites[n]).ToArray());
            sheets[path] = done;
            return done;
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            T asset = Resources.Load<T>(path);
            if (asset == null) throw new Exception($"Missing art file: Assets/Resources/{path}");
            return asset;
        }
    }
}
