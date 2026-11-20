using System.Collections.Generic;
using Spatium.Core.Atmosphere;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IReferenceAerodynamics"/>: one step of the injected aerodynamics phase (an
    /// <see cref="AerodynamicsPhase"/> built on <paramref name="conditions"/>) over a private one-vehicle universe. The air:
    /// speed of sound 340.294 m/s, V = M·a, ρ = 2q/V², p = 2q/(γM²) (the forces depend on q, M and α only). A nominal thrust
    /// records of the firing engines are written first, as Propulsion writes them in flight. Keeps the last <see cref="CacheSize"/> results.
    /// Main thread only: the private universe and the cache are shared state.
    /// </summary>
    public sealed class ReferenceAerodynamics : IReferenceAerodynamics
    {
        public const int CacheSize = 8;
        const double SpeedOfSound = 340.294, GasConstant = 287.053;

        readonly ISimulationPhase _aerodynamics;
        readonly IReferenceFlightConditions _conditions;
        readonly ReferenceLoadCases _cases;
        readonly UniverseState _scratch = new UniverseState();
        readonly List<KeyValuePair<CacheKey, PartForceRecord[]>> _cache = new List<KeyValuePair<CacheKey, PartForceRecord[]>>();
        long _step = long.MinValue / 2;

        public ReferenceAerodynamics(ISimulationPhase aerodynamics, IReferenceFlightConditions conditions, ReferenceLoadCases cases)
        {
            _aerodynamics = aerodynamics;
            _conditions = conditions;
            _cases = cases;
        }

        public IReadOnlyList<PartForceRecord> Forces(VehicleState vehicle, AeroCase flow, int geometryVersion, IReadOnlyList<PartForceRecord> thrust)
        {
            var key = new CacheKey(geometryVersion, vehicle.Parts.Count, flow, FiringSet(thrust));
            for (int i = 0; i < _cache.Count; i++)
            {
                if (_cache[i].Key.Equals(key))
                {
                    return _cache[i].Value;
                }
            }

            double speed = flow.Mach * SpeedOfSound;
            double gamma = _cases.RatioOfSpecificHeats;
            var air = new AtmosphereSample(2 * flow.DynamicPressure / (speed * speed), _cases.PressureOf(flow), SpeedOfSound * SpeedOfSound / (gamma * GasConstant), SpeedOfSound);
            var velocity = new Vector3d(speed * System.Math.Sin(flow.AngleOfAttack), 0, speed * System.Math.Cos(flow.AngleOfAttack));
            _conditions.Set(new FlightConditions(0, air, velocity, speed, flow.Mach, flow.DynamicPressure, flow.AngleOfAttack));

            long step = ++_step;
            vehicle.Forces.Clear();
            vehicle.Forces.Parts.Restart(step);
            for (int k = 0; k < thrust.Count; k++)
            {
                vehicle.Forces.Parts.Add(step, thrust[k]);
            }

            _scratch.Vehicles.Add(vehicle);
            try
            {
                _aerodynamics.Step(_scratch, new StepContext(0, 0, step));
            }
            finally
            {
                _scratch.Vehicles.Clear();
            }

            var records = new List<PartForceRecord>();
            PartForceRecords all = vehicle.Forces.Parts;
            for (int k = 0; k < all.Count; k++)
            {
                if (all[k].Source == PartForceSource.Aerodynamic)
                {
                    records.Add(all[k]);
                }
            }

            vehicle.Forces.Clear();
            vehicle.Forces.Parts.Restart(step);
            PartForceRecord[] result = records.ToArray();
            if (_cache.Count >= CacheSize)
            {
                _cache.RemoveAt(0);
            }

            _cache.Add(new KeyValuePair<CacheKey, PartForceRecord[]>(key, result));
            return result;
        }

        /// <summary>The instance ids of the parts that thrust (with the flow: nose first, any forward thrust), sorted.</summary>
        static string FiringSet(IReadOnlyList<PartForceRecord> thrust)
        {
            var ids = new List<int>(thrust.Count);
            for (int k = 0; k < thrust.Count; k++)
            {
                if (thrust[k].Force.Z > 0 && !ids.Contains(thrust[k].PartInstanceId))
                {
                    ids.Add(thrust[k].PartInstanceId);
                }
            }

            ids.Sort();
            return string.Join(",", ids);
        }

        readonly struct CacheKey : System.IEquatable<CacheKey>
        {
            readonly int _version, _parts;
            readonly double _mach, _alpha, _q;
            readonly string _firing;

            public CacheKey(int version, int parts, AeroCase flow, string firing)
            {
                _version = version;
                _parts = parts;
                _mach = flow.Mach;
                _alpha = flow.AngleOfAttack;
                _q = flow.DynamicPressure;
                _firing = firing;
            }

            public bool Equals(CacheKey other) =>
                _version == other._version && _parts == other._parts && _mach.Equals(other._mach) && _alpha.Equals(other._alpha) && _q.Equals(other._q)
                && string.Equals(_firing, other._firing, System.StringComparison.Ordinal);
        }
    }
}
