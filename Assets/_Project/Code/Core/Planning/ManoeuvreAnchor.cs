using Spatium.Core.Bodies;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// Where a node sits (an immutable value): the predicted pre-burn state at its time on the path left by the earlier nodes,
    /// in the BCI frame of the body that owns that patch, and the manoeuvre basis there (brief §B). The gizmo draws its handles
    /// along <see cref="Basis"/>; burn arithmetic takes its orbital rate and period from <see cref="State"/>.
    /// </summary>
    public readonly struct ManoeuvreAnchor
    {
        public ManoeuvreAnchor(double time, BodyId body, StateVector state, ManoeuvreBasis basis, double gravitationalParameter, int patchIndex)
        {
            Time = time;
            Body = body;
            State = state;
            Basis = basis;
            GravitationalParameter = gravitationalParameter;
            PatchIndex = patchIndex;
        }

        /// <summary>The node time, s since J2000.</summary>
        public double Time { get; }

        /// <summary>The body owning the patch at <see cref="Time"/> (the node's frame body).</summary>
        public BodyId Body { get; }

        /// <summary>The pre-burn state relative to <see cref="Body"/> (BCI).</summary>
        public StateVector State { get; }

        /// <summary>The (prograde, normal, radial) basis at <see cref="State"/>.</summary>
        public ManoeuvreBasis Basis { get; }

        /// <summary>μ of <see cref="Body"/>, m³/s².</summary>
        public double GravitationalParameter { get; }

        /// <summary>The patch (of the anchoring prediction) the node sits on.</summary>
        public int PatchIndex { get; }

        /// <summary>The pre-burn orbital angular rate |r × v| / r², rad/s (Robbins' n).</summary>
        public double AngularRate
        {
            get
            {
                double r2 = State.Position.SqrMagnitude;
                return r2 > 0 ? Math.Vector3d.Cross(State.Position, State.Velocity).Magnitude / r2 : 0.0;
            }
        }

        /// <summary>The pre-burn conic's period 2π√(a³/μ), s; +∞ when it is open.</summary>
        public double Period
        {
            get
            {
                double r = State.Position.Magnitude;
                double alpha = 2.0 / r - State.Velocity.SqrMagnitude / GravitationalParameter;
                return alpha > 0 ? Math.MathD.TwoPi / System.Math.Sqrt(GravitationalParameter * alpha * alpha * alpha) : double.PositiveInfinity;
            }
        }
    }
}
