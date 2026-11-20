using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>Tunables of the hall's pointer interaction (vehicle-assembly UX spec §4, §5). One home per number (rules §9).</summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Assembly Interaction", fileName = "AssemblyInteractionSettings")]
    public sealed class AssemblyInteractionSettings : ScriptableObject
    {
        [Tooltip("The ghost snaps to a compatible free node within this distance of the pointer, screen pixels (UX §4.1: 24 px).")]
        [SerializeField] float _snapRadiusPixels = 24f;

        [Tooltip("A left-button press that moves further than this (pixels) is a drag (lift a sub-assembly), not a click.")]
        [SerializeField] float _dragThresholdPixels = 6f;

        [Tooltip("Ghost rotation step, degrees (W/S, A/D, Q/E).")]
        [SerializeField] float _rotationStepDegrees = 90f;

        [Tooltip("Ghost rotation step with fine control held (Caps Lock), degrees.")]
        [SerializeField] float _fineRotationStepDegrees = 15f;

        [Tooltip("An unsnapped ghost floats this far from the camera along the pointer ray when no surface is under it, as a fraction of the camera distance.")]
        [SerializeField] float _freeGhostDepth = 0.75f;

        [Tooltip("Longest pick ray, m.")]
        [SerializeField] float _pickDistance = 2000f;

        public float SnapRadiusPixels => _snapRadiusPixels;
        public float DragThresholdPixels => _dragThresholdPixels;
        public float RotationStepDegrees => _rotationStepDegrees;
        public float FineRotationStepDegrees => _fineRotationStepDegrees;
        public float FreeGhostDepth => _freeGhostDepth;
        public float PickDistance => _pickDistance;
    }
}
