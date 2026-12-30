using System;
using System.Collections.Generic;

namespace ToyArmy.Rules
{
    /// <summary>The six sides of a flat-top hex, in the art pack's order (clockwise steps of 60 degrees from the viewer).</summary>
    public enum Direction { Down, DownRight, UpRight, Up, UpLeft, DownLeft }

    /// <summary>A flat-top hex in axial coordinates. Q grows to the right, R grows down the screen.</summary>
    public readonly struct Hex : IEquatable<Hex>
    {
        public readonly int Q;
        public readonly int R;

        public Hex(int q, int r) { Q = q; R = r; }

        static readonly Hex[] Steps =
        {
            new Hex(0, 1), new Hex(1, 0), new Hex(1, -1), new Hex(0, -1), new Hex(-1, 0), new Hex(-1, 1)
        };

        public Hex Neighbor(Direction d) => new Hex(Q + Steps[(int)d].Q, R + Steps[(int)d].R);

        public IEnumerable<Hex> Neighbors()
        {
            for (int i = 0; i < 6; i++) yield return Neighbor((Direction)i);
        }

        public int DistanceTo(Hex o)
        {
            int dq = Q - o.Q, dr = R - o.R;
            return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
        }

        /// <summary>The side that faces the target most directly.</summary>
        public Direction DirectionTo(Hex target)
        {
            // Ground position with x to the right and y down the screen; a hex is sqrt(3) tall for a corner radius of 1.
            double x = 1.5 * (target.Q - Q);
            double y = Math.Sqrt(3) * (target.R - R + (target.Q - Q) / 2.0);
            double degrees = Math.Atan2(x, y) * 180 / Math.PI; // 0 is down, 90 is right
            int step = (int)Math.Round(degrees / 60.0);
            return (Direction)(((step % 6) + 6) % 6);
        }

        public static Direction Opposite(Direction d) => (Direction)(((int)d + 3) % 6);

        /// <summary>Map files use columns and rows; odd columns sit half a hex lower.</summary>
        public static Hex FromColumnRow(int column, int row) => new Hex(column, row - (column - (column & 1)) / 2);
        public int Column => Q;
        public int Row => R + (Q - (Q & 1)) / 2;

        public bool Equals(Hex o) => Q == o.Q && R == o.R;
        public override bool Equals(object obj) => obj is Hex h && Equals(h);
        public override int GetHashCode() => (Q * 397) ^ R;
        public static bool operator ==(Hex a, Hex b) => a.Equals(b);
        public static bool operator !=(Hex a, Hex b) => !a.Equals(b);
        public override string ToString() => $"({Column},{Row})";
    }
}
