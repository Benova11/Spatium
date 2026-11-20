using System.Collections.Generic;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The flow's content: the stock vehicle library (LV-1 now; the lunar mission vehicle joins when it exists) and its link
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
            library.EditorAuthor(new List<StockVehicleLibraryAsset.Entry>
            {
                new StockVehicleLibraryAsset.Entry { id = "lv1", displayName = lv1.VehicleName, blueprint = lv1 },
            });
            EditorUtility.SetDirty(library);
            ContentUtil.Write(config, ("_stockVehicles", library));
            AssetDatabase.SaveAssets();
            Debug.Log("[FlowContentBuilder] Stock vehicles ready.");
        }
    }
}
