using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>A place where another part attaches, in the part's own frame.</summary>
    public sealed class AttachNodeDefinition
    {
        public AttachNodeDefinition(string id, Vector3d position, Vector3d direction, double size)
        {
            Id = id;
            Position = position;
            Direction = direction.Normalized;
            Size = size;
        }

        public string Id { get; }

        /// <summary>Node position, m, part frame.</summary>
        public Vector3d Position { get; }

        /// <summary>Unit direction pointing out of the part toward what attaches here (the connection axis).</summary>
        public Vector3d Direction { get; }

        /// <summary>Connection diameter, m.</summary>
        public double Size { get; }
    }
}
