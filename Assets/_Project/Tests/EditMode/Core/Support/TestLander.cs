using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// Test data: a lander for the contact tests (brief §D's reference: 28.87 t, legs k 100 kN/m, c 37.5 kN·s/m, stroke 0.7 m)
    /// — a core cylinder at the vehicle origin, an optional ballast block above it (raises the centre of mass), an optional
    /// engine with a tank, and four legs at 45°, 135°, 225°, 315° whose pads sit <see cref="PadRadius"/> from the axis and
    /// <see cref="PadDepth"/> below the origin. Test data, not a second home for game tunables.
    /// </summary>
    public static class TestLander
    {
        public const double Mass = 28870;            // brief §D: the lander at touchdown, kg
        public const double LegMass = 50;
        public const double LegStiffness = 1.0e5, LegDamping = 3.75e4, LegStroke = 0.7, LegMaxLoad = 1.5e5, LegDeployTime = 10;
        public const double PadRadius = 3.5;
        public const double PadDepth = 3.0;          // pads below the vehicle origin, m
        public const double CoreRadius = 2.0, CoreLength = 3.0;

        /// <summary>Where a leg part sits (its hinge) relative to the axis and the origin.</summary>
        const double HingeRadius = 2.0, HingeZ = -1.0;

        public const int Core = 0, Ballast = 9, Engine = 10, Tank = 11;

        /// <summary>The pads' angles about the vehicle +Z, rad.</summary>
        public static readonly double[] LegAngles = { 0.25 * System.Math.PI, 0.75 * System.Math.PI, 1.25 * System.Math.PI, 1.75 * System.Math.PI };

        static readonly StructuralLimits Strong = new StructuralLimits(1e9, 1e9, 1e9, 1e9, 1e9);

        public static IEnumerable<PartDefinition> Definitions(double coreMass, double ballastMass, double legStiffness, double legDamping)
        {
            yield return new PartDefinition("lander-core", "Lander core", coreMass, CoreRadius, CoreLength, Vector3d.Zero, null, null, null, Strong);
            yield return new PartDefinition("lander-ballast", "Ballast", ballastMass, 1.0, 1.0, Vector3d.Zero, null, null, null, Strong);
            yield return new PartDefinition("lander-leg", "Test leg", LegMass, 0.2, 0.4, Vector3d.Zero, null,
                new IPartModuleDefinition[]
                {
                    new LandingLegModuleDefinition(legStiffness, legDamping, LegStroke,
                        new Vector3d(PadRadius - HingeRadius, 0, -PadDepth - HingeZ), new Vector3d(0.7171, 0, -0.697), LegDeployTime, LegMaxLoad),
                }, null, Strong);
        }

        /// <summary>
        /// The lander's catalog: total <see cref="Mass"/> with four legs, <paramref name="ballastMass"/> of it in the ballast block;
        /// the brief's legs unless others are given.
        /// </summary>
        public static PartCatalog Catalog(double ballastMass = 0, double legStiffness = LegStiffness, double legDamping = LegDamping)
        {
            var parts = new List<PartDefinition>(Definitions(Mass - 4 * LegMass - System.Math.Max(ballastMass, 1), System.Math.Max(ballastMass, 1),
                legStiffness, legDamping));
            parts.AddRange(TestParts.Definitions());
            return new PartCatalog(parts);
        }

        /// <summary>The blueprint: core, ballast at <paramref name="ballastHeight"/> above the origin, four legs.</summary>
        public static VehicleBlueprint Blueprint(double ballastHeight) => Build(ballastHeight, LegAngles, false);

        /// <summary>Two legs only, on opposite sides (0° and 180°): balanced until disturbed, so the drop is 1-DOF on two struts.</summary>
        public static VehicleBlueprint TwoLegged() => Build(0, new[] { 0.0, System.Math.PI }, false);

        /// <summary><see cref="Blueprint"/> with a tank and the upper engine on top (one stage igniting it): T/W ≈ 1.9 on the Moon.</summary>
        public static VehicleBlueprint Powered(double ballastHeight) => Build(ballastHeight, LegAngles, true);

        static VehicleBlueprint Build(double ballastHeight, double[] legAngles, bool withEngine)
        {
            var parts = new List<PartPlacement>
            {
                new PartPlacement(Core, "lander-core", -1, null, null, Vector3d.Zero, QuaternionD.Identity),
                new PartPlacement(Ballast, "lander-ballast", Core, null, null, new Vector3d(0, 0, ballastHeight), QuaternionD.Identity),
            };
            for (int i = 0; i < legAngles.Length; i++)
            {
                double a = legAngles[i];
                parts.Add(new PartPlacement(1 + i, "lander-leg", Core, null, null,
                    new Vector3d(HingeRadius * System.Math.Cos(a), HingeRadius * System.Math.Sin(a), HingeZ), QuaternionD.AxisAngle(Vector3d.UnitZ, a)));
            }

            var stages = new List<BlueprintStage>();
            if (withEngine)
            {
                parts.Add(new PartPlacement(Tank, "tank-s2", Core, null, null, new Vector3d(0, 0, 3.5), QuaternionD.Identity));
                parts.Add(new PartPlacement(Engine, "engine-s2", Tank, null, null, new Vector3d(0, 0, 0.5), QuaternionD.Identity));
                stages.Add(new BlueprintStage(new[] { Engine }));
            }

            return new VehicleBlueprint("Test lander", parts, stages);
        }

        /// <summary>
        /// Places <paramref name="blueprint"/> over the place <paramref name="site"/> of <paramref name="body"/> with its +Z along
        /// the body-fixed unit <paramref name="up"/> (the ground's normal there), the pads <paramref name="clearance"/> above the
        /// plane through the site normal to it, moving at <paramref name="velocity"/> relative to the ground (BCI), co-rotating;
        /// legs deployed.
        /// </summary>
        public static VehicleState Place(TestSimulation sim, VehicleBlueprint blueprint, BodyId body, GeodeticCoordinate site, QuaternionD attitudeInLocal,
            double clearance, Vector3d velocity)
        {
            double time = sim.Universe.Time;
            QuaternionD local = sim.Frames.LocalFrameToInertial(body, site, time);
            QuaternionD attitude = (local * attitudeInLocal).Normalized;
            Vector3d ground = sim.Frames.SurfacePosition(body, site, time);
            Vector3d normal = attitude.Rotate(Vector3d.UnitZ);
            Vector3d origin = ground + normal * (PadDepth + clearance);
            Vector3d omega = attitude.Inverse.Rotate(sim.Frames.AngularVelocity(body));
            VehicleState vehicle = sim.Factory.Create(blueprint, new VehiclePlacement(body,
                new StateVector(origin, sim.Frames.RotationVelocityAt(body, origin) + velocity), attitude, omega, Situation.Flying));
            sim.Gear.Deploy(vehicle, time - 2 * LegDeployTime);
            return vehicle;
        }
    }
}
