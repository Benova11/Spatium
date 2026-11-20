using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>The null <see cref="IAssemblyUiGate"/>: no UI, so the hall takes every pointer move and key.</summary>
    public sealed class NoAssemblyUiGate : IAssemblyUiGate
    {
        public static readonly NoAssemblyUiGate Instance = new NoAssemblyUiGate();

        public bool IsPointerOverUi(Vector2 screenPosition, Vector2 viewportSize) => false;

        public bool HasKeyboard => false;
    }
}
