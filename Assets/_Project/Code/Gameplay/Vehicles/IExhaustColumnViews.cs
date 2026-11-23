using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>The session's one exhaust column view (made on first use from the loaded prefab, rules §7: one instance, reused).</summary>
    public interface IExhaustColumnViews
    {
        ExhaustColumnView Column { get; }
    }

    /// <inheritdoc cref="IExhaustColumnViews"/>
    public sealed class ExhaustColumnViews : IExhaustColumnViews
    {
        readonly IEffectVisualLibrary _effects;
        readonly VehicleRoot _root;
        ExhaustColumnView _column;

        public ExhaustColumnViews(IEffectVisualLibrary effects, VehicleRoot root)
        {
            _effects = effects;
            _root = root;
        }

        /// <summary>The column view; it lives under the session's vehicle root and goes with the scene.</summary>
        public ExhaustColumnView Column
        {
            get
            {
                if (_column == null)
                {
                    _column = Object.Instantiate(_effects.ExhaustColumn, _root.transform);
                    _column.name = "Exhaust column";
                    _column.SetVisible(false);
                }

                return _column;
            }
        }
    }
}
