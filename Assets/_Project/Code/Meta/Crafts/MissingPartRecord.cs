using System;
using System.Collections.Generic;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// A part id a loaded craft names that the catalog does not have: the design keeps it as a placeholder; the caller
    /// registers it with <c>IMissingParts</c> so it draws grey with its recorded mass and blocks launch.
    /// </summary>
    public sealed class MissingPartRecord
    {
        public MissingPartRecord(string partId, IReadOnlyList<int> instanceIds, double recordedDryMass)
        {
            PartId = partId;
            InstanceIds = instanceIds ?? Array.Empty<int>();
            RecordedDryMass = recordedDryMass;
        }

        public string PartId { get; }
        /// <summary>The design's instances of it.</summary>
        public IReadOnlyList<int> InstanceIds { get; }
        /// <summary>Its dry mass as written in the file, kg (1 kg when the file has none).</summary>
        public double RecordedDryMass { get; }
    }
}
