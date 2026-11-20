namespace Spatium.Gameplay.Assembly
{
    /// <summary>The snap's verdict for one pointer position: indices into the candidate list, −1 for none.</summary>
    public readonly struct SnapChoice
    {
        public SnapChoice(int snapped, int incompatible)
        {
            Snapped = snapped;
            Incompatible = incompatible;
        }

        /// <summary>The nearest compatible node within the radius: the ghost snaps to it.</summary>
        public int Snapped { get; }

        /// <summary>
        /// When nothing compatible is in reach: the nearest incompatible node within the radius, so the ghost can say why it
        /// does not snap (UX §4.1 step 3).
        /// </summary>
        public int Incompatible { get; }
    }
}
