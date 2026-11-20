namespace Spatium.Core.Vehicles
{
    /// <summary>Derived flight figures for one vehicle at one instant (SI).</summary>
    public readonly struct VehicleTelemetrySnapshot
    {
        public VehicleTelemetrySnapshot(
            double mass,
            double thrust,
            double maxThrust,
            double localGravity,
            double thrustToWeight,
            double acceleration,
            double stageDeltaV,
            double burnTimeRemaining,
            double maxMassFlow,
            double shutdownDeltaV)
        {
            ShutdownDeltaV = shutdownDeltaV;
            Mass = mass;
            Thrust = thrust;
            MaxThrust = maxThrust;
            LocalGravity = localGravity;
            ThrustToWeight = thrustToWeight;
            Acceleration = acceleration;
            StageDeltaV = stageDeltaV;
            BurnTimeRemaining = burnTimeRemaining;
            MaxMassFlow = maxMassFlow;
        }

        /// <summary>Total mass, kg.</summary>
        public double Mass { get; }

        /// <summary>Thrust produced in the last step, N.</summary>
        public double Thrust { get; }

        /// <summary>Vacuum thrust of the running (ignited) engines at full throttle, N.</summary>
        public double MaxThrust { get; }

        /// <summary>Magnitude of the local gravitational acceleration, m/s².</summary>
        public double LocalGravity { get; }

        /// <summary>Current thrust / (mass × local gravity); +∞ under thrust where gravity is zero, 0 without thrust.</summary>
        public double ThrustToWeight { get; }

        /// <summary>Magnitude of the proper (non-gravitational) acceleration, m/s².</summary>
        public double Acceleration { get; }

        /// <summary>
        /// Δv of the running engines on the propellant they can reach, by the rocket equation with their combined vacuum
        /// Isp, m/s. 0 when no engine is running.
        /// </summary>
        public double StageDeltaV { get; }

        /// <summary>Time until the running engines exhaust a propellant at full throttle, s; 0 when none is running.</summary>
        public double BurnTimeRemaining { get; }

        /// <summary>Propellant mass flow of the running (ignited) engines at full throttle, kg/s (MaxThrust / MaxMassFlow is their vacuum exhaust velocity).</summary>
        public double MaxMassFlow { get; }

        /// <summary>
        /// The speed the running engines will still add after a shutdown command, m/s: they spool down over
        /// throttle × spool time at half their present thrust on average. Guidance cuts off this much early.
        /// </summary>
        public double ShutdownDeltaV { get; }
    }
}
