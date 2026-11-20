using System;
using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A rocket engine. Thrust acts along the part's +Z (the nose direction) at the part origin, deflected by the
    /// gimbal about the part's X and Y axes.
    /// </summary>
    public sealed class EngineModuleDefinition : IPartModuleDefinition
    {
        public EngineModuleDefinition(
            double vacuumThrust,
            double vacuumIsp,
            double seaLevelIsp,
            double minThrottle,
            IReadOnlyList<PropellantRatio> propellants,
            double gimbalRange,
            int restarts,
            double spoolTime)
        {
            if (!(vacuumThrust > 0)) throw new ArgumentOutOfRangeException(nameof(vacuumThrust));
            if (!(vacuumIsp > 0)) throw new ArgumentOutOfRangeException(nameof(vacuumIsp));
            if (seaLevelIsp < 0 || seaLevelIsp > vacuumIsp) throw new ArgumentOutOfRangeException(nameof(seaLevelIsp));
            if (propellants == null || propellants.Count == 0) throw new ArgumentException("An engine burns something.", nameof(propellants));
            VacuumThrust = vacuumThrust;
            VacuumIsp = vacuumIsp;
            SeaLevelIsp = seaLevelIsp;
            MinThrottle = minThrottle;
            Propellants = propellants;
            GimbalRange = gimbalRange;
            Restarts = restarts;
            SpoolTime = spoolTime;
        }

        /// <summary>Thrust in vacuum at full throttle, N.</summary>
        public double VacuumThrust { get; }

        /// <summary>Specific impulse in vacuum, s.</summary>
        public double VacuumIsp { get; }

        /// <summary>Specific impulse at standard sea-level pressure, s.</summary>
        public double SeaLevelIsp { get; }

        /// <summary>The lowest throttle the engine runs at, 0..1 (a command below it but above 0 is raised to it).</summary>
        public double MinThrottle { get; }

        /// <summary>The propellant mixture by mass fraction.</summary>
        public IReadOnlyList<PropellantRatio> Propellants { get; }

        /// <summary>Largest gimbal deflection about each of the part's X and Y axes, rad.</summary>
        public double GimbalRange { get; }

        /// <summary>Re-ignitions allowed after the first; −1 = unlimited.</summary>
        public int Restarts { get; }

        /// <summary>Time to spool from 0 to full throttle, s; 0 = instant.</summary>
        public double SpoolTime { get; }

        /// <summary>
        /// Whether an engine that has lit <paramref name="ignitionsSoFar"/> times may light again: the first ignition is
        /// free; every later one is a restart (the one home of the restart rule).
        /// </summary>
        public bool AllowsIgnition(int ignitionsSoFar) => ignitionsSoFar == 0 || Restarts < 0 || ignitionsSoFar <= Restarts;

        public IPartModuleState CreateState() => new EngineModuleState();
    }
}
