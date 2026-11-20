namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The screen's multi-step actions (vehicle-assembly UX §9, §11, §12), each with its confirm sheet: unsaved changes before
    /// New / Open / Exit, cautions before Launch (blockers refuse it), overwrite and delete confirms, a custom Δv target, the
    /// missing-parts report after opening. For the top bar, the keys, the craft browser and scripted runs. New, Open and Exit
    /// wait for a file operation still running before they act.
    /// </summary>
    public interface IAssemblyFlows
    {
        /// <summary>A sheet is up (the screen waits for its answer).</summary>
        bool IsAsking { get; }

        /// <summary>A new empty design, after the unsaved-changes confirm.</summary>
        void New();

        /// <summary>Opens the craft browser to pick a craft.</summary>
        void Browse();

        /// <summary>Opens craft <paramref name="craftId"/>, after the unsaved-changes confirm; reports missing parts.</summary>
        void Open(string craftId);

        /// <summary>Saves to the current file; a design without one goes to Save as.</summary>
        void Save();

        /// <summary>Opens the craft browser to save under a new name.</summary>
        void SaveAs();

        /// <summary>Saves under <paramref name="name"/>; a name another craft has asks to replace it.</summary>
        void SaveAs(string name);

        /// <summary>Deletes the saved craft <paramref name="craftId"/> (called <paramref name="name"/>) after its confirm.</summary>
        void Delete(string craftId, string name);

        /// <summary>Back to the entry screen, after the unsaved-changes confirm.</summary>
        void Exit();

        /// <summary>Launches: refused while a blocker stands; cautions are confirmed once.</summary>
        void Launch();

        /// <summary>Asks for a custom Δv target, pre-filled with the current target's requirement.</summary>
        void AskCustomTarget();

        /// <summary>Answers the open sheet with its safe choice (Cancel, Back, OK: nothing happens); <c>Esc</c> on a sheet.</summary>
        void Cancel();
    }
}
