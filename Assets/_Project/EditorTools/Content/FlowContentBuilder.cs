using System.Collections.Generic;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The flow's content: the stock vehicle library (LV-1, the default, and LV-9 with the lunar stack) and its link
    /// from the game-flow config. Re-asserted on every run: the library is generated.
    /// </summary>
    public static class FlowContentBuilder
    {
        public const string StockVehiclesPath = "Assets/_Project/ScriptableObjects/Vehicles/StockVehicles.asset";

        public static void Build(GameFlowConfig config)
        {
            StockVehicleLibraryAsset library = ContentUtil.LoadOrCreate<StockVehicleLibraryAsset>(StockVehiclesPath, out _);
            var lv1 = AssetDatabase.LoadAssetAtPath<VehicleBlueprintAsset>(VehicleContentBuilder.LaunchVehiclePath)
                ?? throw new System.InvalidOperationException($"{VehicleContentBuilder.LaunchVehiclePath} is missing; build the vehicle content first.");
            var lv9 = AssetDatabase.LoadAssetAtPath<VehicleBlueprintAsset>(Lv9ContentBuilder.VehiclePath)
                ?? throw new System.InvalidOperationException($"{Lv9ContentBuilder.VehiclePath} is missing; build the vehicle content first.");
            library.EditorAuthor(new List<StockVehicleLibraryAsset.Entry>
            {
                new StockVehicleLibraryAsset.Entry { id = "lv1", displayName = lv1.VehicleName, blueprint = lv1 },
                new StockVehicleLibraryAsset.Entry { id = "lv9", displayName = lv9.VehicleName, blueprint = lv9 },
            });
            EditorUtility.SetDirty(library);
            ContentUtil.Write(config, ("_stockVehicles", library));
            AssetDatabase.SaveAssets();
            Debug.Log("[FlowContentBuilder] Stock vehicles ready.");
        }
    }
}
