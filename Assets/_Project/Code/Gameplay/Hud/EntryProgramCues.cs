using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The entry column's guidance cues from the ENTRY program (S5 T4's <see cref="IEntryProgramReadouts"/>): reversal pending and count,
    /// crossrange and the range error (PRED, + long), and (S5 T8) the skip cue and the exit warning from guidance's lift-up and held-bank
    /// predictions, with the next entry after an exit on the conic back to the interface (a planar two-body coast from the exit: the figure
    /// the warning quotes). None while ENTRY does not fly the vehicle.
    /// </summary>
    public sealed class EntryProgramCues : IEntryGuidanceCues
    {
        readonly IEntryProgramReadouts _program;
        readonly IUniverseReader _universe;
        readonly IBodyCatalog _bodies;
        readonly IOrbitMath _orbits;

        public EntryProgramCues(IEntryProgramReadouts program, IUniverseReader universe, IBodyCatalog bodies, IOrbitMath orbits)
        {
            _program = program;
            _universe = universe;
            _bodies = bodies;
            _orbits = orbits;
        }

        public EntryGuidanceCue Read(VehicleId vehicle) =>
            _program.TryGet(vehicle, out EntryGuidanceReadout readout)
                ? new EntryGuidanceCue(readout.ReversalPending, readout.Reversals, readout.SkipPredicted, readout.Crossrange, readout.RangeError, readout.RangeToGo,
                    readout.Mode, readout.PredictedPeakAcceleration, readout.ExitPredicted, readout.ExitSpeed, NextEntry(vehicle, in readout), readout.BankCommand)
                : EntryGuidanceCue.None;

        double NextEntry(VehicleId vehicle, in EntryGuidanceReadout readout)
        {
            if (!readout.ExitPredicted || !_universe.TryGetVehicle(vehicle, out IVehicleReader reader))
            {
                return double.NaN;
            }

            CelestialBodyDefinition body = _bodies.Get(reader.ReferenceBody);
            if (!body.Atmosphere.Entry.Exists)
            {
                return double.NaN;
            }

            double mu = body.GravitationalParameter, r = body.Radius + body.Atmosphere.Entry.InterfaceAltitude;
            double v = readout.ExitSpeed, gamma = readout.ExitFlightPathAngle;
            var exit = new StateVector(new Vector3d(r, 0, 0), new Vector3d(v * System.Math.Sin(gamma), v * System.Math.Cos(gamma), 0));
            return _orbits.TryGetTimeToRadius(exit, mu, r, RadialDirection.Inward, out double coast) ? readout.ExitIn + coast : double.NaN;
        }
    }
}
