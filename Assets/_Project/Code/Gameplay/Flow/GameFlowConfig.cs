using Spatium.Gameplay.Vehicles.Data;
using UnityEngine;

namespace Spatium.Gameplay.Flow
{
    /// <summary>What the app flow loads and offers: scene addresses and the stock vehicles. Config only — no runtime state (rules Sec.9).</summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Game Flow", fileName = "GameFlowConfig")]
    public sealed class GameFlowConfig : ScriptableObject
    {
        [Tooltip("Addressable address of the sandbox scene.")]
        [SerializeField] string _sandboxSceneAddress = "Scenes/Sandbox";

        [Tooltip("Addressable address of the entry screen's scene.")]
        [SerializeField] string _entrySceneAddress = "Scenes/Entry";

        [Tooltip("Addressable address of the assembly hall's scene.")]
        [SerializeField] string _assemblySceneAddress = "Scenes/Assembly";

        [Tooltip("The stock vehicles: flown from the entry screen, opened as copies in the hall. The first is the default.")]
        [SerializeField] StockVehicleLibraryAsset _stockVehicles;

        [Tooltip("The name a new design gets.")]
        [SerializeField] string _newDesignName = "Untitled vehicle";

        [Tooltip("Appended to a stock vehicle's name when it is opened as a copy.")]
        [SerializeField] string _copySuffix = " copy";

        public string SandboxSceneAddress => _sandboxSceneAddress;
        public string EntrySceneAddress => _entrySceneAddress;
        public string AssemblySceneAddress => _assemblySceneAddress;
        public StockVehicleLibraryAsset StockVehicles => _stockVehicles;
        public string NewDesignName => _newDesignName;
        public string CopySuffix => _copySuffix;
    }
}
