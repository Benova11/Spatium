using System;
using System.Collections.Generic;
using Spatium.Core.Assembly;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// The outcome of reading a craft: the document (null on error), the parts that became placeholders, the tweakables that
    /// were out of range and were replaced, and the format version the file was written in (migrated to the current one when
    /// older).
    /// </summary>
    public sealed class CraftLoadResult
    {
        public CraftLoadResult(CraftDocument document, IReadOnlyList<MissingPartRecord> missingParts, int fileFormatVersion, CraftLoadError error,
            IReadOnlyList<TweakableRepair> repairs = null)
        {
            Document = document;
            MissingParts = missingParts ?? Array.Empty<MissingPartRecord>();
            FileFormatVersion = fileFormatVersion;
            Error = error;
            Repairs = repairs ?? Array.Empty<TweakableRepair>();
        }

        public static CraftLoadResult Failed(CraftLoadError error, int fileFormatVersion = -1) => new CraftLoadResult(null, null, fileFormatVersion, error);

        public CraftDocument Document { get; }
        public IReadOnlyList<MissingPartRecord> MissingParts { get; }
        /// <summary>Tweakables the file held out of range (fills outside 0..1, a thrust limit outside its range, NaN) and what is used instead.</summary>
        public IReadOnlyList<TweakableRepair> Repairs { get; }
        /// <summary>The <c>format_version</c> found in the file (−1 when unreadable).</summary>
        public int FileFormatVersion { get; }
        public CraftLoadError Error { get; }
        public bool Succeeded => Error == CraftLoadError.None && Document != null;
    }
}
