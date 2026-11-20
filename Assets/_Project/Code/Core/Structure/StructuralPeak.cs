namespace Spatium.Core.Structure
{
    /// <summary>
    /// The highest connection utilisation a vehicle has flown through, which component and where (saved with the vehicle;
    /// default = none yet). Written by the structure phase; read through <see cref="IStructureReader"/>.
    /// </summary>
    public readonly struct StructuralPeak
    {
        public StructuralPeak(double utilisation, LoadComponent component, int childPartInstanceId, double time)
        {
            Utilisation = utilisation;
            Component = component;
            ChildPartInstanceId = childPartInstanceId;
            Time = time;
        }

        /// <summary>The peak load over limit (0 before any load was computed).</summary>
        public double Utilisation { get; }

        /// <summary>The governing component at the peak.</summary>
        public LoadComponent Component { get; }

        /// <summary>The connection: the instance id of its child-side part.</summary>
        public int ChildPartInstanceId { get; }

        /// <summary>Simulation time of the peak, s since J2000.</summary>
        public double Time { get; }
    }
}
