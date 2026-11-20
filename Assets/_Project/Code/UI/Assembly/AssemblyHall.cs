using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;

namespace Spatium.UI.Assembly
{
    /// <summary>The hall's scene side as the screen's presenters use it, as one dependency (rules §1 facade): placement, selection, camera, layout, history.</summary>
    public sealed class AssemblyHall
    {
        public AssemblyHall(IAssemblyCommands commands, IAssemblyInteraction interaction, IAssemblySelection selection, IAssemblyCameraCommands camera,
            IAssemblyCameraPose pose, IDesignLayout layout, IDesignUndo undo)
        {
            Commands = commands;
            Interaction = interaction;
            Selection = selection;
            Camera = camera;
            Pose = pose;
            Layout = layout;
            Undo = undo;
        }

        /// <summary>Placement and selection commands.</summary>
        public IAssemblyCommands Commands { get; }

        /// <summary>What is held, the ghost's preview, symmetry, snap, the last edit.</summary>
        public IAssemblyInteraction Interaction { get; }

        public IAssemblySelection Selection { get; }

        public IAssemblyCameraCommands Camera { get; }

        /// <summary>Projection of hall points to the screen.</summary>
        public IAssemblyCameraPose Pose { get; }

        /// <summary>Where the presented design stands in the hall.</summary>
        public IDesignLayout Layout { get; }

        /// <summary>Whether undo / redo can run.</summary>
        public IDesignUndo Undo { get; }
    }
}
