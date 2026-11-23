using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// The launch facility's root in the scene (local axes: X east, Y up, Z north). Passive. Its pieces are attached at session start;
    /// the ones with something to set (the pads' floodlights, the deluge's cloud) are handed to it then.
    /// </summary>
    public sealed class LaunchSiteView : MonoBehaviour
    {
        readonly List<FloodlightsView> _floodlights = new List<FloodlightsView>();
        readonly List<SiteLampsView> _lamps = new List<SiteLampsView>();

        /// <summary>The deluge's steam cloud on the pad (none until the session's start has attached one).</summary>
        public LaunchCloudView Cloud { get; private set; }

        public void SetPose(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>Parents a facility piece to the site at <paramref name="localPosition"/> (pad-frame axes).</summary>
        public void Attach(Transform piece, Vector3 localPosition)
        {
            piece.SetParent(transform, false);
            piece.localPosition = localPosition;
        }

        public void AddFloodlights(FloodlightsView floodlights)
        {
            _floodlights.Add(floodlights);
        }

        /// <summary>The site's vegetation (none until the session's start has attached it).</summary>
        public SiteVegetationView Vegetation { get; private set; }

        public void SetVegetation(SiteVegetationView vegetation)
        {
            Vegetation = vegetation;
        }

        public void AddLamps(SiteLampsView lamps)
        {
            _lamps.Add(lamps);
        }

        public void SetCloud(LaunchCloudView cloud)
        {
            Cloud = cloud;
        }

        /// <summary>Every floodlight and night lamp on the site at <paramref name="level"/> (0 off … 1 full).</summary>
        public void SetFloodlights(float level)
        {
            for (int i = 0; i < _floodlights.Count; i++)
            {
                _floodlights[i].SetLevel(level);
            }

            for (int i = 0; i < _lamps.Count; i++)
            {
                _lamps[i].SetLevel(level);
            }
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible)
            {
                gameObject.SetActive(visible);
            }
        }
    }
}
