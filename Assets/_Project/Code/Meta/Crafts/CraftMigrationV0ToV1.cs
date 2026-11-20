using Newtonsoft.Json.Linq;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// Version 0 → 1. Version 0 (no <c>format_version</c>) was the pre-release sketch format:
    /// <c>{ "name", "parts": [ { "id", "part", "parent", "node", "parent_node", "roll_deg" } ], "stages": [[ids]],
    /// "auto_staging" }</c> — no tweakables, symmetry, conditions or timestamps. Ids become indices, the roll in degrees
    /// becomes roll steps of 15°, the root is the part without a parent, stages keep the auto condition.
    /// </summary>
    public sealed class CraftMigrationV0ToV1 : ICraftMigration
    {
        const double RollStepDegrees = 15.0;

        public int FromVersion => 0;

        public void Migrate(JObject record)
        {
            var parts = new JArray();
            int root = -1, next = 0;
            if (record["parts"] is JArray old)
            {
                foreach (JToken token in old)
                {
                    if (!(token is JObject part))
                    {
                        continue;
                    }

                    int index = part.Value<int?>("id") ?? 0;
                    int parent = part.Value<int?>("parent") ?? -1;
                    if (parent < 0 && root < 0)
                    {
                        root = index;
                    }

                    next = System.Math.Max(next, index + 1);
                    parts.Add(new JObject
                    {
                        ["index"] = index,
                        ["part_def_id"] = part.Value<string>("part"),
                        ["parent_index"] = parent,
                        ["parent_node_id"] = part.Value<string>("parent_node"),
                        ["own_node_id"] = part.Value<string>("node"),
                        ["roll_steps"] = (int)System.Math.Round((part.Value<double?>("roll_deg") ?? 0) / RollStepDegrees),
                    });
                }
            }

            var stages = new JArray();
            if (record["stages"] is JArray oldStages)
            {
                foreach (JToken stage in oldStages)
                {
                    stages.Add(new JObject { ["part_indices"] = stage is JArray ids ? ids : new JArray() });
                }
            }

            bool auto = record.Value<bool?>("auto_staging") ?? true;
            record.Remove("parts");
            record.Remove("stages");
            record.Remove("auto_staging");
            record["parts"] = parts;
            record["root_index"] = root;
            record["next_index"] = next;
            record["staging"] = new JObject { ["auto"] = auto, ["stages"] = stages };
            record["format_version"] = FromVersion + 1;
        }
    }
}
