using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The assembly rules' tunables (immutable, SI; one home — the engine side maps its settings asset onto this and the
    /// UI reads them from here). <see cref="Default"/> holds the UX spec's values.
    /// </summary>
    public sealed class AssemblySettings
    {
        public AssemblySettings(int partLimit, double rollStep, double diameterTolerance, double nodeMatchTolerance, double hallHeight,
            double nearLimitUtilisation, double overLimitUtilisation, long undoMemoryBudgetBytes, BodyId launchBody)
        {
            PartLimit = partLimit;
            RollStep = rollStep;
            DiameterTolerance = diameterTolerance;
            NodeMatchTolerance = nodeMatchTolerance;
            HallHeight = hallHeight;
            NearLimitUtilisation = nearLimitUtilisation;
            OverLimitUtilisation = overLimitUtilisation;
            UndoMemoryBudgetBytes = undoMemoryBudgetBytes;
            LaunchBody = launchBody;
        }

        /// <summary>
        /// Part limit 300 (UX §15.3), roll step 15°, stack diameters equal within 2 mm (the art validator's tolerance), node
        /// positions matched within 1 mm, hall clear height 120 m, connections flagged at 70 % and 100 % utilisation, an undo
        /// history of at most 64 MiB (estimated by <see cref="DesignHistory"/>: about 1,700 steps of a 300-part vehicle, far more
        /// for smaller ones), launch from Earth.
        /// </summary>
        public static readonly AssemblySettings Default = new AssemblySettings(300, 15.0 * MathD.DegreesToRadians, 0.002, 0.001, 120.0,
            0.70, 1.0, 64L * 1024 * 1024, new BodyId("earth"));

        /// <summary>Most parts a vehicle may have; placing beyond it is refused.</summary>
        public int PartLimit { get; }
        /// <summary>Roll step about an attachment axis, rad.</summary>
        public double RollStep { get; }
        /// <summary>Largest difference of two stack node diameters that still connect, m.</summary>
        public double DiameterTolerance { get; }
        /// <summary>Distance within which two node positions are the same node (symmetry rings, blueprint import), m.</summary>
        public double NodeMatchTolerance { get; }
        /// <summary>The integration hall's clear height, m (taller vehicles are allowed, with an advisory).</summary>
        public double HallHeight { get; }
        /// <summary>Connection utilisation from which the checklist cautions (the loads overlay turns amber), 0..1.</summary>
        public double NearLimitUtilisation { get; }
        /// <summary>Connection utilisation from which a connection is predicted to fail.</summary>
        public double OverLimitUtilisation { get; }
        /// <summary>Estimated memory the undo history may hold before the oldest steps are dropped, bytes.</summary>
        public long UndoMemoryBudgetBytes { get; }
        /// <summary>The body launches start from (the auto condition's surface for stages fired on the pad).</summary>
        public BodyId LaunchBody { get; }
    }
}
