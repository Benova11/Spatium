namespace Spatium.Core.Assembly
{
    /// <summary>The one table of how much each systems check matters (UX living-vehicle §8.2; none blocks launch: the sandbox flies a short design).</summary>
    public static class SystemsCheckTable
    {
        public static CheckSeverity SeverityOf(SystemsCheckKind kind)
        {
            switch (kind)
            {
                case SystemsCheckKind.EnduranceMarginLow:
                case SystemsCheckKind.CrewedNoTransceiver:
                    return CheckSeverity.Advisory;
                default:
                    return CheckSeverity.Caution;
            }
        }
    }
}
