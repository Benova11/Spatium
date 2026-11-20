using UnityEngine;

namespace Spatium.Gameplay.Flow
{
    /// <summary>Addresses the app flow loads. Config only — no runtime state (rules Sec.9).</summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Game Flow", fileName = "GameFlowConfig")]
    public sealed class GameFlowConfig : ScriptableObject
    {
        [Tooltip("Addressable address of the sandbox scene.")]
        [SerializeField] string _sandboxSceneAddress = "Scenes/Sandbox";

        public string SandboxSceneAddress => _sandboxSceneAddress;
    }
}
