namespace Spatium.Core.Assembly
{
    /// <summary>
    /// One leg of a mission target's Δv budget (immutable data): a stable id, a display name, its Δv, m/s, and — for an ascent
    /// leg — the loss that depends on the vehicle (<see cref="AscentLoss"/>; <see cref="AscentLossModel.None"/> otherwise).
    /// </summary>
    public sealed class MissionLegDefinition
    {
        public MissionLegDefinition(string id, string name, double deltaV, AscentLossModel ascentLoss = null)
        {
            Id = id;
            Name = name;
            DeltaV = deltaV;
            AscentLoss = ascentLoss ?? AscentLossModel.None;
        }

        public string Id { get; }
        public string Name { get; }

        /// <summary>
        /// Vacuum-equivalent Δv the leg needs, including typical losses, m/s (0 for an aerodynamic leg) — for an ascent leg the
        /// ideal part only (orbital speed less the site's rotation): the loss is <see cref="DeltaVFor"/>'s.
        /// </summary>
        public double DeltaV { get; }

        /// <summary>The ascent's gravity + steering + drag loss as a function of lift-off T/W (<see cref="AscentLossModel.None"/>: none).</summary>
        public AscentLossModel AscentLoss { get; }

        /// <summary>The leg's Δv for a vehicle with lift-off T/W <paramref name="liftOffThrustToWeight"/>, m/s.</summary>
        public double DeltaVFor(double liftOffThrustToWeight) => DeltaV + AscentLoss.Loss(liftOffThrustToWeight);
    }
}
