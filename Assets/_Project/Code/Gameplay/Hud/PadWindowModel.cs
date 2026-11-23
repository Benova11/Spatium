using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The pad's read model (UX return-and-entry §5.3; the UX gate's first 30 seconds): whether the active vehicle stands on the pad before
    /// launch, and Core's next launch window toward its target (<see cref="IPadLaunchWindow"/>, the one home) — the WINDOW row in place of
    /// the ORBIT dashes, the clock <c>PAD · T− 8d 10h 35m</c> and the pad hint read it.
    /// </summary>
    public interface IPadWindowModel
    {
        /// <summary>The active vehicle stands on the pad, not yet launched.</summary>
        bool OnPad { get; }

        /// <summary>On the pad with a body targeted and a window found.</summary>
        bool HasWindow { get; }

        /// <summary>The window (valid when <see cref="HasWindow"/>).</summary>
        LaunchWindow Window { get; }

        /// <summary>Seconds from now to the window's lift-off; NaN without one.</summary>
        double TimeToWindow { get; }

        /// <summary>The target body's display name; empty without one.</summary>
        string TargetName { get; }
    }

    /// <inheritdoc cref="IPadWindowModel"/>
    /// <remarks>Read on demand (no frame state): Core's window is cached per vehicle and target.</remarks>
    public sealed class PadWindowModel : IPadWindowModel
    {
        readonly IUniverseReader _universe;
        readonly IPadLaunchWindow _window;
        readonly IBodyPresentationCatalog _bodies;

        public PadWindowModel(IUniverseReader universe, IPadLaunchWindow window, IBodyPresentationCatalog bodies)
        {
            _universe = universe;
            _window = window;
            _bodies = bodies;
        }

        public bool OnPad => _universe.TryGetActiveVehicle(out IVehicleReader vehicle) && vehicle.Situation == Situation.Prelaunch;

        public bool HasWindow => _window.TryGet(_universe.ActiveVehicleId, out _);

        public LaunchWindow Window => _window.TryGet(_universe.ActiveVehicleId, out LaunchWindow window) ? window : default;

        public double TimeToWindow => _window.TryGet(_universe.ActiveVehicleId, out LaunchWindow window) ? window.LaunchTime - _universe.Time : double.NaN;

        public string TargetName => _window.TryGet(_universe.ActiveVehicleId, out LaunchWindow window)
            ? _bodies.Get(window.Target).DisplayName
            : string.Empty;
    }
}
