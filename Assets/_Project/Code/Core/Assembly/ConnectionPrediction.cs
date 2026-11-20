using System;
using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Structure;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// A connection's predicted loads (UX <c>connections[]</c>): one <see cref="ConnectionLoad"/> per evaluated case
    /// (parallel to <see cref="DesignReadout.LoadCases"/>; a default load where the connection does not exist in that case —
    /// already dropped), and the worst.
    /// </summary>
    public sealed class ConnectionPrediction
    {
        public ConnectionPrediction(int parentInstanceId, int childInstanceId, Vector3d position, IReadOnlyList<ConnectionLoad> perCase, int worstCase,
            AccelerationHeadroom headroom)
        {
            ParentInstanceId = parentInstanceId;
            ChildInstanceId = childInstanceId;
            Position = position;
            PerCase = perCase ?? Array.Empty<ConnectionLoad>();
            WorstCase = worstCase;
            Headroom = headroom;
        }

        public int ParentInstanceId { get; }
        /// <summary>The child part (the connection is its link to its parent; its id identifies the connection).</summary>
        public int ChildInstanceId { get; }
        /// <summary>The connection point, vehicle frame, m.</summary>
        public Vector3d Position { get; }
        /// <summary>The loads per case, parallel to <see cref="DesignReadout.LoadCases"/>.</summary>
        public IReadOnlyList<ConnectionLoad> PerCase { get; }
        /// <summary>Index into <see cref="PerCase"/> of the governing case (highest utilisation); −1 when no case loads it.</summary>
        public int WorstCase { get; }
        /// <summary>The highest utilisation over the cases (0 when none).</summary>
        public double WorstUtilisation => WorstCase >= 0 ? PerCase[WorstCase].Utilisation : 0;
        /// <summary>
        /// The governing case's load over the design limit (failure / <see cref="StructuralLimitRules.UltimateFactor"/>; the
        /// structure's own <see cref="ConnectionLoad.DesignLimitUtilisation"/>); ≥ 1 means beyond what the design should see.
        /// </summary>
        public double WorstDesignLimitUtilisation => WorstCase >= 0 ? PerCase[WorstCase].DesignLimitUtilisation : 0;
        /// <summary>Where the ascent program's acceleration limit keeps the connection within its design limit (<see cref="AccelerationHeadroom.None"/> when it does not).</summary>
        public AccelerationHeadroom Headroom { get; }
        /// <summary>The governing component in the governing case.</summary>
        public LoadComponent Governing => WorstCase >= 0 ? PerCase[WorstCase].Governing : LoadComponent.None;
    }
}
