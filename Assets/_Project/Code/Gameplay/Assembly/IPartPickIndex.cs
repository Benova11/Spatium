using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>Maps a pick collider back to the placed part it belongs to (no component lookups in the pointer path).</summary>
    public interface IPartPickIndex
    {
        /// <summary>The live part view whose pick collider is <paramref name="collider"/>.</summary>
        bool TryGetPart(EntityId collider, out AssemblyPartView view);
    }
}
