using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// Dev only (editor assembly, never in a build): an <see cref="IStructuralReadout"/> whose loads a capture scenario sets
    /// by hand, so the HUD's load bar and structural alerts can be seen before the structural model lands. Installed into
    /// the sandbox scope by <see cref="PlayCapture"/> for its <c>hud_atmosphere</c> scenario only.
    /// </summary>
    sealed class CaptureStructuralReadout : IStructuralReadout
    {
        bool _known;
        StructuralReading _reading;

        public bool TryRead(VehicleId vehicle, out StructuralReading reading)
        {
            reading = _reading;
            return _known;
        }

        /// <summary>
        /// Reports <paramref name="load"/> (fraction of the failure load) at a connection for every vehicle; its design-limit
        /// utilisation follows by Core's factor (<see cref="StructuralLimitRules.UltimateFactor"/>).
        /// </summary>
        public void Set(double load, string connection, string component)
        {
            double peak = _known && _reading.PeakUtilisation > load ? _reading.PeakUtilisation : load;
            _reading = new StructuralReading(load, load * StructuralLimitRules.UltimateFactor, connection, component, peak);
            _known = true;
        }
    }
}
