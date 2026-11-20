namespace Spatium.Core.Assembly
{
    /// <summary>How much a check matters (UX §9). Blockers disable Launch; cautions are confirmed once; advisories inform.</summary>
    public enum CheckSeverity
    {
        Advisory = 0,
        Caution = 1,
        Blocker = 2,
    }
}
