using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The shipping LV-1, its parts and its ascent program, loaded from the assets and mapped exactly as the game maps them
    /// (<see cref="VehicleDefinitionMapper"/>, <see cref="FlightControlSettings.AscentProgram"/>). Unity only (*.Unity.cs:
    /// the plain-.NET fast loop cannot load assets).
    /// </summary>
    public static class ShippingLv1
    {
        const string Data = "Assets/_Project/ScriptableObjects/";

        public static PartCatalog Parts() => VehicleDefinitionMapper.ToCatalog(Load<PartLibraryAsset>(Data + "Parts/PartLibrary.asset"));

        public static VehicleBlueprint Blueprint() => VehicleDefinitionMapper.ToBlueprint(Load<VehicleBlueprintAsset>(Data + "Vehicles/LV1.asset"));

        /// <summary>The shipping flight-control settings (the ascent defaults and the kick's reference T/W).</summary>
        public static FlightControlSettings Settings() => Load<FlightControlSettings>(Data + "Config/FlightControlSettings.asset");

        /// <summary>LV-1's program as a stock flight flies it: its asset's own values over the flight-control defaults (<see cref="AscentProgramSource"/>).</summary>
        public static AscentParameters Program()
        {
            FlightControlSettings settings = Settings();
            return AscentProgramSource.Build(settings.AscentProgram, settings.AscentKickReferenceThrustToWeight,
                VehicleDefinitionMapper.ToAscentProgram(Load<VehicleBlueprintAsset>(Data + "Vehicles/LV1.asset").AscentProgram));
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, path);
            return asset;
        }
    }
}
