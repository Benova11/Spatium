using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The shipping LV-9 and its ascent program, loaded from the assets and mapped exactly as the game maps them
    /// (<see cref="VehicleDefinitionMapper"/>; the program is the vehicle asset's own over the flight-control defaults, as
    /// <see cref="AscentProgramSource"/> assembles it for a stock flight). Unity only.
    /// </summary>
    public static class ShippingLv9
    {
        const string Data = "Assets/_Project/ScriptableObjects/";

        public static VehicleBlueprintAsset Asset() => Load<VehicleBlueprintAsset>(Data + "Vehicles/LV9.asset");

        public static VehicleBlueprint Blueprint() => VehicleDefinitionMapper.ToBlueprint(Asset());

        public static AscentParameters Program()
        {
            FlightControlSettings settings = Load<FlightControlSettings>(Data + "Config/FlightControlSettings.asset");
            return AscentProgramSource.Build(settings.AscentProgram, settings.AscentKickReferenceThrustToWeight,
                VehicleDefinitionMapper.ToAscentProgram(Asset().AscentProgram));
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, path);
            return asset;
        }
    }
}
