using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Spatium.Core.Assembly;
using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// The reference <see cref="ICraftFileSerializer"/> (Newtonsoft; the one mapper between <see cref="CraftDocument"/> and
    /// <see cref="CraftRecord"/>). Reading: parse to a JSON tree (dates as UTC), run the migration table from the file's
    /// <c>format_version</c> (absent = 0) up to <see cref="FormatVersion"/>, then map; fields the record does not know are
    /// ignored. A part id the catalog lacks (or knows only as a placeholder) is kept and reported with its recorded dry mass.
    /// Tweakables are brought into range by <see cref="ITweakableRules"/> and the changes reported. Any damage reads as
    /// <see cref="CraftLoadError.Unreadable"/>; nothing throws. Main thread: it reads the catalog and the missing-part registry,
    /// which the main thread changes.
    /// </summary>
    public sealed class CraftFileSerializer : ICraftFileSerializer
    {
        /// <summary>The format this build writes.</summary>
        public const int FormatVersion = 2;

        static readonly KeyValuePair<string, StageConditionKind>[] ConditionNames =
        {
            new KeyValuePair<string, StageConditionKind>("auto", StageConditionKind.Auto),
            new KeyValuePair<string, StageConditionKind>("surface", StageConditionKind.Surface),
            new KeyValuePair<string, StageConditionKind>("vacuum", StageConditionKind.Vacuum),
        };

        static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            DateTimeZoneHandling = DateTimeZoneHandling.Utc,
            DateFormatHandling = DateFormatHandling.IsoDateFormat,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            NullValueHandling = NullValueHandling.Include,
            Formatting = Formatting.Indented,
        };

        readonly IPartCatalog _parts;
        readonly IMissingParts _missing;
        readonly ITweakableRules _tweakables;
        readonly CraftMigrationTable _migrations;

        public CraftFileSerializer(IPartCatalog parts, IMissingParts missing, ITweakableRules tweakables, CraftMigrationTable migrations)
        {
            _parts = parts;
            _missing = missing;
            _tweakables = tweakables;
            _migrations = migrations;
        }

        public int CurrentFormatVersion => FormatVersion;

        public string Serialize(CraftDocument document)
        {
            VehicleDesign design = document.Design;
            var record = new CraftRecord
            {
                FormatVersion = FormatVersion,
                CraftId = document.CraftId,
                Name = design.Name,
                Description = document.Description,
                CreatedUtc = DateTime.SpecifyKind(document.CreatedUtc, DateTimeKind.Utc),
                EditedUtc = DateTime.SpecifyKind(document.EditedUtc, DateTimeKind.Utc),
                GameVersion = document.GameVersion,
                Target = document.TargetId,
                Summary = new CraftSummaryRecord
                {
                    PartCount = document.Summary.PartCount, Height = document.Summary.Height, MassWet = document.Summary.MassWet,
                    DeltaVVacuum = document.Summary.DeltaVVacuum,
                },
                RootIndex = design.RootInstanceId,
                NextIndex = design.NextInstanceId,
                NextSymmetryGroup = design.NextSymmetryGroup,
                LooseRoots = new List<int>(design.LooseRoots),
            };

            for (int i = 0; i < design.Parts.Count; i++)
            {
                DesignPart part = design.Parts[i];
                DesignAttachment a = part.Attachment;
                var tweakables = new CraftTweakablesRecord { ThrustLimit = part.Tweaks.ThrustLimit };
                for (int f = 0; f < part.Tweaks.Fills.Count; f++)
                {
                    tweakables.Fills.Add(new CraftFillRecord { Resource = part.Tweaks.Fills[f].Resource.Value, Fraction = part.Tweaks.Fills[f].Fraction });
                }

                record.Parts.Add(new CraftPartRecord
                {
                    Index = part.InstanceId,
                    PartDefinitionId = part.PartId,
                    DryMass = _parts.TryGet(part.PartId, out PartDefinition definition) ? definition.DryMass : 0,
                    ParentIndex = a.ParentInstanceId,
                    ParentNodeId = a.ParentNodeId,
                    OwnNodeId = a.OwnNodeId,
                    Radial = new CraftRadialRecord { AngleRad = a.RadialAngle, HeightM = a.RadialHeight },
                    RollSteps = a.RollSteps,
                    SymmetryGroup = part.SymmetryGroup,
                    Tweakables = tweakables,
                });
            }

            record.Staging.Auto = design.AutoStaging;
            record.Staging.AscentStageLimit = design.AscentStageLimit == VehicleBlueprint.AllStages ? CraftStagingRecord.NoLimit
                : design.AscentStageLimit == VehicleBlueprint.NoAscentStages ? CraftStagingRecord.NoAscentStages : design.AscentStageLimit;
            for (int s = 0; s < design.Stages.Count; s++)
            {
                DesignStage stage = design.Stages[s];
                record.Staging.Stages.Add(new CraftStageRecord
                {
                    PartIndices = new List<int>(stage.PartInstanceIds),
                    Conditions = new CraftConditionRecord { Kind = NameOf(stage.Condition.Kind), Body = stage.Condition.Body.IsNone ? string.Empty : stage.Condition.Body.Value },
                    Role = stage.Role,
                });
            }

            return JsonConvert.SerializeObject(record, Settings);
        }

        public CraftLoadResult Deserialize(string json)
        {
            int fileVersion = -1;
            try
            {
                JObject tree;
                using (var reader = new JsonTextReader(new StringReader(json ?? string.Empty)) { DateParseHandling = DateParseHandling.DateTime, DateTimeZoneHandling = DateTimeZoneHandling.Utc })
                {
                    tree = JObject.Load(reader);
                }

                if (!TryReadVersion(tree, out fileVersion))
                {
                    return CraftLoadResult.Failed(CraftLoadError.Unreadable);
                }

                if (fileVersion > FormatVersion)
                {
                    return CraftLoadResult.Failed(CraftLoadError.NewerFormat, fileVersion);
                }

                for (int version = fileVersion; version < FormatVersion; version++)
                {
                    if (!_migrations.TryGet(version, out ICraftMigration step))
                    {
                        return CraftLoadResult.Failed(CraftLoadError.Unreadable, fileVersion);
                    }

                    step.Migrate(tree);
                }

                CraftRecord record = tree.ToObject<CraftRecord>(JsonSerializer.Create(Settings));
                return Map(record, fileVersion);
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                // Any damage (bad JSON, a wrong type, a number out of range, a broken migration) makes the file unreadable,
                // never a crash: the library lists it as such and the others still load.
                return CraftLoadResult.Failed(CraftLoadError.Unreadable, fileVersion);
            }
        }

        /// <summary><c>format_version</c>: absent or null = 0; otherwise a JSON integer in int range, else unreadable.</summary>
        static bool TryReadVersion(JObject tree, out int version)
        {
            version = 0;
            JToken token = tree["format_version"];
            if (token == null || token.Type == JTokenType.Null)
            {
                return true;
            }

            if (token.Type != JTokenType.Integer || !(token is JValue value) || !(value.Value is long number) || number < 0 || number > int.MaxValue)
            {
                version = -1;
                return false;
            }

            version = (int)number;
            return true;
        }

        CraftLoadResult Map(CraftRecord record, int fileVersion)
        {
            var parts = new List<DesignPart>(record.Parts?.Count ?? 0);
            var missing = new List<MissingPartRecord>();
            var missingIndex = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            var missingMass = new Dictionary<string, double>(StringComparer.Ordinal);
            var repairs = new List<TweakableRepair>();
            foreach (CraftPartRecord part in record.Parts ?? new List<CraftPartRecord>())
            {
                if (part == null)
                {
                    continue;
                }

                CraftRadialRecord radial = part.Radial ?? new CraftRadialRecord();
                DesignAttachment attachment = part.ParentIndex >= 0
                    ? new DesignAttachment(part.ParentIndex, part.ParentNodeId, part.OwnNodeId, part.RollSteps, radial.AngleRad, radial.HeightM)
                    : DesignAttachment.None;
                var loaded = new DesignPart(part.Index, part.PartDefinitionId, attachment, Tweaks(part.Tweakables), part.SymmetryGroup);
                // Tweakables as written may be out of range (hand-edited, damaged): brought into range and reported.
                parts.Add(loaded.WithTweaks(_tweakables.Sanitise(loaded, repairs)));

                string id = part.PartDefinitionId ?? string.Empty;
                if (!_parts.TryGet(id, out _) || _missing.IsMissing(id))
                {
                    if (!missingIndex.TryGetValue(id, out List<int> instances))
                    {
                        missingIndex[id] = instances = new List<int>();
                        missingMass[id] = part.DryMass > 0 ? part.DryMass : 1.0;
                    }

                    instances.Add(part.Index);
                }
            }

            foreach (KeyValuePair<string, List<int>> entry in missingIndex)
            {
                missing.Add(new MissingPartRecord(entry.Key, entry.Value, missingMass[entry.Key]));
            }

            missing.Sort((a, b) => string.CompareOrdinal(a.PartId, b.PartId));

            var stages = new List<DesignStage>();
            CraftStagingRecord staging = record.Staging ?? new CraftStagingRecord();
            foreach (CraftStageRecord stage in staging.Stages ?? new List<CraftStageRecord>())
            {
                CraftConditionRecord condition = stage?.Conditions ?? new CraftConditionRecord();
                stages.Add(new DesignStage(new List<int>(stage?.PartIndices ?? new List<int>()),
                    new StageCondition(KindOf(condition.Kind), string.IsNullOrEmpty(condition.Body) ? BodyId.None : new BodyId(condition.Body)), stage?.Role));
            }

            var design = new VehicleDesign(record.Name, parts, record.RootIndex, stages, staging.Auto, record.NextIndex, record.NextSymmetryGroup,
                staging.AscentStageLimit == CraftStagingRecord.NoLimit ? VehicleBlueprint.AllStages
                : staging.AscentStageLimit < 0 ? VehicleBlueprint.NoAscentStages : staging.AscentStageLimit);
            CraftSummaryRecord summary = record.Summary ?? new CraftSummaryRecord();
            var document = new CraftDocument(record.CraftId, record.Description, record.CreatedUtc, record.EditedUtc, record.GameVersion, record.Target,
                new CraftSummary(summary.PartCount, summary.Height, summary.MassWet, summary.DeltaVVacuum), design);
            return new CraftLoadResult(document, missing, fileVersion, CraftLoadError.None, repairs);
        }

        static PartTweaks Tweaks(CraftTweakablesRecord record)
        {
            if (record == null)
            {
                return PartTweaks.Default;
            }

            var fills = new List<ResourceFill>();
            foreach (CraftFillRecord fill in record.Fills ?? new List<CraftFillRecord>())
            {
                if (fill?.Resource != null)
                {
                    fills.Add(new ResourceFill(new ResourceId(fill.Resource), fill.Fraction));
                }
            }

            return fills.Count == 0 && record.ThrustLimit.Equals(1.0) ? PartTweaks.Default : new PartTweaks(fills, record.ThrustLimit, false);
        }

        static string NameOf(StageConditionKind kind)
        {
            for (int i = 0; i < ConditionNames.Length; i++)
            {
                if (ConditionNames[i].Value == kind)
                {
                    return ConditionNames[i].Key;
                }
            }

            return ConditionNames[0].Key;
        }

        static StageConditionKind KindOf(string name)
        {
            for (int i = 0; i < ConditionNames.Length; i++)
            {
                if (string.Equals(ConditionNames[i].Key, name, StringComparison.Ordinal))
                {
                    return ConditionNames[i].Value;
                }
            }

            return StageConditionKind.Auto;
        }
    }
}
