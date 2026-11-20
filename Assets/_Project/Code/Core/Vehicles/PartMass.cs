using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// One part's share of its vehicle's mass properties: mass (dry + resources, kg), centre of mass (m, vehicle frame) and
    /// inertia tensor about that centre (kg·m², vehicle frame).
    /// </summary>
    public readonly struct PartMass
    {
        public PartMass(double mass, Vector3d centreOfMass, Matrix3d inertia)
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
