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

        /// <summary>The dust its engines blow off the ground; a sibling in the scene, like the smoke.</summary>
        public SurfaceDustView Dust { get; private set; }

        public void SetDust(SurfaceDustView dust)
        {
            Dust = dust;
        }

        /// <summary>The vehicle's entry plasma (shock layer, wake, sparks, its light); a sibling in the scene.</summary>
        public Spatium.Gameplay.Entry.EntryEffectsView Entry { get; private set; }

        public void SetEntry(Spatium.Gameplay.Entry.EntryEffectsView entry)
        {
            Entry = entry;
        }

        /// <summary>The vehicle's splash on water (column, spray, foam); a sibling in the scene.</summary>
        public Spatium.Gameplay.Sea.SplashView Splash { get; private set; }

        public void SetSplash(Spatium.Gameplay.Sea.SplashView splash)
        {
            Splash = splash;
        }

        /// <summary>Where the vehicle is drawn this frame (scene).</summary>
        public Vector3 Position => transform.position;

        public void SetPose(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>
        /// Moves the posed vehicle by a presentation-only offset (scene) and tilts it about its pose by <paramref name="tilt"/> (scene):
        /// a floating capsule riding the swell. Call after <see cref="SetPose"/> in the same frame.
        /// </summary>
        public void Float(Vector3 offset, Quaternion tilt)
        {
            transform.SetPositionAndRotation(transform.position + offset, tilt * transform.rotation);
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
