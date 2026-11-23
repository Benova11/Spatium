using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// The session's one exhaust column view (rules §7: one instance, reused), made from the loaded prefab at start-up by
    /// <see cref="WarmVehicleViewsCommand"/> so no frame of flight instantiates it.
    /// </summary>
    public interface IExhaustColumnViews
    {
        /// <summary>Makes the column view now (start-up); once only.</summary>
        void Warm();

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

        public void Warm()
        {
            if (_column == null)
            {
                _column = Object.Instantiate(_effects.ExhaustColumn, _root.transform);
                _column.name = "Exhaust column";
                _column.SetVisible(false);
            }
        }

        /// <summary>The column view; it lives under the session's vehicle root and goes with the scene (made at start-up: <see cref="Warm"/>).</summary>
        public ExhaustColumnView Column
        {
            get
            {
                Warm();
                return _column;
            }
        }
    }
}
