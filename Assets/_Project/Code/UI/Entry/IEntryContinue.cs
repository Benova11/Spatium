namespace Spatium.UI.Entry
{
    /// <summary>The save the entry screen's CONTINUE resumes (living-vehicle UX §11.3): read by scripted runs that press it.</summary>
    public interface IEntryContinue
    {
        /// <summary>The save CONTINUE resumes; null while the saves are being listed or when there is none.</summary>
        string ContinueSlot { get; }
    }
}
