using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Comms
{
    /// <summary>The reference <see cref="ILinkModel"/> (the rule is stated on the interface).</summary>
    public sealed class LinkModel : ILinkModel
    {
        readonly IPartCatalog _parts;
        readonly IBodyCatalog _bodies;
        readonly IEphemeris _ephemeris;
        readonly IBodyFrames _frames;
        readonly IVehiclePower _power;
        readonly CommsSettings _settings;

        public LinkModel(IPartCatalog parts, IBodyCatalog bodies, IEphemeris ephemeris, IBodyFrames frames, IVehiclePower power, CommsSettings settings)
        {
            _parts = parts;
            _bodies = bodies;
            _ephemeris = ephemeris;
            _frames = frames;
            _power = power;
            _settings = settings;
        }

        public LinkState Evaluate(VehicleState vehicle, BodyId body, Vector3d position, double time)
        {
            if (vehicle.Situation == Situation.Prelaunch)
            {
                return new LinkState(LinkTier.Umbilical, double.PositiveInfinity, double.PositiveInfinity, null, -1, 0, 0, BodyId.None, false);
            }

            if (!_power.IsPowered(vehicle))
            {
                return new LinkState(LinkTier.None, double.NegativeInfinity, 0, null, -1, double.NaN, double.NaN, BodyId.None, true);
            }

            double best = double.NegativeInfinity, range = double.NaN;
            string station = null;
            int antenna = -1;
            BodyId occulter = BodyId.None;
            var bodies = _bodies.Bodies;
            for (int b = 0; b < bodies.Count; b++)
            {
                CelestialBodyDefinition host = bodies[b];
                if (host.GroundStations.Count == 0)
                {
                    continue;
                }

                Vector3d vehicleAt = host.Id == body ? position : position + _ephemeris.StateRelativeTo(body, host.Id, time).Position;
                for (int s = 0; s < host.GroundStations.Count; s++)
                {
                    GroundStationDefinition ground = host.GroundStations[s];
                    Vector3d site = _frames.SurfacePosition(host.Id, ground.Location, time);
                    Vector3d line = vehicleAt - site;
                    double distance = line.Magnitude;
                    if (Vector3d.Dot(line, site.Normalized) < distance * System.Math.Sin(ground.ElevationMask))
                    {
                        continue;
                    }

                    BodyId blocked = Blocking(host.Id, body, site, vehicleAt, time);
                    if (!blocked.IsNone)
                    {
                        occulter = blocked;
                        continue;
                    }

                    // The direction to the station seen from the vehicle, in the vehicle frame.
                    Vector3d toStation = vehicle.Attitude.Inverse.Rotate(-line / distance);
                    Best(vehicle, toStation, distance, ground, time, ref best, ref antenna, out bool better);
                    if (better)
                    {
                        station = ground.Name;
                        range = distance;
                    }
                }
            }

            double rate = double.IsNegativeInfinity(best) ? 0 : _settings.DataRate(best);
            LinkTier tier = rate >= _settings.HighRate ? LinkTier.High : best >= _settings.LowCarrierToNoise ? LinkTier.Low : LinkTier.None;
            return new LinkState(tier, best, rate, station, antenna, range, double.IsNaN(range) ? double.NaN : LinkBudget.LightTime(range),
                tier == LinkTier.None ? occulter : BodyId.None, false);
        }

        void Best(VehicleState vehicle, Vector3d toStation, double distance, GroundStationDefinition ground, double time, ref double best, ref int antenna, out bool better)
        {
            better = false;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                var modules = _parts.Get(part.DefinitionId).Modules;
                for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
                {
                    if (!(modules[m] is AntennaModuleDefinition a) || !(part.Modules[m] is DeployableModuleState state) || !DeployableRule.IsDeployed(a, state, time))
                    {
                        continue;
                    }

                    Vector3d normal = part.Rotation.Rotate(a.MountNormal);
                    if (a.FieldOfRegard < System.Math.PI && Vector3d.Dot(normal, toStation) < System.Math.Cos(a.FieldOfRegard))
                    {
                        continue;
                    }

                    double cn0 = LinkBudget.CarrierToNoise(a.TransmitPower, a.Gain, LinkBudget.ApertureGain(ground.ApertureDiameter, ground.ApertureEfficiency, a.Frequency),
                        LinkBudget.FreeSpaceLoss(distance, a.Frequency), _settings.LossDecibels, _settings.SystemNoiseTemperature);
                    if (cn0 > best)
                    {
                        best = cn0;
                        antenna = part.InstanceId;
                        better = true;
                    }
                }
            }
        }

        /// <summary>
        /// The first body but the station's own (and the Sun) whose sphere cuts the segment station → vehicle; none if clear. The vehicle's
        /// own reference body is tested against a sphere no larger than the vehicle's distance from its centre (S6 astrodynamics review W1):
        /// a vehicle on terrain below the datum (a mare site ≈ 1.9 km under the Moon's 1,737.4 km sphere) is not inside its own body — the
        /// test then asks only whether the line leaves through the body, i.e. the vehicle's local horizon.
        /// </summary>
        BodyId Blocking(BodyId host, BodyId vehicleBody, Vector3d site, Vector3d vehicleAt, double time)
        {
            var bodies = _bodies.Bodies;
            Vector3d d = vehicleAt - site;
            double length2 = d.SqrMagnitude;
            for (int b = 0; b < bodies.Count; b++)
            {
                CelestialBodyDefinition other = bodies[b];
                if (other.IsRoot || other.Id == host)
                {
                    continue;
                }

                Vector3d centre = _ephemeris.StateRelativeTo(other.Id, host, time).Position;
                double radius = other.Id == vehicleBody ? System.Math.Min(other.Radius, (vehicleAt - centre).Magnitude * (1 - 1e-9)) : other.Radius;
                double u = MathD.Clamp01(Vector3d.Dot(centre - site, d) / length2);
                if ((site + d * u - centre).SqrMagnitude < radius * radius)
                {
                    return other.Id;
                }
            }

            return BodyId.None;
        }
    }
}
