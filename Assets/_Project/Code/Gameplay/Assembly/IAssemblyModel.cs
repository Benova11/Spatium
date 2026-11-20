using Spatium.Core.Assembly;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The Core assembly model as the hall's presenters use it, grouped (rules §1: a facade over related dependencies). Every
    /// edit goes through <see cref="Editor"/> / <see cref="Undo"/>; every rule and every position comes from Core.
    /// </summary>
    public interface IAssemblyModel
    {
        /// <summary>The design and its part edits.</summary>
        IVehicleDesignEditor Editor { get; }

        /// <summary>The one command history.</summary>
        IDesignUndo Undo { get; }

        /// <summary>Node compatibility (the snap and the node markers ask it).</summary>
        IAttachmentRules Rules { get; }

        /// <summary>Derived placements and nodes, and the ghost's pose.</summary>
        IDesignGeometry Geometry { get; }

        /// <summary>What placing the ghost would change.</summary>
        IPlacementPreview Preview { get; }

        /// <summary>Design ↔ blueprint (launch flies the blueprint).</summary>
        IDesignBlueprintConverter Converter { get; }

        /// <summary>The assembly rules' tunables (roll step, part limit, hall height).</summary>
        AssemblySettings Settings { get; }
    }
}
