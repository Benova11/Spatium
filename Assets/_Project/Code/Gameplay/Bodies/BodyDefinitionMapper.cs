using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Gameplay.Bodies
{
    /// <summary>The one place body assets become Core definitions (rules §9: Core never sees a ScriptableObject).</summary>
    public static class BodyDefinitionMapper
    {
        public static BodyCatalog ToCatalog(UniverseAsset universe)
        {
            var definitions = new List<CelestialBodyDefinition>(universe.Bodies.Count);
            for (int i = 0; i < universe.Bodies.Count; i++)
            {
                definitions.Add(ToDefinition(universe.Bodies[i]));
            }

            return new BodyCatalog(definitions);
        }

        public static LaunchSite ToLaunchSite(UniverseAsset universe)
        {
            return new LaunchSite("launch_site", "Launch site", IdOf(universe.LaunchBody), new GeodeticCoordinate(
                universe.LaunchLatitudeDegrees * MathD.DegreesToRadians,
                universe.LaunchLongitudeDegrees * MathD.DegreesToRadians,
                universe.LaunchAltitude));
        }

        public static BodyId IdOf(CelestialBodyAsset asset) => asset == null ? BodyId.None : new BodyId(asset.Id);

        static CelestialBodyDefinition ToDefinition(CelestialBodyAsset asset)
        {
            const double deg = MathD.DegreesToRadians;
            var orbit = new OrbitalElements(
                asset.SemiMajorAxis,
                asset.Eccentricity,
                asset.InclinationDegrees * deg,
                asset.LongitudeOfAscendingNodeDegrees * deg,
                asset.ArgumentOfPeriapsisDegrees * deg,
                asset.MeanAnomalyAtEpochDegrees * deg,
                asset.ElementsEpoch);

            AtmosphereDefinition atmosphere = asset.AtmosphereHeight > 0
                ? new AtmosphereDefinition(asset.AtmosphereHeight)
                : AtmosphereDefinition.None;

            return new CelestialBodyDefinition(
                new BodyId(asset.Id),
                asset.DisplayName,
                IdOf(asset.Parent),
                asset.GravitationalParameter,
                asset.Radius,
                asset.SiderealRotationPeriod,
                asset.RotationAngleAtEpochDegrees * deg,
                new Vector3d(asset.PoleX, asset.PoleY, asset.PoleZ).Normalized,
                orbit,
                atmosphere);
        }
    }
}
