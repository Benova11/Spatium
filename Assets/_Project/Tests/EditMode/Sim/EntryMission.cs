using System.Text;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Recovery;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// One unguided entry of the as-built capsule (M5 brief §D–§G): the vehicle placed at the entry interface (121.9 km) at an inertial
    /// speed and flight-path angle, heading north from the equator (so inertial and air-relative γ differ by &lt; 0.02°), its heat
    /// shield into the flow, flown in <see cref="AttitudeMode.Entry"/> at a constant bank until it splashes, lands, is destroyed or skips
    /// out; the parachutes on the barometric rule. Records what the brief's acceptance names.
    /// </summary>
    public sealed class EntryMission
    {
        public const double InterfaceAltitude = 121_900.0;
        const double G0 = PhysicalConstants.StandardGravity;

        public EntryMission(TestSimulation sim, VehicleBlueprint blueprint, double speed, double flightPathAngle, double bank, double longitude)
        {
            Sim = sim;
            double time = sim.Universe.Time;
            var where = new GeodeticCoordinate(0, longitude, InterfaceAltitude);
            Vector3d position = sim.Frames.SurfacePosition(TestBodies.Earth, where, time);
            QuaternionD local = sim.Frames.LocalFrameToInertial(TestBodies.Earth, where, time);
            Vector3d velocity = local.Rotate(new Vector3d(0, System.Math.Cos(flightPathAngle), System.Math.Sin(flightPathAngle))) * speed;
            Vector3d air = velocity - sim.Frames.RotationVelocityAt(TestBodies.Earth, position);
            // Shield (−Z) into the flow, lift (+Y, the centre-of-mass offset) up.
            Vector3d up = BankGeometry.LiftUp(position, air.Normalized);
            QuaternionD attitude = QuaternionD.FromBasis(Vector3d.Cross(up, -air.Normalized), up, -air.Normalized);
            Vehicle = sim.Spawn(blueprint, position, velocity, attitude, Situation.Flying);
            Start = where;
            StartTime = time;
            Bank = bank;
            sim.Inputs.Write(Vehicle.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.Entry, Vector3d.Zero, 0).WithBank(bank));
        }

        /// <summary>Turns the capsule apex first (its heat shield aft) and leaves it uncontrolled (<see cref="AttitudeMode.Free"/>).</summary>
        public void Backwards()
        {
            Vector3d up = Vehicle.Position.Normalized;
            Vehicle.Attitude = (QuaternionD.AxisAngle(up, System.Math.PI) * Vehicle.Attitude).Normalized;
            Sim.Inputs.Write(Vehicle.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.Free, Vector3d.Zero, 0));
        }

        /// <summary>Rolls the commanded bank at <paramref name="rate"/> (rad/s) from now on: a spun, lift-cancelling (ballistic) entry.</summary>
        public EntryMission Spun(double rate)
        {
            BankRate = rate;
            return this;
        }

        /// <summary>Empties the vehicle's propellant tanks to <paramref name="fraction"/> of what they hold (the ablator stays).</summary>
        public EntryMission Drained(double fraction)
        {
            foreach (PartState part in Vehicle.Parts)
            {
                PartDefinition definition = Sim.Parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is TankModuleDefinition tank && tank.Resource != TestLv9.Ablator && part.Modules[m] is TankModuleState state)
                    {
                        state.Amount *= fraction;
                    }
                }
            }

            Vehicle.InvalidateMass();
            return this;
        }

        public double BankRate { get; private set; }

        public TestSimulation Sim { get; }
        public VehicleState Vehicle { get; }
        public GeodeticCoordinate Start { get; }
        public double StartTime { get; }
        public double Bank { get; }

        public bool SkippedOut { get; private set; }
        public double DrogueTime { get; private set; } = double.NaN;
        public double DrogueAltitude { get; private set; } = double.NaN;
        public double DrogueSpeed { get; private set; } = double.NaN;
        public double MainTime { get; private set; } = double.NaN;
        public double MainAltitude { get; private set; } = double.NaN;
        public double MainSpeed { get; private set; } = double.NaN;
        public double AngleOfAttackAt60 { get; private set; } = double.NaN;
        public double BankAt60 { get; private set; } = double.NaN;
        public double TimeTo8Km { get; private set; } = double.NaN;
        public double SpeedAt8Km { get; private set; } = double.NaN;
        public double PeakChuteAcceleration { get; private set; }

        /// <summary>The fastest the capsule turned in the last 50 m above the ground, rad/s (relative to the inertial frame).</summary>
        public double RateNearGround { get; private set; }
        public double EndTime { get; private set; }
        public GeodeticCoordinate End { get; private set; }

        /// <summary>Flies until the capsule is at rest, destroyed or has left the air again (at most <paramref name="maxSeconds"/>).</summary>
        public EntryMission Fly(double maxSeconds = 3600)
        {
            int steps = (int)(maxSeconds / Sim.Settings.FixedStep);
            var chutes = new ParachuteSetReadout[4];
            bool climbedOut = false;
            for (int i = 0; i < steps; i++)
            {
                if (Vehicle.Situation != Situation.Flying)
                {
                    break;
                }

                if (BankRate != 0)
                {
                    double bank = Bank + BankRate * (Sim.Universe.Time - StartTime);
                    Sim.Inputs.Write(Vehicle.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.Entry, Vector3d.Zero, 0).WithBank(MathD.WrapPi(bank)));
                }

                Sim.Steps(1);
                FlightConditions flight = Sim.Conditions.For(Vehicle.ReferenceBody, Vehicle.Position, Vehicle.Velocity, Vehicle.Attitude);
                double climb = Vector3d.Dot(Vehicle.Velocity, Vehicle.Position.Normalized);
                if (flight.Altitude > InterfaceAltitude + 1000 && climb > 0)
                {
                    climbedOut = true;
                    break;
                }

                if (double.IsNaN(AngleOfAttackAt60) && flight.Altitude < 60_000)
                {
                    Sim.EntryReadouts.TryGet(Vehicle.Id, out EntryReadout entry);
                    AngleOfAttackAt60 = entry.AngleOfAttack;
                    BankAt60 = entry.Bank;
                }

                if (double.IsNaN(TimeTo8Km) && flight.Altitude < 8_000)
                {
                    TimeTo8Km = Sim.Universe.Time - StartTime;
                    SpeedAt8Km = flight.AirSpeed;
                }

                int count = Sim.ParachuteReadouts.Read(Vehicle.Id, chutes, out _);
                for (int k = 0; k < count; k++)
                {
                    bool out_ = chutes[k].State != ParachuteCanopyState.Packed;
                    if (out_ && k == 0 && double.IsNaN(DrogueTime))
                    {
                        DrogueTime = Sim.Universe.Time - StartTime;
                        DrogueAltitude = flight.Altitude;
                        DrogueSpeed = flight.AirSpeed;
                    }

                    if (out_ && k == 1 && double.IsNaN(MainTime))
                    {
                        MainTime = Sim.Universe.Time - StartTime;
                        MainAltitude = flight.Altitude;
                        MainSpeed = flight.AirSpeed;
                    }
                }

                if (flight.Altitude < 50)
                {
                    RateNearGround = System.Math.Max(RateNearGround, Vehicle.AngularVelocity.Magnitude);
                }

                if (!double.IsNaN(DrogueTime))
                {
                    PeakChuteAcceleration = System.Math.Max(PeakChuteAcceleration, Vehicle.ProperAcceleration.Magnitude);
                }
            }

            SkippedOut = climbedOut;
            EndTime = Sim.Universe.Time - StartTime;
            End = Sim.Frames.ToGeodetic(Vehicle.ReferenceBody, Vehicle.Position, Sim.Universe.Time);
            return this;
        }

        /// <summary>The ground range from the interface point to where it ended, m.</summary>
        public double Range
        {
            get
            {
                double sinLat = System.Math.Sin(0.5 * (End.Latitude - Start.Latitude));
                double sinLon = System.Math.Sin(0.5 * MathD.WrapPi(End.Longitude - Start.Longitude));
                double h = sinLat * sinLat + System.Math.Cos(Start.Latitude) * System.Math.Cos(End.Latitude) * sinLon * sinLon;
                return 2 * System.Math.Asin(System.Math.Min(1, System.Math.Sqrt(h))) * TestBodies.EarthRadius;
            }
        }

        /// <summary>The heat shield's state (null without one).</summary>
        public HeatShieldModuleState Shield
        {
            get
            {
                foreach (VehicleState vehicle in Sim.Universe.Vehicles)
                {
                    int i = vehicle.IndexOfPart(TestLv9.HeatShield);
                    if (i >= 0 && vehicle.IndexOfPart(TestLv9.Capsule1) >= 0)
                    {
                        foreach (IPartModuleState module in vehicle.Parts[i].Modules)
                        {
                            if (module is HeatShieldModuleState state)
                            {
                                return state;
                            }
                        }
                    }
                }

                return null;
            }
        }

        public string Report()
        {
            EntryRecord record = Vehicle.Entry;
            TouchdownReport touchdown = Vehicle.Touchdown.LastReport;
            HeatShieldModuleState shield = Shield;
            var text = new StringBuilder();
            text.AppendLine($"bank {Bank * MathD.RadiansToDegrees:F0}°: end {Vehicle.Situation} after {EndTime:F0} s, skip-out {SkippedOut}, range {Range / 1000:F0} km");
            text.AppendLine($"  peak g {record.PeakAcceleration / G0:F2} at {record.PeakAccelerationAltitude / 1000:F1} km (EI + {record.PeakAccelerationTime - StartTime:F0} s)");
            text.AppendLine($"  peak flux {record.PeakFlux / 1e6:F3} MW/m² at {record.PeakFluxAltitude / 1000:F1} km (convective {record.PeakConvectiveFlux / 1e6:F3}, radiative {record.PeakRadiativeFlux / 1e6:F3}), load {record.HeatLoad / 1e7:F2} kJ/cm² (convective {(record.HeatLoad - record.RadiativeHeatLoad) / 1e7:F2}, radiative {record.RadiativeHeatLoad / 1e7:F2})");
            if (shield != null)
            {
                text.AppendLine($"  ablator used {shield.AblatorUsed:F1} kg, shield peak {shield.PeakFlux / 1e6:F3} MW/m², load {shield.HeatLoad / 1e7:F2} kJ/cm²");
            }

            text.AppendLine($"  at 60 km: α {AngleOfAttackAt60 * MathD.RadiansToDegrees:F2}°, bank {BankAt60 * MathD.RadiansToDegrees:F1}°; 8 km at EI + {TimeTo8Km:F0} s, {SpeedAt8Km:F0} m/s");
            text.AppendLine($"  drogues EI + {DrogueTime:F0} s at {DrogueAltitude:F0} m, {DrogueSpeed:F1} m/s; mains EI + {MainTime:F0} s at {MainAltitude:F0} m, {MainSpeed:F1} m/s; chute peak {PeakChuteAcceleration / G0:F2} g; ω in the last 50 m ≤ {RateNearGround:F3} rad/s");
            if (touchdown != null)
            {
                text.AppendLine($"  touchdown {touchdown.Surface} {touchdown.Outcome}: sink {touchdown.SinkRate:F2} m/s, horizontal {touchdown.HorizontalSpeed:F2} m/s at " +
                                $"{touchdown.Location.Latitude * MathD.RadiansToDegrees:F2}, {touchdown.Location.Longitude * MathD.RadiansToDegrees:F2}");
            }

            foreach (object e in Sim.Events.All)
            {
                if (e is Spatium.Core.Simulation.PartBroken b)
                {
                    text.AppendLine($"  broken at EI + {b.Time - StartTime:F1} s: part {b.PartInstanceId} {b.Component} {b.Load:F0} / {b.Limit:F0}");
                }
                else if (e is Spatium.Core.Simulation.VehicleDestroyed d)
                {
                    text.AppendLine($"  destroyed at EI + {d.Time - StartTime:F1} s: {d.Vehicle} {d.Cause} {d.ImpactSpeed:F2} m/s");
                }
                else if (e is Spatium.Core.Simulation.TouchedDown t)
                {
                    text.AppendLine($"  touched down at EI + {t.Time - StartTime:F1} s: {t.Vehicle} {t.Speed:F2} m/s");
                }
            }

            foreach (VehicleState vehicle in Sim.Universe.Vehicles)
            {
                text.Append($"  vehicle {vehicle.Id} {vehicle.Situation}, parts");
                foreach (PartState part in vehicle.Parts)
                {
                    text.Append($" {part.InstanceId}:{part.DefinitionId}:{part.Temperature:F0}K");
                }

                GeodeticCoordinate at = Sim.Frames.ToGeodetic(vehicle.ReferenceBody, vehicle.Position, Sim.Universe.Time);
                text.AppendLine($", altitude {at.Altitude:F1} m, speed {vehicle.Velocity.Magnitude:F2} m/s, touching {vehicle.Touchdown.Touching}");
            }

            return text.ToString();
        }
    }
}
