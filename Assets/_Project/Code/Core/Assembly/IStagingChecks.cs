using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>The seven staging checks (UX §6.3) over a design's stage list and part tree (connected parts only).</summary>
    public interface IStagingChecks
    {
        /// <summary>Every staging issue of <paramref name="design"/>, in <see cref="StagingCheckId"/> order then stage order.</summary>
        IReadOnlyList<StagingIssue> Check(VehicleDesign design);
    }
}
