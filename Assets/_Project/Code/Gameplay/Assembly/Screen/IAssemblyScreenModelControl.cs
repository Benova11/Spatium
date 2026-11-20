using Spatium.Core.Assembly;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>The writer of <see cref="IAssemblyScreenModel"/>: held by the screen's commands and the craft-file session only.</summary>
    public interface IAssemblyScreenModelControl : IAssemblyScreenModel
    {
        /// <summary>Selects the target the budget strip and the Δv check measure against (re-runs the analysis).</summary>
        void SetTarget(MissionTargetDefinition target);

        /// <summary>Shows the stage figures of <paramref name="preview"/> (a tweak being dragged) without committing it.</summary>
        void ShowPreview(VehicleDesign preview);

        /// <summary>Back to the committed design's figures.</summary>
        void EndPreview();

        /// <summary>Records the result of an edit made through the screen.</summary>
        void RecordEdit(EditResult result);
    }
}
