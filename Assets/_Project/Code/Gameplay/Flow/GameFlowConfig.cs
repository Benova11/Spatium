using Spatium.Gameplay.Vehicles.Data;
using UnityEngine;

namespace Spatium.Gameplay.Flow
{
    /// <summary>
    /// What the app flow loads and offers: scene addresses and the stock vehicles. Config only — no runtime state (rules Sec.9).
    /// Vehicle names (a new design's, a copy's) are Core's <c>DesignNames</c>, not configured here.
    /// </summary>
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

        public string SandboxSceneAddress => _sandboxSceneAddress;
        public string EntrySceneAddress => _entrySceneAddress;
        public string AssemblySceneAddress => _assemblySceneAddress;
        public StockVehicleLibraryAsset StockVehicles => _stockVehicles;
    }
}
