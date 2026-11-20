using Newtonsoft.Json.Linq;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// Version 1 → 2: the staging record gains the payload marker <c>ascent_stage_limit</c> (the last stage a flight program
    /// may fire; −1 = every stage). A version-1 craft predates the marker, so it gets "no limit".
    /// </summary>
    public sealed class CraftMigrationV1ToV2 : ICraftMigration
    {
        public int FromVersion => 1;

        public void Migrate(JObject record)
        {
            if (record["staging"] is JObject staging)
            {
                staging["ascent_stage_limit"] = CraftStagingRecord.NoLimit;
            }

            record["format_version"] = FromVersion + 1;
        }
    }
}
