namespace Spatium.Gameplay.Entry
{
    /// <summary>The entry look's pure collaborators and tunables as one dependency (rules §1): the plasma model, incandescence and the settings.</summary>
    public sealed class EntryLook
    {
        public EntryLook(PlasmaModel plasma, Incandescence incandescence, EntryEffectsSettings settings)
        {
            Plasma = plasma;
            Incandescence = incandescence;
            Settings = settings;
        }

        public PlasmaModel Plasma { get; }

        public Incandescence Incandescence { get; }

        public EntryEffectsSettings Settings { get; }
    }
}
