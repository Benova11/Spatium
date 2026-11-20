using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Where a coasting vehicle's conic is anchored (derived, not saved): the state it had about <see cref="Body"/> at
    /// <see cref="Epoch"/>, and the state the last coast left it in at <see cref="LastTime"/>. While the vehicle is untouched
    /// between coasts (same body, same state, same time), the next coast propagates from the anchor rather than re-deriving the
    /// conic from the previous step's result — so a ×1 coast accumulates no per-step round-off (≈ 1e-13 relative per Kepler solve,
    /// 90–140 m a day in low lunar orbit) and equals a rails jump over the same span. Anything else that moves the vehicle breaks
    /// the match and the next coast re-anchors. Written only by <c>Simulation.ReferenceFrameHandoff</c>.
    /// </summary>
    public sealed class CoastAnchor
    {
        /// <summary>The clock's own rounding between a coast's end and the next step's start (t₀ + N·dt vs t + dt), s.</summary>
        const double TimeTolerance = 1e-6;

        public bool Valid { get; set; }
        public BodyId Body { get; set; }
        public double Epoch { get; set; }
        public StateVector State { get; set; }
        public double LastTime { get; set; }
        public Vector3d LastPosition { get; set; }
        public Vector3d LastVelocity { get; set; }

        /// <summary>True when the vehicle is where the last coast left it, at <paramref name="time"/>, about <paramref name="body"/>.</summary>
        public bool Continues(BodyId body, Vector3d position, Vector3d velocity, double time) =>
            Valid && Body == body && System.Math.Abs(LastTime - time) <= TimeTolerance && LastPosition == position && LastVelocity == velocity;

        /// <summary>Anchors the conic at <paramref name="state"/> about <paramref name="body"/> at <paramref name="time"/>.</summary>
        public void Anchor(BodyId body, StateVector state, double time)
        {
            Valid = true;
            Body = body;
            Epoch = time;
            State = state;
        }

        /// <summary>Records where a coast left the vehicle.</summary>
        public void Left(Vector3d position, Vector3d velocity, double time)
        {
            LastPosition = position;
            LastVelocity = velocity;
            LastTime = time;
        }
    }
}
