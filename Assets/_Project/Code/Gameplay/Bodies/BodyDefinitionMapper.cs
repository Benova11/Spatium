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

        static AtmosphereDefinition ToAtmosphere(CelestialBodyAsset asset)
        {
            CelestialBodyAsset.AtmosphereProfile air = asset.Atmosphere;
            if (air == null || air.Layers.Count == 0)
            {
                throw new System.InvalidOperationException(
                    $"Body '{asset.Id}' has an atmosphere height but no atmosphere profile. Run Spatium/Content/Build universe.");
            }

            var layers = new AtmosphereLayer[air.Layers.Count];
            for (int i = 0; i < layers.Length; i++)
            {
                CelestialBodyAsset.Layer layer = air.Layers[i];
                layers[i] = new AtmosphereLayer(layer.BaseGeopotentialAltitude, layer.BaseTemperature, layer.LapseRate);
            }

            var tail = new AtmosphereTailNode[air.Tail.Count];
            for (int i = 0; i < tail.Length; i++)
            {
                CelestialBodyAsset.TailNode node = air.Tail[i];
                tail[i] = new AtmosphereTailNode(node.Altitude, node.Temperature, node.Pressure, node.Density);
            }

            EntryFootprint footprint = air.EntryNominalRange > 0
                ? new EntryFootprint(air.EntryNominalRange, air.EntryShortRange, air.EntryLongRange, air.EntryDuration)
                : null;
            EntryCorridor entry = air.EntryInterfaceAltitude > 0
                ? new EntryCorridor(air.EntryInterfaceAltitude, air.CorridorSteepDegrees * MathD.DegreesToRadians, air.CorridorShallowDegrees * MathD.DegreesToRadians,
                    footprint, air.CorridorTargetDegrees * MathD.DegreesToRadians)
                : EntryCorridor.None;
            return new AtmosphereDefinition(asset.AtmosphereHeight, air.SeaLevelPressure, air.GasConstant, air.HeatCapacityRatio,
                air.ReferenceGravity, air.GeopotentialRadius, layers, air.LayeredTop, tail, entry, air.StagnationHeatingConstant);
        }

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

            AtmosphereDefinition atmosphere = asset.AtmosphereHeight > 0 ? ToAtmosphere(asset) : AtmosphereDefinition.None;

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
                atmosphere).WithGroundStations(ToStations(asset));
        }

        /// <summary>The body's ground stations (M6 brief §3), degrees to radians.</summary>
        static GroundStationDefinition[] ToStations(CelestialBodyAsset asset)
        {
            const double deg = MathD.DegreesToRadians;
            var stations = new GroundStationDefinition[asset.GroundStations.Count];
            for (int i = 0; i < stations.Length; i++)
            {
                CelestialBodyAsset.GroundStationData s = asset.GroundStations[i];
                stations[i] = new GroundStationDefinition(s.name, s.latitudeDegrees * deg, s.longitudeDegrees * deg, s.altitude, s.apertureDiameter,
                    s.apertureEfficiency, s.elevationMaskDegrees * deg);
            }

            return stations;
        }
    }
}
