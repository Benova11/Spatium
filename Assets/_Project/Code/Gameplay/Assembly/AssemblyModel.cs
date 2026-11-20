using Spatium.Core.Assembly;

namespace Spatium.Gameplay.Assembly
{
    /// <inheritdoc cref="IAssemblyModel"/>
    public sealed class AssemblyModel : IAssemblyModel
    {
        public AssemblyModel(IVehicleDesignEditor editor, IDesignUndo undo, IAttachmentRules rules, IDesignGeometry geometry,
            IPlacementPreview preview, IDesignBlueprintConverter converter, AssemblySettings settings)
        {
            Editor = editor;
            Undo = undo;
            Rules = rules;
            Geometry = geometry;
            Preview = preview;
            Converter = converter;
            Settings = settings;
        }

        public IVehicleDesignEditor Editor { get; }
        public IDesignUndo Undo { get; }
        public IAttachmentRules Rules { get; }
        public IDesignGeometry Geometry { get; }
        public IPlacementPreview Preview { get; }
        public IDesignBlueprintConverter Converter { get; }
        public AssemblySettings Settings { get; }
    }
}
