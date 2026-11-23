using Spatium.Core.Math;

namespace Spatium.Core.Recovery
{
    /// <summary>
    /// Where a parachute set sits and how far it is open (UX §10.1 deployed rows; the canopies drawn in the world): the part that carries
    /// it, the risers' attach point, one canopy's nominal diameter, the set's drag area now against fully open, and the dynamic pressure it
    /// was deployed at. SI; an immutable value.
    /// </summary>
    public readonly struct ParachuteSetShape
    {
        public ParachuteSetShape(int partInstanceId, Vector3d attachPoint, double nominalDiameter, double dragArea, double fullDragArea,
            double deployDynamicPressure)
        {
            PartInstanceId = partInstanceId;
            AttachPoint = attachPoint;
            NominalDiameter = nominalDiameter;
            DragArea = dragArea;
            FullDragArea = fullDragArea;
            DeployDynamicPressure = deployDynamicPressure;
        }

        /// <summary>The part that carries the set.</summary>
        public int PartInstanceId { get; }

        /// <summary>The risers' attach point, m, part frame.</summary>
        public Vector3d AttachPoint { get; }

        /// <summary>D₀ of one canopy, m.</summary>
        public double NominalDiameter { get; }

        /// <summary>C_D·S of the whole set now, m².</summary>
        public double DragArea { get; }

        /// <summary>C_D·S of the whole set fully open, m².</summary>
        public double FullDragArea { get; }

        /// <summary>The dynamic pressure at line stretch, Pa (0 before deployment).</summary>
        public double DeployDynamicPressure { get; }

        /// <summary>How far open, 0..1 (the drag area's share of fully open).</summary>
        public double Inflation => FullDragArea > 0 ? System.Math.Min(1.0, DragArea / FullDragArea) : 0.0;
    }
}
