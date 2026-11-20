namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// What the pointer is on and what is selected in the hall (instance ids; −1 for none), read by the design presenter's
    /// highlights, the camera's frame-selection and the UI's part panel. Poll <see cref="Revision"/> to know when it changed.
    /// </summary>
    public interface IAssemblySelection
    {
        /// <summary>The part under the pointer; −1 when none.</summary>
        int Hovered { get; }

        /// <summary>The selected part; −1 when none.</summary>
        int Selected { get; }

        /// <summary>The top of the sub-assembly lifted onto the cursor (its real parts are hidden while the ghost shows it); −1 when none.</summary>
        int Lifted { get; }

        /// <summary>Increments whenever any of the above changes.</summary>
        int Revision { get; }
    }
}
