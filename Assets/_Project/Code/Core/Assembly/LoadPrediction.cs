using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>The predicted loads of a design (<see cref="IDesignLoads"/>): the cases evaluated and every connection's loads in them.</summary>
    public sealed class LoadPrediction
    {
        public LoadPrediction(IReadOnlyList<LoadCase> cases, IReadOnlyList<ConnectionPrediction> connections)
        {
            Cases = cases ?? Array.Empty<LoadCase>();
            Connections = connections ?? Array.Empty<ConnectionPrediction>();
        }

        public static readonly LoadPrediction Empty = new LoadPrediction(null, null);

        public IReadOnlyList<LoadCase> Cases { get; }
        public IReadOnlyList<ConnectionPrediction> Connections { get; }
    }
}
