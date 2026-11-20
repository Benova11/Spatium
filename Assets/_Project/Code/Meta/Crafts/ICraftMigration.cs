using Newtonsoft.Json.Linq;

namespace Spatium.Meta.Crafts
{
    /// <summary>One step of the craft format's migration table: rewrites a record of <see cref="FromVersion"/> into the next version.</summary>
    public interface ICraftMigration
    {
        /// <summary>The format version this step reads (it writes <c>FromVersion + 1</c>).</summary>
        int FromVersion { get; }

        /// <summary>Rewrites <paramref name="record"/> in place and sets its <c>format_version</c> to the next version.</summary>
        void Migrate(JObject record);
    }
}
