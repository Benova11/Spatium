namespace Spatium.Gameplay.Assembly
{
    /// <summary>A part's engine figures for the part panel (UX §10 Modules), SI; the thrust limit is the placed part's tweakable.</summary>
    public readonly struct PartEngineFigures
    {
        public PartEngineFigures(double vacuumThrust, double seaLevelThrust, double vacuumIsp, double seaLevelIsp, double massFlow, double minThrottle,
            double gimbalRange, int restarts, double thrustLimit)
        {
            HasEngine = true;
            VacuumThrust = vacuumThrust;
            SeaLevelThrust = seaLevelThrust;
            VacuumIsp = vacuumIsp;
            SeaLevelIsp = seaLevelIsp;
            MassFlow = massFlow;
            MinThrottle = minThrottle;
            GimbalRange = gimbalRange;
            Restarts = restarts;
            ThrustLimit = thrustLimit;
        }

        /// <summary>No engine.</summary>
        public static readonly PartEngineFigures None = default;

        public bool HasEngine { get; }

        /// <summary>N.</summary>
        public double VacuumThrust { get; }

        /// <summary>N, at the launch body's sea-level Isp.</summary>
        public double SeaLevelThrust { get; }

        /// <summary>s.</summary>
        public double VacuumIsp { get; }

        /// <summary>s.</summary>
        public double SeaLevelIsp { get; }

        /// <summary>Propellant flow at full throttle, kg/s.</summary>
        public double MassFlow { get; }

        /// <summary>The lowest throttle, 0..1 (the thrust limiter's floor).</summary>
        public double MinThrottle { get; }

        /// <summary>Gimbal range, rad.</summary>
        public double GimbalRange { get; }

        /// <summary>Restarts; −1 unlimited.</summary>
        public int Restarts { get; }

        /// <summary>The placed engine's thrust limit, 0..1 (1 for a catalogue card).</summary>
        public double ThrustLimit { get; }
    }
}
