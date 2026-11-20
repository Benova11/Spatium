using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Gravity;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// Predictor v0, built only on <see cref="IGravityModel"/>, <see cref="IOrbitMath"/> and <see cref="IBodyCatalog"/>.
    /// Each patch ends at the earliest of: the horizon, the next manoeuvre node, impact with the body's
    /// reference radius, a reference change, or — when no node is pending — one full revolution of a bound orbit.
    /// It runs several times a second on the main thread, so it allocates nothing once warm: it fills the caller's
    /// <see cref="TrajectoryPrediction"/> (value patches, capacity kept).
    /// </summary>
    public sealed class TrajectoryPredictor : ITrajectoryPredictor
    {
        static readonly IReadOnlyList<ManoeuvreNode> NoNodes = Array.Empty<ManoeuvreNode>();

        readonly IGravityModel _gravity;
        readonly IOrbitMath _orbitMath;
        readonly IBodyCatalog _catalog;

        public TrajectoryPredictor(IGravityModel gravity, IOrbitMath orbitMath, IBodyCatalog catalog)
        {
            _gravity = gravity;
            _orbitMath = orbitMath;
            _catalog = catalog;
        }

        public void Predict(BodyId referenceBody, StateVector state, double time, int maxPatches, double horizon, TrajectoryPrediction into) =>
            Predict(referenceBody, state, time, maxPatches, horizon, NoNodes, into);

        public void Predict(
            BodyId referenceBody, StateVector state, double time, int maxPatches, double horizon, IReadOnlyList<ManoeuvreNode> nodes,
            TrajectoryPrediction into)
        {
            if (into == null)
            {
                throw new ArgumentNullException(nameof(into));
            }

            nodes = nodes ?? NoNodes;
            for (int i = 1; i < nodes.Count; i++)
            {
                if (nodes[i].Time < nodes[i - 1].Time)
                {
                    throw new ArgumentException("Manoeuvre nodes must be sorted by time.", nameof(nodes));
                }
            }

            TrajectoryPrediction patches = into;
            patches.Clear();
            double endOfPrediction = time + System.Math.Max(0.0, horizon);
            int nextNode = 0;
            while (nextNode < nodes.Count && nodes[nextNode].Time < time)
            {
                nextNode++;
            }

            BodyId body = referenceBody;
            double t = time;
            StateVector s = state;

            while (patches.Patches.Count < maxPatches)
            {
                CelestialBodyDefinition definition = _catalog.Get(body);
                double mu = definition.GravitationalParameter;
                OrbitalElements elements = _orbitMath.ElementsFromState(s, mu, t);

                double end = endOfPrediction;
                TrajectoryPatchEnd kind = TrajectoryPatchEnd.Horizon;

                bool nodePending = nextNode < nodes.Count;
                if (nodePending && nodes[nextNode].Time <= end)
                {
                    end = nodes[nextNode].Time;
                    kind = TrajectoryPatchEnd.Manoeuvre;
                }

                if (!nodePending && elements.Eccentricity < 1.0)
                {
                    double revolution = t + _orbitMath.Period(elements, mu);
                    if (revolution <= end)
                    {
                        end = revolution;
                        kind = TrajectoryPatchEnd.ClosedOrbit;
                    }
                }

                if (_orbitMath.TryGetTimeToRadius(s, mu, definition.Radius, RadialDirection.Inward, out double toImpact) && t + toImpact <= end)
                {
                    end = t + toImpact;
                    kind = TrajectoryPatchEnd.Impact;
                }

                bool changes = _gravity.TryFindReferenceChange(body, s, t, end - t, out ReferenceChange change) && change.Time <= end;
                if (changes)
                {
                    end = change.Time;
                    kind = TrajectoryPatchEnd.ReferenceChange;
                }

                StateVector endState = _gravity.Coast(body, s, t, end - t);
                patches.Add(new TrajectoryPatch(body, t, end, s, endState, elements, kind));

                if (kind == TrajectoryPatchEnd.ReferenceChange)
                {
                    body = change.NewBody;
                    s = change.StateInNewFrame;
                    t = change.Time;
                }
                else if (kind == TrajectoryPatchEnd.Manoeuvre)
                {
                    ManoeuvreNode node = nodes[nextNode++];
                    s = new StateVector(endState.Position, endState.Velocity + node.DeltaVIn(ManoeuvreBasis.At(endState)));
                    t = end;
                }
                else
                {
                    break;
                }
            }
        }
    }
}
