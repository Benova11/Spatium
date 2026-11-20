using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Gravity;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// The reference <see cref="ITrajectoryPredictor"/>, built only on <see cref="IGravityModel"/> (coasting and reference
    /// changes), <see cref="IOrbitMath"/> (elements, apsides, atmosphere entry), <see cref="IEphemeris"/> (node frames),
    /// <see cref="IImpactSearch"/> and <see cref="IClosestApproachSearch"/>. It allocates nothing once warm: the caller's
    /// <see cref="TrajectoryPrediction"/> holds the patches, events and the cache.
    /// <para>
    /// Cache (brief §H a). With the same body, target, precision and patch limit as the cached result:
    /// (1) nodes equal up to index k: when only node k's Δv changed (the drag case) the patches up to the one ending at node k
    /// are kept and node k is re-applied; when node k moved, was added or removed, the patches ending (at a reference change or
    /// an earlier node) before both its old and new time are kept and the next patch is recomputed from its start. (2) A start that
    /// lies later on the cached first conic (to <see cref="PredictionSettings.ConicMatchTolerance"/>, a vehicle on rails) keeps
    /// the first patch's end — no SOI or impact search — and rebuilds only its start and interior events.
    /// </para>
    /// </summary>
    public sealed class TrajectoryPredictor : ITrajectoryPredictor
    {
        static readonly IReadOnlyList<ManoeuvreNode> NoNodes = Array.Empty<ManoeuvreNode>();

        readonly IGravityModel _gravity;
        readonly IOrbitMath _orbitMath;
        readonly IBodyCatalog _catalog;
        readonly IEphemeris _ephemeris;
        readonly IImpactSearch _impacts;
        readonly IClosestApproachSearch _approaches;
        readonly PredictionSettings _settings;

        public TrajectoryPredictor(
            IGravityModel gravity,
            IOrbitMath orbitMath,
            IBodyCatalog catalog,
            IEphemeris ephemeris,
            IImpactSearch impacts,
            IClosestApproachSearch approaches,
            PredictionSettings settings)
        {
            _gravity = gravity;
            _orbitMath = orbitMath;
            _catalog = catalog;
            _ephemeris = ephemeris;
            _impacts = impacts;
            _approaches = approaches;
            _settings = settings;
        }

        public void Predict(BodyId referenceBody, StateVector state, double time, int maxPatches, double horizon, TrajectoryPrediction into) =>
            Predict(new PredictionRequest(referenceBody, state, time, maxPatches, horizon, BodyId.None, PredictionPrecision.Fine), NoNodes, into);

        public void Predict(in PredictionRequest request, IReadOnlyList<ManoeuvreNode> nodes, TrajectoryPrediction into)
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

            var run = new Run(request, nodes, _settings);
            Resume resume = FindResume(in run, into);
            into.Begin(request, nodes, resume.KeepPatches, resume.KeepEvents);
            if (resume.Advanced)
            {
                RebuildFirstPatch(in run, into);
            }

            if (resume.Complete)
            {
                return;
            }

            Continue(in run, into, resume);
        }

        /// <summary>Builds patches from <paramref name="resume"/> until the prediction terminates.</summary>
        void Continue(in Run run, TrajectoryPrediction into, Resume resume)
        {
            IReadOnlyList<ManoeuvreNode> nodes = run.Nodes;
            BodyId body = resume.Body;
            double t = resume.Time;
            StateVector s = resume.State;
            int nextNode = resume.NextNode;
            int lastApplied = resume.LastApplied;
            int pendingMark = resume.PendingMark;

            if (resume.ApplyNodeFirst)
            {
                s = ApplyNode(nodes[nextNode], body, s, t);
                lastApplied = nextNode;
                pendingMark = nextNode;
                nextNode++;
            }
            else
            {
                while (nextNode < nodes.Count && nodes[nextNode].Time < t)
                {
                    nextNode++;
                }
            }

            while (into.Patches.Count < run.MaxPatches)
            {
                CelestialBodyDefinition definition = _catalog.Get(body);
                double mu = definition.GravitationalParameter;
                OrbitalElements elements = _orbitMath.ElementsFromState(s, mu, t);

                double end = run.End;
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

                if (_impacts.TryFind(body, s, t, end - t, run.Tolerance, out double impact) && impact <= end)
                {
                    end = impact;
                    kind = TrajectoryPatchEnd.Impact;
                }

                bool changes = _gravity.TryFindReferenceChange(body, s, t, end - t, out ReferenceChange change) && change.Time <= end;
                if (changes)
                {
                    end = change.Time;
                    kind = TrajectoryPatchEnd.ReferenceChange;
                }

                StateVector endState = _gravity.Coast(body, s, t, end - t);
                BodyId nextBody = changes ? change.NewBody : BodyId.None;
                int index = into.Patches.Count;
                into.AddPatch(new TrajectoryPatch(body, t, end, s, endState, elements, kind, KindOf(kind, elements, nextBody, definition), nextBody, lastApplied));
                if (pendingMark >= 0)
                {
                    into.MarkNode(pendingMark, index);
                    pendingMark = -1;
                }

                FillInterior(in run, into, index, body, s, t, end, nextBody, haveApproach: false, default);
                for (int i = 0; i < into.Scratch.Count; i++)
                {
                    into.AddEvent(into.Scratch[i]);
                }

                if (kind == TrajectoryPatchEnd.ReferenceChange)
                {
                    into.AddEvent(new TrajectoryEvent(TrajectoryEventKind.ReferenceChange, end, change.NewBody, body,
                        change.StateInNewFrame.Position.Magnitude, change.StateInNewFrame, index, -1));
                    body = change.NewBody;
                    s = change.StateInNewFrame;
                    t = change.Time;
                }
                else if (kind == TrajectoryPatchEnd.Manoeuvre)
                {
                    into.AddEvent(new TrajectoryEvent(TrajectoryEventKind.Node, end, body, BodyId.None, endState.Position.Magnitude, endState, index, nextNode));
                    s = ApplyNode(nodes[nextNode], body, endState, end);
                    lastApplied = nextNode;
                    pendingMark = nextNode;
                    nextNode++;
                    t = end;
                }
                else
                {
                    if (kind == TrajectoryPatchEnd.Impact)
                    {
                        into.AddEvent(new TrajectoryEvent(TrajectoryEventKind.Impact, end, body, BodyId.None, endState.Position.Magnitude, endState, index, -1));
                    }

                    break;
                }
            }
        }

        /// <summary>
        /// The node's Δv added to <paramref name="state"/> (in <paramref name="body"/>'s frame at <paramref name="time"/>),
        /// built in the basis of the state relative to the node's frame body (brief §B; the patch's body when none or unknown).
        /// Frames share axes, so the inertial Δv vector is the same in every frame.
        /// </summary>
        StateVector ApplyNode(in ManoeuvreNode node, BodyId body, StateVector state, double time)
        {
            BodyId frame = node.FrameBody.IsNone || !_catalog.Contains(node.FrameBody) ? body : node.FrameBody;
            StateVector inFrame = frame == body ? state : state + _ephemeris.StateRelativeTo(body, frame, time);
            Vector3d deltaV = node.DeltaVIn(ManoeuvreBasis.At(inFrame));
            return new StateVector(state.Position, state.Velocity + deltaV);
        }

        /// <summary>The patch kind table (the one place it is decided): impact and reference changes first, then the shape.</summary>
        static TrajectoryPatchKind KindOf(TrajectoryPatchEnd end, in OrbitalElements elements, BodyId nextBody, CelestialBodyDefinition body)
        {
            switch (end)
            {
                case TrajectoryPatchEnd.Impact:
                    return TrajectoryPatchKind.Impact;
                case TrajectoryPatchEnd.ReferenceChange:
                    return nextBody == body.Parent ? TrajectoryPatchKind.Escape : TrajectoryPatchKind.Encounter;
                default:
                    return elements.Eccentricity < 1.0 ? TrajectoryPatchKind.Elliptic : TrajectoryPatchKind.Hyperbolic;
            }
        }

        /// <summary>
        /// The patch's interior events, in time order, into the prediction's scratch list: first periapsis, first apoapsis,
        /// atmosphere entry and the closest approach to the target (skipped when the patch ends entering the target's region or
        /// is about the target). <paramref name="haveApproach"/> reuses a known closest approach instead of searching.
        /// </summary>
        void FillInterior(in Run run, TrajectoryPrediction into, int index, BodyId body, StateVector s, double t, double end, BodyId nextBody,
            bool haveApproach, in TrajectoryEvent knownApproach)
        {
            List<TrajectoryEvent> scratch = into.Scratch;
            scratch.Clear();
            CelestialBodyDefinition definition = _catalog.Get(body);
            double mu = definition.GravitationalParameter;

            AddPassage(scratch, TrajectoryEventKind.Periapsis, _orbitMath.TimeToPeriapsis(s, mu), body, s, mu, t, end, index);
            AddPassage(scratch, TrajectoryEventKind.Apoapsis, _orbitMath.TimeToApoapsis(s, mu), body, s, mu, t, end, index);

            if (definition.Atmosphere.HasAtmosphere &&
                _orbitMath.TryGetTimeToRadius(s, mu, definition.Radius + definition.Atmosphere.Height, RadialDirection.Inward, out double toAir))
            {
                AddPassage(scratch, TrajectoryEventKind.AtmosphereEntry, toAir, body, s, mu, t, end, index);
            }

            if (haveApproach)
            {
                scratch.Add(knownApproach);
            }
            else if (!run.Target.IsNone && run.Target != body && nextBody != run.Target &&
                     _approaches.TryFind(body, s, t, end - t, run.Target, run.Tolerance, out ClosestApproach approach))
            {
                StateVector relative = approach.Relative;
                scratch.Add(new TrajectoryEvent(TrajectoryEventKind.ClosestApproach, approach.Time, run.Target, BodyId.None, approach.Distance, relative, index, -1));
            }

            // A handful of events: insertion sort by time keeps it allocation-free and stable.
            for (int i = 1; i < scratch.Count; i++)
            {
                TrajectoryEvent e = scratch[i];
                int j = i - 1;
                while (j >= 0 && scratch[j].Time > e.Time)
                {
                    scratch[j + 1] = scratch[j];
                    j--;
                }

                scratch[j + 1] = e;
            }
        }

        void AddPassage(List<TrajectoryEvent> scratch, TrajectoryEventKind kind, double dt, BodyId body, StateVector s, double mu, double t, double end, int index)
        {
            if (dt >= 0 && !double.IsInfinity(dt) && t + dt <= end)
            {
                StateVector there = _orbitMath.Propagate(s, mu, dt);
                scratch.Add(new TrajectoryEvent(kind, t + dt, body, BodyId.None, there.Position.Magnitude, there, index, -1));
            }
        }

        /// <summary>Where to resume from the cached result in <paramref name="into"/> (nothing kept when it does not match).</summary>
        Resume FindResume(in Run run, TrajectoryPrediction into)
        {
            Resume fresh = Resume.Fresh(run.Request);
            if (!into.HasResult || into.Patches.Count == 0)
            {
                return fresh;
            }

            PredictionRequest cached = into.Request;
            PredictionRequest request = run.Request;
            if (cached.Body != request.Body || cached.Target != request.Target || cached.Precision != request.Precision ||
                cached.MaxPatches != request.MaxPatches)
            {
                return fresh;
            }

            bool exact = cached.Time.Equals(request.Time) && cached.State == request.State;
            bool advanced = !exact && OnFirstConic(into, in request);
            if (!exact && !advanced)
            {
                return fresh;
            }

            // The first node that differs, and the node to restart at.
            IReadOnlyList<ManoeuvreNode> old = into.Nodes;
            IReadOnlyList<ManoeuvreNode> nodes = run.Nodes;
            int common = System.Math.Min(old.Count, nodes.Count);
            int k = 0;
            while (k < common && SamePath(old[k], nodes[k]))
            {
                k++;
            }

            // Same nodes: everything holds when the start is the same, or when the path ends by itself (closed revolution,
            // impact, patch limit) rather than at the horizon, which moves with the start.
            bool sameNodes = k == old.Count && k == nodes.Count;
            TrajectoryPatch tail = into.Patches[into.Patches.Count - 1];
            if (sameNodes && ((exact && cached.Horizon.Equals(request.Horizon)) || (tail.End != TrajectoryPatchEnd.Horizon && tail.EndTime <= run.End)))
            {
                return Resume.Everything(into, advanced);
            }

            // Only node k's Δv changed (the drag): keep every patch up to the one ending at node k and re-apply it.
            bool onlyDeltaV = k < common && old[k].Time.Equals(nodes[k].Time) && old[k].FrameBody == nodes[k].FrameBody;
            if (onlyDeltaV)
            {
                int keep = into.PatchAfterNode(k);
                if (keep >= 1 && into.Patches[keep - 1].EndTime <= run.End)
                {
                    TrajectoryPatch last = into.Patches[keep - 1];
                    return new Resume(keep, EventsBefore(into, keep), last.Body, nodes[k].Time, last.EndState, k, last.AfterNode, -1,
                        applyNodeFirst: true, advanced, complete: false);
                }
            }

            // Node k moved (or was added or removed): the patches that end — at a reference change or an earlier node —
            // before both its old and new time are unchanged; restart from the next patch's start.
            double cut = System.Math.Min(k < old.Count ? old[k].Time : double.PositiveInfinity, k < nodes.Count ? nodes[k].Time : double.PositiveInfinity);
            int j = 0;
            while (j < into.Patches.Count && into.Patches[j].EndTime < cut && into.Patches[j].EndTime <= run.End &&
                   (into.Patches[j].End == TrajectoryPatchEnd.ReferenceChange || into.Patches[j].End == TrajectoryPatchEnd.Manoeuvre))
            {
                j++;
            }

            if (j == 0 || j == into.Patches.Count)
            {
                return fresh;
            }

            TrajectoryPatch from = into.Patches[j];
            int mark = from.AfterNode >= 0 && into.PatchAfterNode(from.AfterNode) == j ? from.AfterNode : -1;
            return new Resume(j, EventsBefore(into, j), from.Body, from.StartTime, from.StartState, k, from.AfterNode, mark,
                applyNodeFirst: false, advanced, complete: false);
        }

        /// <summary>How many of the cached events lie on the first <paramref name="patches"/> patches.</summary>
        static int EventsBefore(TrajectoryPrediction into, int patches)
        {
            int count = 0;
            while (count < into.Events.Count && into.Events[count].PatchIndex < patches)
            {
                count++;
            }

            return count;
        }

        /// <summary>The new start lies later on the cached first patch's conic (which ends at a fixed time: a node, an SOI change, an impact).</summary>
        bool OnFirstConic(TrajectoryPrediction into, in PredictionRequest request)
        {
            TrajectoryPatch first = into.Patches[0];
            if (first.Body != request.Body || !(request.Time > first.StartTime) || !(request.Time < first.EndTime) ||
                (first.End != TrajectoryPatchEnd.Manoeuvre && first.End != TrajectoryPatchEnd.ReferenceChange && first.End != TrajectoryPatchEnd.Impact))
            {
                return false;
            }

            double mu = _catalog.Get(first.Body).GravitationalParameter;
            StateVector expected = _orbitMath.Propagate(first.StartState, mu, request.Time - first.StartTime);
            double tolerance = _settings.ConicMatchTolerance;
            return Vector3d.Distance(expected.Position, request.State.Position) <= tolerance * expected.Position.Magnitude &&
                   Vector3d.Distance(expected.Velocity, request.State.Velocity) <= tolerance * expected.Velocity.Magnitude;
        }

        /// <summary>
        /// The cached first patch, started later on its conic: same end, new start and elements; its interior events are
        /// re-emitted (a closest approach still ahead is kept, else searched again) before its kept end event.
        /// </summary>
        void RebuildFirstPatch(in Run run, TrajectoryPrediction into)
        {
            PredictionRequest request = run.Request;
            TrajectoryPatch old = into.Patches[0];
            double mu = _catalog.Get(old.Body).GravitationalParameter;
            OrbitalElements elements = _orbitMath.ElementsFromState(request.State, mu, request.Time);
            into.SetPatch(0, new TrajectoryPatch(old.Body, request.Time, old.EndTime, request.State, old.EndState, elements, old.End, old.Kind, old.NextBody, old.AfterNode));

            int count = 0;
            bool haveApproach = false;
            TrajectoryEvent approach = default;
            TrajectoryEvent endEvent = default;
            bool haveEnd = false;
            while (count < into.Events.Count && into.Events[count].PatchIndex == 0)
            {
                TrajectoryEvent e = into.Events[count];
                if (e.Kind == TrajectoryEventKind.ClosestApproach && e.Time >= request.Time)
                {
                    haveApproach = true;
                    approach = e;
                }
                else if (e.Time.Equals(old.EndTime) && (e.Kind == TrajectoryEventKind.Node || e.Kind == TrajectoryEventKind.ReferenceChange || e.Kind == TrajectoryEventKind.Impact))
                {
                    haveEnd = true;
                    endEvent = e;
                }

                count++;
            }

            for (int i = 0; i < count; i++)
            {
                into.RemoveEventAt(0);
            }

            FillInterior(in run, into, 0, old.Body, request.State, request.Time, old.EndTime, old.NextBody, haveApproach, in approach);
            List<TrajectoryEvent> scratch = into.Scratch;
            for (int i = 0; i < scratch.Count; i++)
            {
                into.InsertEvent(i, scratch[i]);
            }

            if (haveEnd)
            {
                into.InsertEvent(scratch.Count, endEvent);
            }
        }

        /// <summary>Two nodes put the vehicle on the same path (the id is a label).</summary>
        static bool SamePath(in ManoeuvreNode a, in ManoeuvreNode b) =>
            a.Time.Equals(b.Time) && a.FrameBody == b.FrameBody && a.Prograde.Equals(b.Prograde) && a.Normal.Equals(b.Normal) && a.Radial.Equals(b.Radial);

        /// <summary>One prediction's inputs, clamped.</summary>
        readonly struct Run
        {
            public Run(in PredictionRequest request, IReadOnlyList<ManoeuvreNode> nodes, PredictionSettings settings)
            {
                Request = request;
                Nodes = nodes;
                MaxPatches = System.Math.Max(1, System.Math.Min(request.MaxPatches, settings.MaxPatchLimit));
                End = request.Time + MathD.Clamp(request.Horizon, 0.0, settings.MaxHorizon);
                Tolerance = settings.TimeTolerance(request.Precision);
                Target = request.Target;
            }

            public PredictionRequest Request { get; }
            public IReadOnlyList<ManoeuvreNode> Nodes { get; }
            public int MaxPatches { get; }
            public double End { get; }
            public double Tolerance { get; }
            public BodyId Target { get; }
        }

        /// <summary>Where the patch loop picks up.</summary>
        readonly struct Resume
        {
            public Resume(int keepPatches, int keepEvents, BodyId body, double time, StateVector state, int nextNode, int lastApplied,
                int pendingMark, bool applyNodeFirst, bool advanced, bool complete)
            {
                PendingMark = pendingMark;
                KeepPatches = keepPatches;
                KeepEvents = keepEvents;
                Body = body;
                Time = time;
                State = state;
                NextNode = nextNode;
                LastApplied = lastApplied;
                ApplyNodeFirst = applyNodeFirst;
                Advanced = advanced;
                Complete = complete;
            }

            public static Resume Fresh(in PredictionRequest request) =>
                new Resume(0, 0, request.Body, request.Time, request.State, 0, -1, -1, false, false, false);

            public static Resume Everything(TrajectoryPrediction into, bool advanced) =>
                new Resume(into.Patches.Count, into.Events.Count, default, 0, default, 0, -1, -1, false, advanced, true);

            public int KeepPatches { get; }
            public int KeepEvents { get; }
            public BodyId Body { get; }
            public double Time { get; }
            public StateVector State { get; }
            public int NextNode { get; }
            public int LastApplied { get; }
            public int PendingMark { get; }
            public bool ApplyNodeFirst { get; }
            public bool Advanced { get; }
            public bool Complete { get; }
        }
    }
}
