using System;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// One node of a body's cube-sphere quadtree: a cube face (0–5, <see cref="CubeSphere"/>), a level (0 = the whole face) and
    /// the cell (<see cref="X"/>, <see cref="Y"/>) of the 2^level × 2^level grid on that face. Value type; equal keys name the
    /// same patch of ground on every frame.
    /// </summary>
    public readonly struct TerrainPatchKey : IEquatable<TerrainPatchKey>
    {
        public TerrainPatchKey(int face, int level, int x, int y)
        {
            Face = face;
            Level = level;
            X = x;
            Y = y;
        }

        /// <summary>The cube face, 0–5.</summary>
        public int Face { get; }

        /// <summary>The depth in the quadtree (0 = the whole face).</summary>
        public int Level { get; }

        /// <summary>The column of the 2^level grid on the face.</summary>
        public int X { get; }

        /// <summary>The row of the 2^level grid on the face.</summary>
        public int Y { get; }

        /// <summary>One of the four children (0–3: x then y bit) one level down.</summary>
        public TerrainPatchKey Child(int index) => new TerrainPatchKey(Face, Level + 1, 2 * X + (index & 1), 2 * Y + (index >> 1));

        /// <summary>The patch's extent in the face's warped coordinates s, t ∈ [−1, 1]: its lower corner and its size.</summary>
        public void Extent(out double s0, out double t0, out double size)
        {
            size = 2.0 / (1 << Level);
            s0 = -1.0 + X * size;
            t0 = -1.0 + Y * size;
        }

        public bool Equals(TerrainPatchKey other) => Face == other.Face && Level == other.Level && X == other.X && Y == other.Y;

        public override bool Equals(object obj) => obj is TerrainPatchKey other && Equals(other);

        public override int GetHashCode() => ((Face * 31 + Level) * 1000003 + X) * 1000033 + Y;

        public override string ToString() => $"f{Face} L{Level} ({X}, {Y})";
    }
}
