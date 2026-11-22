using System;
using System.Collections.Generic;
using Spatium.Gameplay.Vehicles;
using Object = UnityEngine.Object;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>Creates a cockpit interior once per part kind and keeps it (rules §7: one instance, reused across vehicles and modes).</summary>
    public interface ICockpitInteriorFactory
    {
        CockpitInteriorView Get(string partId, CockpitInteriorView prefab);
    }

    /// <inheritdoc cref="ICockpitInteriorFactory"/>
    public sealed class CockpitInteriorFactory : ICockpitInteriorFactory, IDisposable
    {
        readonly VehicleRoot _root;
        readonly Dictionary<string, CockpitInteriorView> _instances = new Dictionary<string, CockpitInteriorView>();

        public CockpitInteriorFactory(VehicleRoot root)
        {
            _root = root;
        }

        public CockpitInteriorView Get(string partId, CockpitInteriorView prefab)
        {
            if (!_instances.TryGetValue(partId, out CockpitInteriorView view) || view == null)
            {
                view = Object.Instantiate(prefab, _root.transform);
                view.name = prefab.name;
                view.SetVisible(false);
                _instances[partId] = view;
            }

            return view;
        }

        /// <summary>The interiors live under the session's vehicle root or a part view, and go with the scene; only the table is cleared.</summary>
        public void Dispose()
        {
            _instances.Clear();
        }
    }
}
