namespace Spatium.Meta.Crafts
{
    /// <summary>The outcome of a library write: the saved entry, or why it was refused.</summary>
    public readonly struct CraftSaveResult
    {
        public CraftSaveResult(CraftEntry entry, CraftLoadError error)
        {
            Entry = entry;
            Error = error;
        }

        public static CraftSaveResult Failed(CraftLoadError error) => new CraftSaveResult(null, error);

        public CraftEntry Entry { get; }
        public CraftLoadError Error { get; }
        public bool Succeeded => Error == CraftLoadError.None;
    }
}
