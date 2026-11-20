using System;
using Spatium.Core.Assembly;

namespace Spatium.Gameplay.Flow
{
    /// <inheritdoc cref="IDesignWorkspace"/>
    public sealed class DesignWorkspace : IDesignWorkspace
    {
        public bool HasLastEdited => LastEdited != null;

        public VehicleDesign LastEdited { get; private set; }

        public void Remember(VehicleDesign design)
        {
            LastEdited = design ?? throw new ArgumentNullException(nameof(design));
        }
    }
}
