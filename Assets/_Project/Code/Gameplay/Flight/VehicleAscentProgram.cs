namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// The ascent program a session's vehicle brings with it (immutable; carried by the session request): a stock vehicle's
    /// own tuned values (<see cref="Tuned"/>), or, for a design from the hall, only its lift-off thrust-to-weight
    /// (<see cref="Derived"/>), from which <see cref="IAscentProgramSource"/> derives the kick. A value that is NaN is taken
    /// from the defaults in <see cref="FlightControlSettings"/>. SI: speeds m/s, angles rad, accelerations m/s², pressures Pa.
    /// </summary>
    public sealed class VehicleAscentProgram
    {
        /// <summary>No vehicle data: the defaults as they stand (a session started without a vehicle program).</summary>
        public static readonly VehicleAscentProgram Defaults = new VehicleAscentProgram(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);

        VehicleAscentProgram(double pitchOverSpeed, double pitchKick, double maxAcceleration, double maxDynamicPressure,
            double handoverDynamicPressure, double handoverAltitude, double liftOffThrustToWeight)
        {
            PitchOverSpeed = pitchOverSpeed;
            PitchKick = pitchKick;
            MaxAcceleration = maxAcceleration;
            MaxDynamicPressure = maxDynamicPressure;
            HandoverDynamicPressure = handoverDynamicPressure;
            HandoverAltitude = handoverAltitude;
            LiftOffThrustToWeight = liftOffThrustToWeight;
        }

        /// <summary>A stock vehicle's own program: every vehicle value given.</summary>
        public static VehicleAscentProgram Tuned(double pitchOverSpeed, double pitchKick, double maxAcceleration, double maxDynamicPressure,
            double handoverDynamicPressure, double handoverAltitude) =>
            new VehicleAscentProgram(pitchOverSpeed, pitchKick, maxAcceleration, maxDynamicPressure, handoverDynamicPressure, handoverAltitude, double.NaN);

        /// <summary>A design's program: the defaults, with the kick derived from its lift-off thrust-to-weight (sea level).</summary>
        public static VehicleAscentProgram Derived(double liftOffThrustToWeight) =>
            new VehicleAscentProgram(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, liftOffThrustToWeight);

        /// <summary>
        /// A design's program as the trim search chose it (S7 T1: <c>Spatium.Core.Proving.IAscentTrim</c>, its <c>AscentTrimResult.Program</c>): the
        /// open loop it flew — pitch-over speed, kick, max-Q limit — over the defaults. The seam the hall's launch moves to once it waits for a trim
        /// (it still sends <see cref="Derived"/>).
        /// </summary>
        public static VehicleAscentProgram Trimmed(double pitchOverSpeed, double pitchKick, double maxDynamicPressure) =>
            new VehicleAscentProgram(pitchOverSpeed, pitchKick, double.NaN, maxDynamicPressure, double.NaN, double.NaN, double.NaN);

        /// <summary>A program as a save's launch section recorded it (S6 T6b): every value as it was, NaN where it was not given.</summary>
        public static VehicleAscentProgram Recorded(double pitchOverSpeed, double pitchKick, double maxAcceleration, double maxDynamicPressure,
            double handoverDynamicPressure, double handoverAltitude, double liftOffThrustToWeight) =>
            new VehicleAscentProgram(pitchOverSpeed, pitchKick, maxAcceleration, maxDynamicPressure, handoverDynamicPressure, handoverAltitude,
                liftOffThrustToWeight);

        public double PitchOverSpeed { get; }
        public double PitchKick { get; }
        public double MaxAcceleration { get; }
        public double MaxDynamicPressure { get; }
        public double HandoverDynamicPressure { get; }
        public double HandoverAltitude { get; }

        /// <summary>The design's lift-off thrust-to-weight the kick is derived from; NaN when the kick is given (or defaulted).</summary>
        public double LiftOffThrustToWeight { get; }
    }
}
