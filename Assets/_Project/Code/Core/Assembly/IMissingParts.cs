namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Part ids a loaded design names but the catalog no longer has. They load as grey placeholders (no modules, no nodes,
    /// their recorded dry mass) so nothing crashes; the checklist blocks launch until they are replaced or deleted.
    /// </summary>
    public interface IMissingParts
    {
        /// <summary>True if <paramref name="partId"/> is a placeholder for a part that no longer exists.</summary>
        bool IsMissing(string partId);

        /// <summary>Registers <paramref name="partId"/> as missing, drawn as a placeholder of <paramref name="dryMass"/> kg.</summary>
        void Register(string partId, double dryMass);
    }
}
