using System;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>An attach node in the part frame (origin at the centre of the bounding cylinder, +Z along its axis), metres.</summary>
    [Serializable]
    public sealed class AttachNodeData
    {
        public string id;
        public double x;
        public double y;
        public double z;
        public double directionX;
        public double directionY;
        public double directionZ = 1;
        public double size;
    }
}
