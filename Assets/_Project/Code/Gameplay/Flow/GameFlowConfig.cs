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

        [Tooltip("Addressable address of the company game's scene (the Board).")]
        [SerializeField] string _companySceneAddress = "Scenes/Company";

        [Tooltip("Addressable address of the launch scene a company flight is watched in (loaded beside the company scene).")]
        [SerializeField] string _watchSceneAddress = "Scenes/Watch";

        [Tooltip("The stock vehicles: flown from the entry screen, opened as copies in the hall. The first is the default.")]
        [SerializeField] StockVehicleLibraryAsset _stockVehicles;

        [Tooltip("The entry screen's mission (first 30 seconds): the stock vehicle it flies.")]
        [SerializeField] string _missionVehicleId = "lv9";

        [Tooltip("The entry screen's mission: the body the vehicle stands targeted at on the pad (a BodyId).")]
        [SerializeField] string _missionTargetBody = "moon";

        public string SandboxSceneAddress => _sandboxSceneAddress;
        public string EntrySceneAddress => _entrySceneAddress;
        public string AssemblySceneAddress => _assemblySceneAddress;
        public string CompanySceneAddress => _companySceneAddress;
        public string WatchSceneAddress => _watchSceneAddress;
        public StockVehicleLibraryAsset StockVehicles => _stockVehicles;
        public string MissionVehicleId => _missionVehicleId;
        public string MissionTargetBody => _missionTargetBody;
    }
}
