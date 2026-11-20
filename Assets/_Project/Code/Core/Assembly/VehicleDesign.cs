using System;
using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// A vehicle as the assembly screen edits it (immutable value; <see cref="IVehicleDesignEditor"/> is the mutable editing
    /// form and replaces it on every edit, which makes undo a swap of values and lets unchanged parts be shared). Parts are
    /// held by instance id, attached node to node (<see cref="DesignAttachment"/>); positions are never stored. Exactly one
    /// part may be the <see cref="RootInstanceId"/>; every other unattached part is the root of a loose sub-assembly on the
    /// floor (<see cref="LooseRoots"/>). The stage list names instance ids; <see cref="AutoStaging"/> says whether it is
    /// rebuilt by <see cref="IAutoStaging"/> after every edit. The payload marker (<see cref="AscentStageLimit"/>; the
    /// assembly stage list can draw it as a "Payload ▸" divider) is the design's own: authored on stock vehicles, "all stages"
    /// for a new design, kept through staging edits. Converts to and from <c>VehicleBlueprint</c> through
    /// <see cref="IDesignBlueprintConverter"/>.
    /// </summary>
    public sealed class VehicleDesign : IEquatable<VehicleDesign>
    {
        static readonly IReadOnlyList<DesignPart> NoChildren = Array.Empty<DesignPart>();

        readonly Dictionary<int, int> _index;
        readonly Dictionary<int, List<DesignPart>> _children = new Dictionary<int, List<DesignPart>>();
        readonly Dictionary<int, int> _treeRoot = new Dictionary<int, int>();

        public VehicleDesign(string name, IReadOnlyList<DesignPart> parts, int rootInstanceId, IReadOnlyList<DesignStage> stages,
            bool autoStaging, int nextInstanceId, int nextSymmetryGroup, int ascentStageLimit = VehicleBlueprint.AllStages)
        {
            AscentStageLimit = System.Math.Max(VehicleBlueprint.NoAscentStages, ascentStageLimit);
            Name = name ?? string.Empty;
            var sorted = new List<DesignPart>(parts ?? Array.Empty<DesignPart>());
            sorted.Sort((a, b) => a.InstanceId.CompareTo(b.InstanceId));
            Parts = sorted;
            _index = new Dictionary<int, int>(sorted.Count);
            int maxId = -1, maxGroup = 0;
            for (int i = 0; i < sorted.Count; i++)
            {
                if (_index.ContainsKey(sorted[i].InstanceId))
                {
                    throw new ArgumentException($"Duplicate part instance id {sorted[i].InstanceId}.", nameof(parts));
                }

                _index.Add(sorted[i].InstanceId, i);
                maxId = System.Math.Max(maxId, sorted[i].InstanceId);
                maxGroup = System.Math.Max(maxGroup, sorted[i].SymmetryGroup);
            }

            RootInstanceId = _index.ContainsKey(rootInstanceId) ? rootInstanceId : -1;
            IndexTrees(sorted);
            Stages = stages ?? Array.Empty<DesignStage>();
            AutoStaging = autoStaging;
            NextInstanceId = System.Math.Max(nextInstanceId, maxId + 1);
            NextSymmetryGroup = System.Math.Max(nextSymmetryGroup, maxGroup + 1);
        }

        /// <summary>An empty hall: no parts, auto-staging on.</summary>
        public static VehicleDesign Empty(string name) => new VehicleDesign(name, Array.Empty<DesignPart>(), -1, Array.Empty<DesignStage>(), true, 0, 1);

        public string Name { get; }
        /// <summary>Every part, sorted by instance id (root, attached and loose).</summary>
        public IReadOnlyList<DesignPart> Parts { get; }
        /// <summary>The root part's instance id; −1 in an empty hall.</summary>
        public int RootInstanceId { get; }
        /// <summary>The stage list, first activation first.</summary>
        public IReadOnlyList<DesignStage> Stages { get; }
        /// <summary>True while staging follows the auto rule (UX §6.2); a manual staging edit turns it off.</summary>
        public bool AutoStaging { get; }
        /// <summary>The instance id the next new part gets.</summary>
        public int NextInstanceId { get; }
        /// <summary>The id the next new symmetry group gets.</summary>
        public int NextSymmetryGroup { get; }

        /// <summary>
        /// The payload marker: the index of the last stage a flight program may fire on its own (the stages after it are the
        /// payload's); <see cref="VehicleBlueprint.AllStages"/> when there is no payload stage. Carried into the blueprint.
        /// </summary>
        public int AscentStageLimit { get; }

        /// <summary>True when <see cref="AscentStageLimit"/> marks a payload (some stage lies beyond it).</summary>
        public bool HasPayloadStages => AscentStageLimit < Stages.Count - 1;

        /// <summary>Children lists and each part's tree top (a part on a parent cycle — only from a corrupted file — is its own top).</summary>
        void IndexTrees(List<DesignPart> parts)
        {
            var tops = new List<int>();
            for (int i = 0; i < parts.Count; i++)
            {
                DesignAttachment a = parts[i].Attachment;
                if (a.IsAttached && _index.ContainsKey(a.ParentInstanceId) && a.ParentInstanceId != parts[i].InstanceId)
                {
                    if (!_children.TryGetValue(a.ParentInstanceId, out List<DesignPart> list))
                    {
                        _children[a.ParentInstanceId] = list = new List<DesignPart>();
                    }

                    list.Add(parts[i]);
                }
                else
                {
                    tops.Add(parts[i].InstanceId);
                }
            }

            for (int t = 0; t < tops.Count; t++)
            {
                var queue = new List<int> { tops[t] };
                for (int head = 0; head < queue.Count; head++)
                {
                    _treeRoot[queue[head]] = tops[t];
                    IReadOnlyList<DesignPart> children = ChildrenOf(queue[head]);
                    for (int c = 0; c < children.Count; c++)
                    {
                        if (!_treeRoot.ContainsKey(children[c].InstanceId))
                        {
                            queue.Add(children[c].InstanceId);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// The same design with another stage list and auto flag. The payload marker is anchored to its stage's identity, not its
        /// index (S4 review note): it follows the stage it was on through a reorder, insertion or removal
        /// (<see cref="StageCorrespondence"/>: the new stage sharing most parts with it; if that stage is gone, the last new stage
        /// that came from one at or before it). "All stages" and "none" stay as they are.
        /// </summary>
        public VehicleDesign WithStages(IReadOnlyList<DesignStage> stages, bool autoStaging) =>
            new VehicleDesign(Name, Parts, RootInstanceId, stages, autoStaging, NextInstanceId, NextSymmetryGroup, MarkerFollowing(stages));

        int MarkerFollowing(IReadOnlyList<DesignStage> stages)
        {
            int marker = AscentStageLimit;
            if (marker < 0 || marker >= Stages.Count || ReferenceEquals(stages, Stages))
            {
                return marker;
            }

            int[] previous = StageCorrespondence.Match(Stages, stages);
            int follow = -1, before = -1;
            for (int s = 0; s < previous.Length; s++)
            {
                if (previous[s] == marker)
                {
                    follow = s;
                }
                else if (previous[s] >= 0 && previous[s] < marker)
                {
                    before = s;
                }
            }

            return follow >= 0 ? follow : before >= 0 ? before : VehicleBlueprint.NoAscentStages;
        }

        /// <summary>The same design with another payload marker (<see cref="AscentStageLimit"/>).</summary>
        public VehicleDesign WithAscentStageLimit(int ascentStageLimit) =>
            new VehicleDesign(Name, Parts, RootInstanceId, Stages, AutoStaging, NextInstanceId, NextSymmetryGroup, ascentStageLimit);

        /// <summary>The same design with other parts and root (id counters only grow).</summary>
        public VehicleDesign WithParts(IReadOnlyList<DesignPart> parts, int rootInstanceId, int nextInstanceId, int nextSymmetryGroup) =>
            new VehicleDesign(Name, parts, rootInstanceId, Stages, AutoStaging, System.Math.Max(NextInstanceId, nextInstanceId),
                System.Math.Max(NextSymmetryGroup, nextSymmetryGroup), AscentStageLimit);

        /// <summary>The same design under another name.</summary>
        public VehicleDesign WithName(string name) =>
            new VehicleDesign(name, Parts, RootInstanceId, Stages, AutoStaging, NextInstanceId, NextSymmetryGroup, AscentStageLimit);

        /// <summary>The part with <paramref name="instanceId"/>, if any.</summary>
        public bool TryGetPart(int instanceId, out DesignPart part)
        {
            if (_index.TryGetValue(instanceId, out int i))
            {
                part = Parts[i];
                return true;
            }

            part = null;
            return false;
        }

        /// <summary>True if the design holds <paramref name="instanceId"/>.</summary>
        public bool Contains(int instanceId) => _index.ContainsKey(instanceId);

        /// <summary>The parts attached directly to <paramref name="instanceId"/>, by instance id.</summary>
        public IReadOnlyList<DesignPart> ChildrenOf(int instanceId) =>
            _children.TryGetValue(instanceId, out List<DesignPart> children) ? children : NoChildren;

        /// <summary><paramref name="instanceId"/> and everything on its far side from its sub-assembly's root, parents first.</summary>
        public IReadOnlyList<int> SubAssembly(int instanceId)
        {
            var ids = new List<int>();
            if (!Contains(instanceId))
            {
                return ids;
            }

            ids.Add(instanceId);
            for (int head = 0; head < ids.Count; head++)
            {
                IReadOnlyList<DesignPart> children = ChildrenOf(ids[head]);
                for (int i = 0; i < children.Count; i++)
                {
                    ids.Add(children[i].InstanceId);
                }
            }

            return ids;
        }

        /// <summary>The top of <paramref name="instanceId"/>'s tree: the root, or the loose sub-assembly's root it hangs from.</summary>
        public int TreeRootOf(int instanceId) => _treeRoot.TryGetValue(instanceId, out int top) ? top : instanceId;

        /// <summary>True if <paramref name="instanceId"/> is the root or hangs from it (it is part of the vehicle, not loose).</summary>
        public bool IsConnected(int instanceId) => RootInstanceId >= 0 && Contains(instanceId) && TreeRootOf(instanceId) == RootInstanceId;

        /// <summary>The roots of the loose sub-assemblies on the floor, by instance id.</summary>
        public IReadOnlyList<int> LooseRoots
        {
            get
            {
                var roots = new List<int>();
                for (int i = 0; i < Parts.Count; i++)
                {
                    if (Parts[i].InstanceId != RootInstanceId && !Parts[i].Attachment.IsAttached)
                    {
                        roots.Add(Parts[i].InstanceId);
                    }
                }

                return roots;
            }
        }

        /// <summary>The number of parts connected to the root (the vehicle's part count; loose parts excluded).</summary>
        public int ConnectedPartCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Parts.Count; i++)
                {
                    if (IsConnected(Parts[i].InstanceId))
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>The parts sharing <paramref name="instanceId"/>'s symmetry group (itself alone when it has none), by instance id.</summary>
        public IReadOnlyList<int> SymmetrySet(int instanceId)
        {
            var set = new List<int>();
            if (!TryGetPart(instanceId, out DesignPart part))
            {
                return set;
            }

            if (part.SymmetryGroup == 0)
            {
                set.Add(instanceId);
                return set;
            }

            for (int i = 0; i < Parts.Count; i++)
            {
                if (Parts[i].SymmetryGroup == part.SymmetryGroup)
                {
                    set.Add(Parts[i].InstanceId);
                }
            }

            return set;
        }

        /// <summary>The index of the stage that fires <paramref name="instanceId"/>; −1 when it is in none.</summary>
        public int StageOf(int instanceId)
        {
            for (int s = 0; s < Stages.Count; s++)
            {
                if (Stages[s].Contains(instanceId))
                {
                    return s;
                }
            }

            return -1;
        }

        /// <summary>Structural equality: same name, parts, root, stages, auto flag, payload marker and id counters.</summary>
        public bool Equals(VehicleDesign other)
        {
            if (other == null || !string.Equals(Name, other.Name, StringComparison.Ordinal) || RootInstanceId != other.RootInstanceId
                || AutoStaging != other.AutoStaging || AscentStageLimit != other.AscentStageLimit || NextInstanceId != other.NextInstanceId || NextSymmetryGroup != other.NextSymmetryGroup
                || Parts.Count != other.Parts.Count || Stages.Count != other.Stages.Count)
            {
                return false;
            }

            for (int i = 0; i < Parts.Count; i++)
            {
                if (!Parts[i].Equals(other.Parts[i]))
                {
                    return false;
                }
            }

            for (int i = 0; i < Stages.Count; i++)
            {
                if (!Stages[i].Equals(other.Stages[i]))
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object obj) => obj is VehicleDesign other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Name, Parts.Count, RootInstanceId, Stages.Count);
    }
}
