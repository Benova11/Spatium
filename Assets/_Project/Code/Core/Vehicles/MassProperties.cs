using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>A vehicle's mass (kg), centre of mass (m, vehicle frame) and inertia tensor about it (kg·m², vehicle frame).</summary>
    public readonly struct MassProperties
    {
        public MassProperties(double mass, Vector3d centreOfMass, Matrix3d inertia)
        {
            Mass = mass;
            CentreOfMass = centreOfMass;
            Inertia = inertia;
        }

        public double Mass { get; }
        public Vector3d CentreOfMass { get; }
        public Matrix3d Inertia { get; }
    }
}
