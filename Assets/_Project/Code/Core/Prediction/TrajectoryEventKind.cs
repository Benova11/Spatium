namespace Spatium.Core.Prediction
{
    /// <summary>
    /// The events a predictor reports (M4 brief §C contract; model-agnostic names — an n-body predictor emits the same kinds).
    /// </summary>
    public enum TrajectoryEventKind
    {
        /// <summary>The reference body changes (SOI entry or exit). <see cref="TrajectoryEvent.Body"/> is the new body, <see cref="TrajectoryEvent.OtherBody"/> the one left.</summary>
        ReferenceChange = 0,

        /// <summary>Closest approach to the request's target body on a patch that does not enter the target's region.</summary>
        ClosestApproach = 1,

        /// <summary>A periapsis passage on a patch.</summary>
        Periapsis = 2,

        /// <summary>An apoapsis passage on a patch.</summary>
        Apoapsis = 3,

        /// <summary>The trajectory meets the terrain.</summary>
        Impact = 4,

        /// <summary>The trajectory descends through the top of the body's atmosphere.</summary>
        AtmosphereEntry = 5,

        /// <summary>A manoeuvre node is reached (state before the burn).</summary>
        Node = 6,
    }
}
