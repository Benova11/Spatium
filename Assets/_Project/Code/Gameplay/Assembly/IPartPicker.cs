using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>Which placed part a ray hits first (the hall's pointer picking; the hall is not the simulation).</summary>
    public interface IPartPicker
    {
        /// <summary>The instance id of the nearest part whose bounding cylinder <paramref name="ray"/> hits; false when none.</summary>
        bool TryPick(Ray ray, out int instanceId);
    }
}
