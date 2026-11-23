using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Flow;
using Spatium.Services.Storage;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// The flight's launch as a save section (<c>launch</c>; S6 T6b): the blueprint that stood on the pad, its ascent program, the launch site,
    /// the mission target, where it was launched from and the name the hall reopens it under. Loading a save puts it back as the session's
    /// request (<see cref="ISessionRequestUpdate"/>), so after a load from another session — CONTINUE from the entry screen — <c>Revert to
    /// launch</c> without a launch autosave rebuilds the same pad, and <c>Revert to assembly</c> opens the vehicle as launched. A save without
    /// the section (older) leaves the session's request as it is — and so does a section that decodes but does not describe a launch this build
    /// can stand on the pad (<see cref="LaunchRecords.IsValid"/>): a restore never throws (it runs after the simulation's roots were swapped).
    /// </summary>
    public sealed class LaunchSaveSection : IFlightSaveSection
    {
        readonly ISessionRequestSource _source;
        readonly ISessionRequestUpdate _update;
        readonly IPartCatalog _parts;

        public LaunchSaveSection(ISessionRequestSource source, ISessionRequestUpdate update, IPartCatalog parts, IFlightSaveSections sections)
        {
            _source = source;
            _update = update;
            _parts = parts;
            sections.Register(this);
        }

        public string Key => "launch";

        public object Capture() => _source.CurrentSession != null ? LaunchRecords.Of(_source.CurrentSession) : null;

        public void Restore(object value)
        {
            if (value is LaunchRecord record && LaunchRecords.IsValid(record, _parts))
            {
                _update.Adopt(LaunchRecords.ToRequest(record));
            }
            else
            {
                ResetToDefault();
            }
        }

        /// <summary>A save without a launch: the session keeps its own launch (no longer a load from a save).</summary>
        public void ResetToDefault()
        {
            SessionRequest current = _source.CurrentSession;
            if (current != null && current.Resumes)
            {
                _update.Adopt(SessionRequest.Launched(current.Vehicle, current.AscentProgram, current.ReturnToAssembly, current.LaunchSiteId, current.Target,
                    current.Origin));
            }
        }
    }

    /// <summary>The launch section's plain data (arrays and primitives: what the save's state codec writes).</summary>
    public sealed class LaunchRecord
    {
        public string VehicleName;
        public LaunchPartRecord[] Parts;
        public LaunchStageRecord[] Stages;
        public int AscentStageLimit;

        /// <summary>Pitch-over speed, kick, max acceleration, max q, handover q, handover altitude, lift-off thrust-to-weight (NaN: not given).</summary>
        public double[] AscentProgram;

        public string LaunchSiteId;
        public string Target;
        public LaunchOrigin Origin;

        /// <summary>The name the hall reopens the vehicle under (the design's, or the stock copy's).</summary>
        public string HallName;
    }

    /// <summary>One placed part of the launch blueprint.</summary>
    public sealed class LaunchPartRecord
    {
        public int InstanceId;
        public string PartId;
        public int ParentInstanceId;
        public string AttachNodeId;
        public string ParentAttachNodeId;
        public Vector3d Position;
        public QuaternionD Rotation;
        public string[] FillResources;
        public double[] FillFractions;
        public double ThrustLimit;
    }

    /// <summary>One stage of the launch blueprint.</summary>
    public sealed class LaunchStageRecord
    {
        public int[] PartInstanceIds;
        public string Role;
    }

    /// <summary>Session request ↔ launch record, the one mapper.</summary>
    public static class LaunchRecords
    {
        public static LaunchRecord Of(SessionRequest request)
        {
            VehicleBlueprint blueprint = request.Vehicle;
            var parts = new LaunchPartRecord[blueprint.Parts.Count];
            for (int i = 0; i < parts.Length; i++)
            {
                PartPlacement placement = blueprint.Parts[i];
                var fills = placement.Settings.Fills;
                var resources = new string[fills.Count];
                var fractions = new double[fills.Count];
                for (int f = 0; f < fills.Count; f++)
                {
                    resources[f] = fills[f].Resource.Value;
                    fractions[f] = fills[f].Fraction;
                }

                parts[i] = new LaunchPartRecord
                {
                    InstanceId = placement.InstanceId, PartId = placement.PartId, ParentInstanceId = placement.ParentInstanceId,
                    AttachNodeId = placement.AttachNodeId, ParentAttachNodeId = placement.ParentAttachNodeId, Position = placement.Position,
                    Rotation = placement.Rotation, FillResources = resources, FillFractions = fractions, ThrustLimit = placement.Settings.ThrustLimit,
                };
            }

            var stages = new LaunchStageRecord[blueprint.Stages.Count];
            for (int i = 0; i < stages.Length; i++)
            {
                var ids = new int[blueprint.Stages[i].PartInstanceIds.Count];
                for (int p = 0; p < ids.Length; p++)
                {
                    ids[p] = blueprint.Stages[i].PartInstanceIds[p];
                }

                stages[i] = new LaunchStageRecord { PartInstanceIds = ids, Role = blueprint.Stages[i].Role };
            }

            VehicleAscentProgram program = request.AscentProgram;
            return new LaunchRecord
            {
                VehicleName = blueprint.Name, Parts = parts, Stages = stages, AscentStageLimit = blueprint.AscentStageLimit,
                AscentProgram = new[]
                {
                    program.PitchOverSpeed, program.PitchKick, program.MaxAcceleration, program.MaxDynamicPressure, program.HandoverDynamicPressure,
                    program.HandoverAltitude, program.LiftOffThrustToWeight,
                },
                LaunchSiteId = request.LaunchSiteId, Target = request.Target.IsNone ? string.Empty : request.Target.Value, Origin = request.Origin,
                HallName = HallName(request),
            };
        }

        /// <summary>
        /// Whether a decoded record describes a launch this build can rebuild: parts present, each a part of <paramref name="catalog"/>, fills
        /// paired (a resource and a finite fraction each), one root with every other part hanging from it by unique instance ids, and stages
        /// naming only those parts. <see cref="ToRequest"/> is only for a record that passes.
        /// </summary>
        public static bool IsValid(LaunchRecord record, IPartCatalog catalog)
        {
            if (record?.Parts == null || record.Parts.Length == 0)
            {
                return false;
            }

            var ids = new HashSet<int>();
            int root = -1;
            foreach (LaunchPartRecord part in record.Parts)
            {
                if (part == null || !catalog.TryGet(part.PartId, out _) || !ids.Add(part.InstanceId) || !FillsPaired(part))
                {
                    return false;
                }

                if (part.ParentInstanceId < 0)
                {
                    if (root >= 0)
                    {
                        return false;
                    }

                    root = part.InstanceId;
                }
            }

            if (root < 0 || !AllHangFromRoot(record.Parts, root))
            {
                return false;
            }

            foreach (LaunchStageRecord stage in record.Stages ?? new LaunchStageRecord[0])
            {
                if (stage == null)
                {
                    return false;
                }

                foreach (int id in stage.PartInstanceIds ?? new int[0])
                {
                    if (!ids.Contains(id))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        static bool FillsPaired(LaunchPartRecord part)
        {
            int count = part.FillResources?.Length ?? 0;
            if (count != (part.FillFractions?.Length ?? 0))
            {
                return false;
            }

            for (int f = 0; f < count; f++)
            {
                if (string.IsNullOrEmpty(part.FillResources[f]) || double.IsNaN(part.FillFractions[f]) || double.IsInfinity(part.FillFractions[f]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Every part reached from the root through its parent (no detached parts, no loops).</summary>
        static bool AllHangFromRoot(LaunchPartRecord[] parts, int root)
        {
            var placed = new HashSet<int> { root };
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (LaunchPartRecord part in parts)
                {
                    if (!placed.Contains(part.InstanceId) && placed.Contains(part.ParentInstanceId))
                    {
                        placed.Add(part.InstanceId);
                        grew = true;
                    }
                }
            }

            return placed.Count == parts.Length;
        }

        /// <summary>
        /// The session request a record stands for: the blueprint and program as launched; the hall reopens a copy of the blueprint under the
        /// recorded name (a design's own name when it came from the hall, which keeps <c>Revert to assembly</c> offered).
        /// </summary>
        public static SessionRequest ToRequest(LaunchRecord record)
        {
            var parts = new List<PartPlacement>(record.Parts.Length);
            foreach (LaunchPartRecord part in record.Parts)
            {
                int count = part.FillResources?.Length ?? 0;
                var fills = new ResourceFill[count];
                for (int f = 0; f < count; f++)
                {
                    fills[f] = new ResourceFill(new ResourceId(part.FillResources[f]), part.FillFractions[f]);
                }

                parts.Add(new PartPlacement(part.InstanceId, part.PartId, part.ParentInstanceId, part.AttachNodeId, part.ParentAttachNodeId, part.Position,
                    part.Rotation, new PartSettings(fills, part.ThrustLimit)));
            }

            var stages = new List<BlueprintStage>(record.Stages?.Length ?? 0);
            foreach (LaunchStageRecord stage in record.Stages ?? new LaunchStageRecord[0])
            {
                stages.Add(new BlueprintStage(stage.PartInstanceIds ?? new int[0], stage.Role));
            }

            var blueprint = new VehicleBlueprint(record.VehicleName, parts, stages, record.AscentStageLimit);
            double[] p = record.AscentProgram != null && record.AscentProgram.Length == 7 ? record.AscentProgram : null;
            VehicleAscentProgram program = p == null ? VehicleAscentProgram.Defaults : VehicleAscentProgram.Recorded(p[0], p[1], p[2], p[3], p[4], p[5], p[6]);
            BodyId target = string.IsNullOrEmpty(record.Target) ? BodyId.None : new BodyId(record.Target);
            AssemblyRequest hall = AssemblyRequest.OpenCopyOf(blueprint, string.IsNullOrEmpty(record.HallName) ? record.VehicleName : record.HallName);
            return SessionRequest.Launched(blueprint, program, hall, record.LaunchSiteId, target, record.Origin);
        }

        static string HallName(SessionRequest request)
        {
            AssemblyRequest hall = request.ReturnToAssembly;
            if (hall.Kind == AssemblyOpenKind.Design && hall.Design != null)
            {
                return hall.Design.Name;
            }

            return hall.Name.Length > 0 ? hall.Name : request.Vehicle.Name;
        }
    }
}
