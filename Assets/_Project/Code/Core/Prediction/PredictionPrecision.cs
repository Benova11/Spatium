namespace Spatium.Core.Prediction
{
    /// <summary>
    /// How finely the predictor's own root finders (closest approach, terrain impact) refine times (brief §H b). The time
    /// tolerances live in <see cref="PredictionSettings.TimeTolerance"/>.
    /// </summary>
    public enum PredictionPrecision
    {
        /// <summary>Full precision (1e-6 s): on release, for read-outs and warp targets.</summary>
        Fine = 0,

        /// <summary>Looser (1e-3 s) while a node is being dragged, recomputed once per frame.</summary>
        Dragging = 1,
    }
}
