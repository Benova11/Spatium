namespace Spatium.UI.Assembly
{
    /// <summary>Which file operation <see cref="ICraftFileSession.LastError"/> reports on (the top bar words a finished save, not an open).</summary>
    public enum CraftFileOperation
    {
        None = 0,
        New = 1,
        Open = 2,
        Save = 3,
        Delete = 4,
        Rename = 5,
    }
}
