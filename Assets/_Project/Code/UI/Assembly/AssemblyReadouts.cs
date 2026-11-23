using Spatium.Gameplay.Assembly;
using Spatium.UI.Formatting;

namespace Spatium.UI.Assembly
{
    /// <summary>What the screen's presenters read and command about the design's engineering, as one dependency (rules §1 facade).</summary>
    public sealed class AssemblyReadouts
    {
        public AssemblyReadouts(IAssemblyScreenModel model, IAssemblyScreenCommands commands, IUnitFormatter format, IAssemblyText text, ISystemsHallModel systems)
        {
            Systems = systems;
            Model = model;
            Commands = commands;
            Format = format;
            Text = text;
        }

        /// <summary>The SYSTEMS section's read model (UX living-vehicle §8).</summary>
        public ISystemsHallModel Systems { get; }

        /// <summary>The engineering read model.</summary>
        public IAssemblyScreenModel Model { get; }

        /// <summary>Target, tweakables, part moves and staging edits.</summary>
        public IAssemblyScreenCommands Commands { get; }

        /// <summary>The one formatter.</summary>
        public IUnitFormatter Format { get; }

        /// <summary>The screen's words.</summary>
        public IAssemblyText Text { get; }
    }
}
