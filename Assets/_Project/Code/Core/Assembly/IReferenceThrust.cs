using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// A stage's engines at a reference condition, with the flight's engine formulas (<c>EnginePerformance</c>: limited
    /// throttle, back-pressure, gimbal direction), and their thrust written as the per-part force records the structural
    /// model reads.
    /// </summary>
    public interface IReferenceThrust
    {
        /// <summary>The engines <paramref name="vehicle"/>'s activation <paramref name="activation"/> lights, at ambient <paramref name="pressure"/> (Pa).</summary>
        IReadOnlyList<EngineThrust> Engines(VehicleState vehicle, int activation, double pressure);

        /// <summary>
        /// Adds each engine's thrust record to <paramref name="records"/>, deflected by <paramref name="gimbalPitch"/> (−1..1 of
        /// its range) about the part's Y axis (the pitch plane of the reference flows).
        /// </summary>
        void AddRecords(IReadOnlyList<EngineThrust> engines, double gimbalPitch, List<PartForceRecord> records);
    }
}
