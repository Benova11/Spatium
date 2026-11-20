using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>What to predict (an immutable value): from a state, for how long, against which target, how precisely.</summary>
    public readonly struct PredictionRequest
    {
        /// <param name="body">The start state's reference body.</param>
        /// <param name="state">The start state, in <paramref name="body"/>'s BCI frame.</param>
        /// <param name="time">The start, s since J2000.</param>
        /// <param name="maxPatches">The most patches (clamped to [1, <see cref="PredictionSettings.MaxPatchLimit"/>]).</param>
        /// <param name="horizon">The longest span, s (clamped to <see cref="PredictionSettings.MaxHorizon"/>).</param>
        /// <param name="target">The body closest approaches are reported against; <see cref="BodyId.None"/> for none.</param>
        /// <param name="precision">How finely the predictor's own root finders refine.</param>
        public PredictionRequest(BodyId body, StateVector state, double time, int maxPatches, double horizon, BodyId target, PredictionPrecision precision)
        {
            Body = body;
            State = state;
            Time = time;
            MaxPatches = maxPatches;
            Horizon = horizon;
            Target = target;
            Precision = precision;
        }

        public BodyId Body { get; }

        public StateVector State { get; }

        public double Time { get; }

        public int MaxPatches { get; }

        public double Horizon { get; }

        public BodyId Target { get; }

        public PredictionPrecision Precision { get; }
    }
}
