using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The assembly screen's words that need the part catalogue or the formatter (vehicle-assembly UX §3, §6, §9): part labels,
    /// stage items, checklist lines, staging mistakes, edit refusals, card figures. Fixed words with no numbers are
    /// <see cref="AssemblyText"/>'s static table.
    /// </summary>
    public interface IAssemblyText
    {
        /// <summary>A part's stage-item label, upper case (<c>Booster engine</c> → <c>BOOSTER</c>).</summary>
        string Label(string partId);

        /// <summary>A stage item chip: <c>ign BOOSTER ×9</c>.</summary>
        string Item(StageItem item);

        /// <summary>The words of a checklist line (UX §9).</summary>
        string Checklist(ChecklistItem item, VehicleDesign design, MissionTargetDefinition target);

        /// <summary>The words of a staging mistake (UX §6.3).</summary>
        string Staging(StagingIssue issue, VehicleDesign design);

        /// <summary>Why an edit was refused (the status line and the ghost's line, UX §4.1).</summary>
        string Refusal(EditResult result);

        /// <summary>The ghost's line on an incompatible node (UX §4.1 step 3).</summary>
        string Mismatch(AttachCheck check);

        /// <summary>A catalogue card's figure with its unit and condition (<c>2 278 kN vac</c>, <c>1 seat</c>); empty for none.</summary>
        string CardFigure(CardFigure figure);
    }
}
