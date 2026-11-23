using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// A shown vehicle's firing engines this frame, summed once by the walk over its parts that drives the plumes
    /// (<see cref="VehiclesPresenter"/>): the plume light, the exhaust column and the dust read it instead of walking the parts again.
    /// </summary>
    public readonly struct VehicleExhaust
    {
        public VehicleExhaust(int firing, float levelSum, Vector3 nozzleCentre, Vector3 direction, float seaLevelSum, float seaLevelPeak, float vacuumSum,
            float vacuumPeak)
        {
            Firing = firing;
            LevelSum = levelSum;
            NozzleCentre = nozzleCentre;
            Direction = direction;
            SeaLevelSum = seaLevelSum;
            SeaLevelPeak = seaLevelPeak;
            VacuumSum = vacuumSum;
            VacuumPeak = vacuumPeak;
        }

        /// <summary>How many engines fire.</summary>
        public int Firing { get; }

        /// <summary>The firing engines' levels summed (0..1 each).</summary>
        public float LevelSum { get; }

        /// <summary>The firing nozzles' mean position (scene).</summary>
        public Vector3 NozzleCentre { get; }

        /// <summary>The way the exhaust leaves them (scene, unit).</summary>
        public Vector3 Direction { get; }

        /// <summary>The sea-level engines' levels summed, and the highest one.</summary>
        public float SeaLevelSum { get; }

        public float SeaLevelPeak { get; }

        /// <summary>The vacuum engines' levels summed, and the highest one.</summary>
        public float VacuumSum { get; }

        public float VacuumPeak { get; }

        /// <summary>The firing engines' mean level (0 when none fires).</summary>
        public float MeanLevel => Firing > 0 ? LevelSum / Firing : 0f;
    }

    /// <summary>The shown vehicles' exhaust this frame, read-only (written by <see cref="VehiclesPresenter"/>, which runs first).</summary>
    public interface IVehicleExhaustReader
    {
        /// <summary>The vehicle's exhaust this frame; false when it is not shown.</summary>
        bool TryGetExhaust(int vehicleId, out VehicleExhaust exhaust);

        /// <summary>The active vehicle's exhaust this frame; false when it is not shown.</summary>
        bool TryGetActiveExhaust(out VehicleExhaust exhaust);
    }
}
