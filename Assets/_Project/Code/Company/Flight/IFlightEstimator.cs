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
    /// The flight side's instant estimate of a sheet — its rocket-sheet arithmetic, no flight flown. The company asks it when a proof is
    /// requested (the provisional numbers a record holds until the proof arrives), for sheets nobody has asked a proof of (a draft on the
    /// desk, the chief engineer's candidates), and for the shape of the curve around a proven point (<c>IDesignPerformance</c>). Rules and
    /// read models do not take this: they take <c>IDesignPerformance</c>, which reads the proof records. Implementations: the paper game's
    /// rocket equation (<c>PaperFlightEstimator</c>, the stand-in); the simulation's hall estimate through an adapter in Spatium.Gameplay.
    /// Pure, deterministic and cheap: the same question gives the same answer, bit for bit.
    /// </summary>
    public interface IFlightEstimator
    {
        /// <summary>
        /// The identity of the flight side's data and rule (parts, engines, site, estimate settings): part of every proof's fingerprint, so
        /// a proof made on other data is seen to be stale.
        /// </summary>
        string ModelId { get; }

        /// <summary>
        /// True when the flight side can prove a design to the destination by flying it; false when the estimate is all there is (the
        /// prototype proves low orbit and polar orbit only).
        /// </summary>
        bool Proves(string destinationId);

        /// <summary>
        /// Why the flight side's parts cannot build the sheet, in plain words ("the 3.7 m thrust structure takes 1, 4, 5, 8 or 9 engines,
        /// not 7"); empty when they can. A sheet with a problem carries nothing and is not to be built.
        /// </summary>
        string BuildProblem(FlightSheet sheet);

        /// <summary>Nominal performance carrying <paramref name="payloadKg"/> to the destination.</summary>
        FlightEstimate Estimate(FlightSheet sheet, string destinationId, double payloadKg);

        /// <summary>The most it can carry there with a non-negative nominal margin that still clears the lift-off floor, kg (0 = cannot reach).</summary>
        double MaxPayloadKg(FlightSheet sheet, string destinationId);

        /// <summary>
        /// The most it can carry there keeping <paramref name="speedToSpareMs"/> of nominal margin, kg. For a margin of 0 or more it is
        /// capped at <see cref="MaxPayloadKg"/>; a negative margin (a proof found the design better than the estimate) may go beyond it.
        /// </summary>
        double PayloadWithMarginKg(FlightSheet sheet, string destinationId, double speedToSpareMs);

        /// <summary>
        /// The chance the flight's own variation leaves it with less than <paramref name="neededSpeedToSpareMs"/> of the estimate's speed to
        /// spare with this payload (0–1), from a fixed sample: the same answer every call. 0 asks for the estimate's own shortfall chance; a
        /// proof's correction asks for the chance against the proven curve.
        /// </summary>
        double ShortfallChance(FlightSheet sheet, string destinationId, double payloadKg, double neededSpeedToSpareMs);
    }
}
