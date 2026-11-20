namespace Spatium.Core.Flight
{
    /// <summary>
    /// One stage of a powered-guidance burn plan (SI): its engines' vacuum thrust at full (limited) throttle, their
    /// effective exhaust velocity, the vehicle's mass when it lights (now, for the stage burning), the propellant it can
    /// burn, and the unpowered gap before it lights (separation and spool-up; 0 for the stage burning now).
    /// </summary>
    public readonly struct BurnStage
    {
        public BurnStage(double thrust, double exhaustVelocity, double startMass, double propellant, double gap)
        {
            Thrust = thrust;
            ExhaustVelocity = exhaustVelocity;
            StartMass = startMass;
            Propellant = propellant;
            Gap = gap;
        }

        /// <summary>F, N.</summary>
        public double Thrust { get; }

        /// <summary>v_e = F/ṁ, m/s.</summary>
        public double ExhaustVelocity { get; }

        /// <summary>m₀, kg.</summary>
        public double StartMass { get; }

        /// <summary>Propellant the stage burns, kg.</summary>
        public double Propellant { get; }

        /// <summary>Time without thrust before the stage lights, s.</summary>
        public double Gap { get; }

        /// <summary>True when the stage can push: thrust, exhaust velocity, mass and propellant all positive and finite.</summary>
        public bool CanBurn => Thrust > 0 && ExhaustVelocity > 0 && StartMass > 0 && Propellant > 0 && Propellant < StartMass
                               && !double.IsInfinity(Thrust) && !double.IsInfinity(ExhaustVelocity);
    }
}
