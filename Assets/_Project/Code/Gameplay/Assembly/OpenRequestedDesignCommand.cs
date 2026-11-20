using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Flow;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// Hall start: loads the requested design into the editor (a new history) — a new design, a design as it was (the last
    /// edited one, or the "as launched" snapshot), or a copy of a blueprint converted by Core. The one place that reads
    /// <see cref="AssemblyRequest.Kind"/>.
    /// </summary>
    public sealed class OpenRequestedDesignCommand : IAsyncCommand
    {
        readonly IAssemblyRequestSource _request;
        readonly IAssemblyModel _model;

        public OpenRequestedDesignCommand(IAssemblyRequestSource request, IAssemblyModel model)
        {
            _request = request;
            _model = model;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            AssemblyRequest request = _request.CurrentAssembly ?? AssemblyRequest.NewDesign(string.Empty);
            _model.Editor.Load(Design(request));
            return UniTask.CompletedTask;
        }

        VehicleDesign Design(AssemblyRequest request)
        {
            switch (request.Kind)
            {
                case AssemblyOpenKind.Design:
                    return request.Design;
                case AssemblyOpenKind.BlueprintCopy:
                    return Renamed(_model.Converter.FromBlueprint(request.Blueprint), request.Name);
                default:
                    return VehicleDesign.Empty(request.Name);
            }
        }

        static VehicleDesign Renamed(VehicleDesign design, string name) =>
            string.IsNullOrEmpty(name)
                ? design
                : new VehicleDesign(name, design.Parts, design.RootInstanceId, design.Stages, design.AutoStaging, design.NextInstanceId, design.NextSymmetryGroup);
    }
}
