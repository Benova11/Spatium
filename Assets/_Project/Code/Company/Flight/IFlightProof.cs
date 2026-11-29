namespace Spatium.Company.Flight
{
    /// <summary>
    /// The flight side's estimate for one design, destination and payload, nominal (no variation): speed to spare (Δv margin,
    /// m/s; negative = short), the upper stage's fuel reserve at orbit (fraction of its propellant; negative = runs dry), and the
    /// lift-off thrust-to-weight against the floor below which the flight side will not fly it.
    /// </summary>
    public sealed class FlightEstimate
    {
        public FlightEstimate(double speedToSpareMs, double reserveFraction, double liftoffThrustToWeight, double liftoffFloor, double upperThrustToWeight)
        {
            SpeedToSpareMs = speedToSpareMs;
            ReserveFraction = reserveFraction;
            LiftoffThrustToWeight = liftoffThrustToWeight;
            LiftoffFloor = liftoffFloor;
            UpperThrustToWeight = upperThrustToWeight;
        }

        public double SpeedToSpareMs { get; }
        public double ReserveFraction { get; }
        public double LiftoffThrustToWeight { get; }

        /// <summary>The lowest lift-off thrust-to-weight the flight side accepts.</summary>
        public double LiftoffFloor { get; }

        /// <summary>The upper stage's thrust-to-weight at ignition.</summary>
        public double UpperThrustToWeight { get; }

        public bool ClearsLiftoffFloor => LiftoffThrustToWeight >= LiftoffFloor;
    }

    /// <summary>
    /// What a design can do — the question the company asks before it commits anything. Company code never computes a trajectory;
    /// it asks this. Implementations: the paper game's rocket equation (<c>PaperFlightProof</c>, the stand-in) now; the flight
    /// simulation's Prove (Spatium.Core, through an adapter in a composition root) next sprint. Pure and deterministic.
    /// </summary>
    public interface IFlightProof
    {
        /// <summary>Nominal performance carrying <paramref name="payloadKg"/> to the destination.</summary>
        FlightEstimate Estimate(FlightSheet sheet, string destinationId, double payloadKg);

        /// <summary>The most it can carry there with a non-negative nominal margin that still clears the lift-off floor, kg (0 = cannot reach).</summary>
        double MaxPayloadKg(FlightSheet sheet, string destinationId);

        /// <summary>The most it can carry there keeping <paramref name="speedToSpareMs"/> of nominal margin (capped at <see cref="MaxPayloadKg"/>), kg.</summary>
        double PayloadWithMarginKg(FlightSheet sheet, string destinationId, double speedToSpareMs);

        /// <summary>The chance the flight's own variation leaves it short with this payload (0–1), from a fixed sample: the same answer every call.</summary>
        double ShortfallChance(FlightSheet sheet, string destinationId, double payloadKg);
    }
}
