using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Assembly;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// Hall start, after the design is opened (rules §3/§7): builds a part view for every part of the opened design and a node
    /// marker for each of its nodes, and returns them all to the factory's pools, so the first frame draws from warm pools
    /// instead of instantiating. Parts placed later (catalogue picks) and their ghosts are built on demand.
    /// </summary>
    public sealed class WarmAssemblyViewsCommand : IAsyncCommand
    {
        readonly IAssemblyModel _model;
        readonly IAssemblyViewFactory _factory;

        public WarmAssemblyViewsCommand(IAssemblyModel model, IAssemblyViewFactory factory)
        {
            _model = model;
            _factory = factory;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            VehicleDesign design = _model.Editor.Design;
            var parts = new List<AssemblyPartView>(design.Parts.Count);
            for (int i = 0; i < design.Parts.Count; i++)
            {
                parts.Add(_factory.AcquirePart(design.Parts[i].PartId, design.Parts[i].InstanceId));
            }

            int nodes = _model.Geometry.Derive(design).Nodes.Count;
            var markers = new List<NodeMarkerView>(nodes);
            for (int i = 0; i < nodes; i++)
            {
                markers.Add(_factory.AcquireMarker());
            }

            // Released only once all are built, so each part gets its own pooled view.
            for (int i = 0; i < parts.Count; i++)
            {
                _factory.ReleasePart(parts[i]);
            }

            for (int i = 0; i < markers.Count; i++)
            {
                _factory.ReleaseMarker(markers[i]);
            }

            return UniTask.CompletedTask;
        }
    }
}
