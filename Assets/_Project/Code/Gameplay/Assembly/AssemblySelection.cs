namespace Spatium.Gameplay.Assembly
{
    /// <inheritdoc cref="IAssemblySelectionControl"/>
    public sealed class AssemblySelection : IAssemblySelectionControl
    {
        public int Hovered { get; private set; } = -1;

        public int Selected { get; private set; } = -1;

        public int Lifted { get; private set; } = -1;

        public int Revision { get; private set; }

        public void SetHovered(int instanceId)
        {
            if (Hovered != instanceId)
            {
                Hovered = instanceId;
                Revision++;
            }
        }

        public void SetSelected(int instanceId)
        {
            if (Selected != instanceId)
            {
                Selected = instanceId;
                Revision++;
            }
        }

        public void SetLifted(int instanceId)
        {
            if (Lifted != instanceId)
            {
                Lifted = instanceId;
                Revision++;
            }
        }
    }
}
