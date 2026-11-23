using Spatium.Gameplay.Vehicles;
using UnityEngine;

namespace Spatium.Gameplay.Sea
{
    /// <summary>The session's one ocean surface view (made on first use from the loaded prefab, rules §7: one instance, reused).</summary>
    public interface ISeaViews
    {
        OceanSurfaceView Ocean { get; }
    }

    /// <inheritdoc cref="ISeaViews"/>
    public sealed class SeaViews : ISeaViews
    {
        readonly IEffectVisualLibrary _effects;
        readonly VehicleRoot _root;
        OceanSurfaceView _ocean;

        public SeaViews(IEffectVisualLibrary effects, VehicleRoot root)
        {
            _effects = effects;
            _root = root;
        }

        /// <summary>The ocean view; it lives under the session's vehicle root and goes with the scene.</summary>
        public OceanSurfaceView Ocean
        {
            get
            {
                if (_ocean == null)
                {
                    _ocean = Object.Instantiate(_effects.Ocean, _root.transform);
                    _ocean.name = "Ocean";
                    _ocean.SetVisible(false);
                }

                return _ocean;
            }
        }
    }
}
