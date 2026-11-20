using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>A vehicle's root in the scene: a pose and its part views. Passive.</summary>
    public sealed class VehicleView : MonoBehaviour
    {
        readonly List<PartView> _parts = new List<PartView>();

        public IReadOnlyList<PartView> Parts => _parts;

        /// <summary>The vehicle's exhaust smoke; a sibling in the scene, not a child, so it stays behind.</summary>
        public ExhaustTrailView Trail { get; private set; }

        public void SetTrail(ExhaustTrailView trail)
        {
            Trail = trail;
        }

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
