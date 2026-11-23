namespace Spatium.Gameplay.Sky
{
    /// <summary>
    /// Viewpoints' exposure bands in priority order (written out once in the composition root): the first active one has the say — the
    /// cockpit meters on the cabin before anything outside (the plasma then overexposes in the window, as it would).
    /// </summary>
    public sealed class ExposureBandChain : IExposureBand
    {
        readonly IExposureBand[] _bands;

        public ExposureBandChain(params IExposureBand[] bands)
        {
            _bands = bands;
        }

        public bool Active => First() != null;

        public double Min => First()?.Min ?? double.NegativeInfinity;

        public double Max => First()?.Max ?? double.PositiveInfinity;

        IExposureBand First()
        {
            for (int i = 0; i < _bands.Length; i++)
            {
                if (_bands[i].Active)
                {
                    return _bands[i];
                }
            }

            return null;
        }
    }
}
