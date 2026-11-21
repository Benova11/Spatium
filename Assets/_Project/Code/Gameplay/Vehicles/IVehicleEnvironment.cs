using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Gameplay.Space;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// What vehicle views need to know about their surroundings: how far local space reaches, how much air there is (for
    /// smoke), how open the engine plumes burn in it, and how far body-fixed content moved against the scene origin this
    /// frame. One dependency for the vehicles presenter.
    /// </summary>
    public interface IVehicleEnvironment
    {
        /// <summary>The scene origin's moves relative to the rotating body (smoke follows them).</summary>
        IOriginShift OriginShift { get; }

        /// <summary>Beyond this distance from the origin a vehicle is not drawn in local space, m.</summary>
        double LocalRange { get; }

        /// <summary>Air density over sea-level density, 0..1 (<see cref="IAirFractionSource.AirFraction"/>).</summary>
        float AirFraction(BodyId body, double radius);

        /// <summary>
        /// How far the exhaust plumes have opened with the falling ambient pressure, 0..1: 0 at sea-level pressure (narrow,
        /// long, bright), 1 once the pressure is <see cref="ScenePresentationSettings.PlumeOpenPressureDecades"/> decades below
        /// it (a broad, faint vacuum plume), logarithmic between — a plume's width follows the exit-to-ambient pressure ratio.
        /// </summary>
        float PlumeExpansion(BodyId body, double radius);

        /// <summary>
        /// Where an exhaust from <paramref name="nozzle"/> (BCI, m) meets loose ground: the ground point under it (BCI), the ground's
        /// up there (BCI unit) and how strongly it blows dust (0–1: full on the ground, none from
        /// <see cref="ScenePresentationSettings.DustOnsetHeight"/> up). False where nothing is blown — a body with air (its pads are
        /// built) or without height data. Also the body's gravity there and how sunlit the grains are.
        /// </summary>
        bool TryGetDustGround(BodyId body, Vector3d nozzle, double time, out DustGround dust);
    }
}
