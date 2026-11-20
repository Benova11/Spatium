using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>A vehicle's root in the scene: a pose and its part views. Passive.</summary>
    public sealed class VehicleView : MonoBehaviour
    {
        readonly List<PartView> _parts = new List<PartView>();

        public IReadOnlyList<PartView> Parts => _parts;

        public void SetPose(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
        }

        public void Add(PartView part)
        {
            part.transform.SetParent(transform, false);
            _parts.Add(part);
        }

        public void ClearParts()
        {
            _parts.Clear();
        }
    }
}
