using System.Collections.Generic;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// The analytic entry world of the M5 brief §H references: a flat (R = 10⁷ km), non-rotating, weightless body under an isothermal
    /// exponential atmosphere ρ = ρ₀·e^(−h/H), ρ₀ 1.225 kg/m³, H 7,200 m (Allen &amp; Eggers' assumptions), Earth air's Sutton–Graves
    /// constant; and a ballistic probe — one part whose −Z end is a heat shield of nose radius 1 m with a constant C_d, no other aero
    /// term — sized to a chosen ballistic coefficient.
    /// </summary>
    public static class EntryTestWorld
    {
        public const double SurfaceDensity = 1.225, ScaleHeight = 7200, Temperature = 250, Radius = 1e10;
        public const string ProbeId = "probe";

        /// <summary>The probe's radius, m, and its shield's sphere depth (calibres): R_n = 1.25 × 0.8 m = 1 m.</summary>
        public const double ProbeRadius = 0.4, ProbeSphereDepth = 1.25;

        /// <summary>The probe's ablator, kg.</summary>
        public const double ProbeAblator = 10;

        public static readonly BodyId Body = TestBodies.Earth;

        /// <summary>The world, flying <paramref name="parts"/> (the probe's by default).</summary>
        public static TestSimulation Create(PartCatalog parts = null)
        {
            var body = new CelestialBodyDefinition(Body, "Flat", BodyId.None, 1.0, Radius, 1e30, 0, Vector3d.UnitZ, default, TestBodies.EarthAtmosphere());
            var catalog = new BodyCatalog(new[] { body });
            return new TestSimulation(new PointMassGravity(0), new ExponentialAtmosphere(), new VacuumAmbient(), new NoTerrain(),
                parts ?? Probe(600, 3e7, ProbeAblator), null, catalog);
        }

        /// <summary>
        /// The probe at ballistic coefficient <paramref name="beta"/> (kg/m², C_d 1 on its 0.503 m² face; its ablator counted in the mass),
        /// heat of ablation <paramref name="ablationHeat"/> and ablator <paramref name="ablator"/> kg.
        /// </summary>
        public static PartCatalog Probe(double beta, double ablationHeat, double ablator)
        {
            var one = new MachTable(new[] { 0.0, 100.0 }, new[] { 1.0, 1.0 });
            var none = new MachTable(new[] { 0.0, 100.0 }, new[] { 0.0, 0.0 });
            var aero = new AeroCoefficients(new AeroEnd(none), new AeroEnd(one, 0, AeroCoefficients.ConeCentreOfPressure, ProbeSphereDepth, AeroCoefficients.HeatShieldWakeAngle),
                none, 0, 0, 0);
            double mass = beta * System.Math.PI * ProbeRadius * ProbeRadius;
            var ablatorId = new ResourceId("ablator");
            var probe = new PartDefinition(ProbeId, "Probe", mass - ablator, ProbeRadius, 0.5, Vector3d.Zero, new AttachNodeDefinition[0],
                new IPartModuleDefinition[] { new TankModuleDefinition(ablatorId, ablator, 0), new HeatShieldModuleDefinition(ablatorId, 3300, ablationHeat) }, aero);
            return new PartCatalog(new[] { probe });
        }

        /// <summary>The probe flying shield first along <paramref name="velocity"/> at <paramref name="altitude"/> above the pole.</summary>
        public static VehicleState Launch(TestSimulation sim, double altitude, Vector3d velocity)
        {
            var blueprint = new VehicleBlueprint("probe", new List<PartPlacement> { new PartPlacement(1, ProbeId, -1, "", "", Vector3d.Zero, QuaternionD.Identity) },
                new BlueprintStage[0]);
            QuaternionD attitude = QuaternionD.FromTo(Vector3d.UnitZ, -velocity.Normalized);
            return sim.Spawn(blueprint, new Vector3d(0, 0, Radius + altitude), velocity, attitude, Situation.Flying);
        }

        /// <summary>ρ = ρ₀·e^(−h/H) below 300 km (vacuum above), isothermal at <see cref="Temperature"/>.</summary>
        public sealed class ExponentialAtmosphere : IAtmosphereModel
        {
            public AtmosphereSample At(BodyId body, double altitude)
            {
                if (!(altitude < 300_000))
                {
                    return AtmosphereSample.Vacuum;
                }

                double density = SurfaceDensity * System.Math.Exp(-altitude / ScaleHeight);
                return new AtmosphereSample(density, density * 287.05 * Temperature, Temperature, System.Math.Sqrt(1.4 * 287.05 * Temperature));
            }
        }
    }
}
