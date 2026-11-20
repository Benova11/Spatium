using System.Collections.Generic;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// A predicted trajectory: consecutive patches in time order, each starting where the last ended, and the events on
    /// them in time order. Owned by the caller of <see cref="ITrajectoryPredictor.Predict(in PredictionRequest, IReadOnlyList{ManoeuvreNode}, TrajectoryPrediction)"/>,
    /// which refills it (capacity kept, no allocation once warm). It also remembers what it was computed from, which is the
    /// predictor's cache (brief §H a): keep one instance per consumer and the unchanged prefix of a plan is reused.
    /// </summary>
    public sealed class TrajectoryPrediction
    {
        readonly List<TrajectoryPatch> _patches = new List<TrajectoryPatch>();
        readonly List<TrajectoryEvent> _events = new List<TrajectoryEvent>();
        readonly List<int> _nodePatches = new List<int>();
        readonly List<ManoeuvreNode> _nodes = new List<ManoeuvreNode>();
        readonly List<TrajectoryEvent> _scratch = new List<TrajectoryEvent>();

        /// <summary>The patches in time order.</summary>
        public IReadOnlyList<TrajectoryPatch> Patches => _patches;

        /// <summary>The events in time order (ties: the order they happen in along the path).</summary>
        public IReadOnlyList<TrajectoryEvent> Events => _events;

        /// <summary>The request this prediction answers (default before the first prediction).</summary>
        public PredictionRequest Request { get; private set; }

        /// <summary>The nodes it was predicted through (a copy, in time order).</summary>
        public IReadOnlyList<ManoeuvreNode> Nodes => _nodes;

        /// <summary>True once a prediction has been written.</summary>
        public bool HasResult { get; private set; }

        /// <summary>How many patches of the last prediction were reused from the one before (the cache's work, for diagnostics).</summary>
        public int ReusedPatches { get; internal set; }

        /// <summary>
        /// The index of the patch that node <paramref name="nodeIndex"/> (index into <see cref="Nodes"/>) opens; −1 when the
        /// path never reaches it (it ends before — impact, patch limit, horizon — or the node lies before the start).
        /// </summary>
        public int PatchAfterNode(int nodeIndex) =>
            nodeIndex >= 0 && nodeIndex < _nodePatches.Count ? _nodePatches[nodeIndex] : -1;

        /// <summary>True when the path reaches node <paramref name="nodeIndex"/> and applies it.</summary>
        public bool ReachesNode(int nodeIndex) => PatchAfterNode(nodeIndex) >= 0;

        /// <summary>
        /// The patch covering <paramref name="time"/>: the last whose start is at or before it and whose end is at or after it
        /// (at a boundary, the later patch). False outside the prediction.
        /// </summary>
        public bool TryGetPatchAt(double time, out int index)
        {
            for (int i = _patches.Count - 1; i >= 0; i--)
            {
                TrajectoryPatch patch = _patches[i];
                if (patch.StartTime <= time && time <= patch.EndTime)
                {
                    index = i;
                    return true;
                }
            }

            index = -1;
            return false;
        }

        /// <summary>Starts a new result for <paramref name="request"/> through <paramref name="nodes"/>, keeping the first <paramref name="keepPatches"/> patches and <paramref name="keepEvents"/> events.</summary>
        internal void Begin(in PredictionRequest request, IReadOnlyList<ManoeuvreNode> nodes, int keepPatches, int keepEvents)
        {
            if (keepPatches < _patches.Count)
            {
                _patches.RemoveRange(keepPatches, _patches.Count - keepPatches);
            }

            if (keepEvents < _events.Count)
            {
                _events.RemoveRange(keepEvents, _events.Count - keepEvents);
            }

            _nodes.Clear();
            _nodePatches.Clear();
            for (int i = 0; i < nodes.Count; i++)
            {
                _nodes.Add(nodes[i]);
                _nodePatches.Add(-1);
            }

            for (int i = 0; i < keepPatches; i++)
            {
                if (_patches[i].AfterNode >= 0 && (i == 0 || _patches[i - 1].AfterNode != _patches[i].AfterNode))
                {
                    _nodePatches[_patches[i].AfterNode] = i;
                }
            }

            Request = request;
            HasResult = true;
            ReusedPatches = keepPatches;
        }

        /// <summary>Forgets the result (and so the cache).</summary>
        public void Clear()
        {
            _patches.Clear();
            _events.Clear();
            _nodes.Clear();
            _nodePatches.Clear();
            Request = default;
            HasResult = false;
            ReusedPatches = 0;
        }

        /// <summary>The predictor's working list for one patch's events (kept here so the predictor stays stateless).</summary>
        internal List<TrajectoryEvent> Scratch => _scratch;

        internal void AddPatch(in TrajectoryPatch patch) => _patches.Add(patch);

        internal void SetPatch(int index, in TrajectoryPatch patch) => _patches[index] = patch;

        internal void AddEvent(in TrajectoryEvent e) => _events.Add(e);

        internal void InsertEvent(int index, in TrajectoryEvent e) => _events.Insert(index, e);

        internal void RemoveEventAt(int index) => _events.RemoveAt(index);

        internal void MarkNode(int nodeIndex, int patchIndex) => _nodePatches[nodeIndex] = patchIndex;
    }
}
