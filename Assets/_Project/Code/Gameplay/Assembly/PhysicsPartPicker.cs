using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// <see cref="IPartPicker"/> over PhysX raycasts against the parts' pick colliders (the hall's own geometry has no
    /// colliders). Collider transforms are synced only after the layout changed. Non-allocating.
    /// </summary>
    public sealed class PhysicsPartPicker : IPartPicker
    {
        readonly IPartPickIndex _index;
        readonly IDesignLayout _layout;
        readonly AssemblyInteractionSettings _settings;
        readonly RaycastHit[] _hits = new RaycastHit[16];
        int _syncedRevision = -1;

        public PhysicsPartPicker(IPartPickIndex index, IDesignLayout layout, AssemblyInteractionSettings settings)
        {
            _index = index;
            _layout = layout;
            _settings = settings;
        }

        public bool TryPick(Ray ray, out int instanceId)
        {
            if (_layout.Revision != _syncedRevision)
            {
                _syncedRevision = _layout.Revision;
                Physics.SyncTransforms();
            }

            int count = Physics.RaycastNonAlloc(ray, _hits, _settings.PickDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            instanceId = -1;
            for (int i = 0; i < count; i++)
            {
                // Hidden (lifted) parts are inactive: their colliders are out of the scene's physics.
                if (_hits[i].distance < nearest && _index.TryGetPart(_hits[i].colliderInstanceID, out AssemblyPartView view) && view.InstanceId >= 0)
                {
                    nearest = _hits[i].distance;
                    instanceId = view.InstanceId;
                }
            }

            return instanceId >= 0;
        }
    }
}
