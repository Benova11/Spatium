using System.Collections.Generic;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;
using static Spatium.EditorTools.Content.VehicleContentBuilder;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The lunar mission's parts (reference-mission spec §3.1, rows 10–26; ADR-0023): the 9 m launcher family and the
    /// spacecraft. Dry masses, propellant, engines and decouplers are the spec's; sizes and nodes come from the art import.
    /// <list type="bullet">
    /// <item><b>Propellant.</b> A 9 m tank section is a barrel segment of a stage-long tank (the stage's domes sit in its
    /// thrust structure and interstage), so it holds its barrel volume at the spec's 95 % fill: π·4.5²·8 m³ × 0.95 ×
    /// 832.6 kg/m³ = 402.6 t (<c>TankGeometry</c>'s per-tank domes would cut it to 302 t and count domes a stage has once).
    /// The lander's four tanks (54 m³) and the service stage's are internal: their masses are the spec's, and they are not
    /// the parts' outer walls, so they preload no barrel (ullage pressure 0 for the structure rule).</item>
    /// <item><b>Fixed masses.</b> What no module consumes yet rides in the dry mass: the service stage's 400 kg of RCS
    /// propellant and 176 kg of consumables, the capsule's 60 kg of RCS propellant and 15 kg reserve (spec §2.3). The heat
    /// shield's 170 kg of ablator is a tank the shield burns (M5 T3).</item>
    /// <item><b>Legs</b> carry their shock strut and pad from the art sidecar (<see cref="LegMechanismSidecar"/>).</item>
    /// <item><b>Behaviour still to come</b> (mass, nodes, aero and structure only): solar wings and the
    /// antenna (power, comms, deploy), the RCS quads' and the capsule's propellant use and translation (their attitude torque is modelled)
    /// and life support. The folded appendages fly as <see cref="AeroShapeTable.Stowed"/>. The heat shield ablates and the capsule's
    /// parachutes fly (M5 T3: <see cref="Capsule"/>).</item>
    /// <item><b>Joints.</b> Every load-carrying part is sized to a design compression, the builders' one
    /// <see cref="VehicleContentBuilder.SizingMargin"/> × the load it carries in its sizing case (<see cref="SizingLoad"/>).</item>
    /// </list>
    /// </summary>
    public static class LunarCatalogueBuilder
    {
        const double G0 = Spatium.Core.Math.PhysicalConstants.StandardGravity;

        /// <summary>The ascent's acceleration limit the joints are sized at, g: LV-9's own (it throttles to hold it).</summary>
        const double SizingG = Lv9ContentBuilder.MaxAccelerationG;

        /// <summary>The first stage's engines (the 9 m thrust structure's positions, rings of 4, 12 and 18).</summary>
        public const int FirstStageEngines = 34;

        /// <summary>The heavy methalox engine: vacuum thrust, N, and Isp in vacuum and at sea level, s.</summary>
        public const double HeavyEngineThrust = 2.60e6, HeavyEngineVacuumIsp = 350, HeavyEngineSeaLevelIsp = 327;

        /// <summary>The 9 m stage barrel's radius, m.</summary>
        const double NineMetreRadius = 4.5;

        /// <summary>The spec's fill of a stacked tank section (§2.2: 95 %).</summary>
        const double SectionFill = 0.95;

        /// <summary>Methalox bulk density at O/F 3.6, kg/m³ (LOX 1141, CH4 422).</summary>
        const double BulkDensity = 832.6;

        /// <summary>Sizing loads, N: the equivalent axial load of each part's sizing case.</summary>
        public static class SizingLoad
        {
            /// <summary>The 9 m tank section: first-stage vacuum thrust, 34 × 2.60 MN = 88.4 MN, through the lowest tank.</summary>
            public const double NineMetreTank = FirstStageEngines * HeavyEngineThrust;

            /// <summary>
            /// The first/second-stage joint (interstage, second-stage thrust structure): the 1,600 t above it at 4 g at the end
            /// of the first-stage burn (spec §3.2 class A: 63 MN).
            /// </summary>
            public const double StageJoint = 1.6e6 * SizingG * G0;

            /// <summary>
            /// The third stage's joints (the 9 → 3.7 m adapter, the 6 m tank at its base): the flown peak, 11.8 MN equivalent —
            /// 270 t above them (third stage, spacecraft, shroud) at 4 g at second-stage cut-off (10.6 MN) with the closed loop's
            /// steering bending (up to 8.4 MN·m). Sized at the bare 10.6 MN the stock LV-9 flew to 74 % of failure, over its
            /// design limit (Sprint 3 T7; LongRun <c>Lv9MissionTests</c>).
            /// </summary>
            public const double ThirdStage = 11.8e6;

            /// <summary>
            /// The spacecraft's base (decoupler, descent stage): the flown peak, 3.3 MN equivalent at second-stage cut-off — the
            /// 67.75 t stack at 4 g (2.66 MN) with 0.75 MN·m of steering bending (spec §3.2 class C: 3.5 MN failure).
            /// </summary>
            public const double Spacecraft = 3.3e6;

            /// <summary>The shroud: its own 6 t at 4 g plus ≈ 0.5 MN of max-Q pressure on its 16 m² shoulder.</summary>
            public const double Shroud = 6e3 * SizingG * G0 + 0.48e6;

            /// <summary>
            /// The service stage: the flown peak, 0.85 MN equivalent at second-stage cut-off — the return stage and capsule
            /// above the descent stage, 19.5 t at 4 g (0.77 MN), with 0.12 MN·m of steering bending.
            /// </summary>
            public const double Service = 0.85e6;

            /// <summary>Capsule and heat shield: 3.9 t at a 15 g splashdown (spec §3.2 class D).</summary>
            public const double Capsule = 3.9e3 * 15 * G0;
        }

        /// <summary>
        /// The capsule's entry and recovery data (M5 brief §D–§F; the home of these numbers — the test mirror <c>TestLv9</c> copies them).
        /// </summary>
        public static class Capsule
        {
            /// <summary>
            /// The capsule part's centre of mass along its axis, m (−0.70: toward the shield, x_cg ≈ 0.74 m = 0.30 D from the shield
            /// face for the capsule and shield together; Apollo 0.26–0.3 D (U); M5 brief §D).
            /// </summary>
            public const double AxialCentreOfMass = -0.70 * 3325 / Dry;

            /// <summary>
            /// The capsule part's lateral centre-of-mass offset, m (+Y): 0.0914 m on the part puts the capsule-and-shield's 0.078 m
            /// (× 3,895/3,325 kg), the trim z_cg = (R_s − x_cg)·k·tan α_t for α_t = 20°, L/D 0.325 (M5 brief §D). The lift points to +Y.
            /// </summary>
            public const double LateralCentreOfMass = 0.0914 * 3325 / Dry;

            /// <summary>
            /// The capsule's dry mass, kg (M6): 3,325 less its 60 kg of RCS propellant (now in tanks on its axis) plus the brief's 3.2 kg of LiOH; the
            /// centres of mass above move so the loaded capsule's stays at −0.70 / 0.0914 m (3,325 kg): the trim unchanged.
            /// </summary>
            public const double Dry = 3250 + 60 + 15 - LivingVehicleContent.CapsuleRcs + LivingVehicleContent.CapsuleLiOH;

            /// <summary>
            /// The crew's sustained acceleration limit, g₀, and how long it may be exceeded, s (UX return-and-entry §20.1: 12 g sustained,
            /// producer default; a spike shorter than the tolerance — a canopy's snatch — does not count).
            /// </summary>
            public const double CrewLimitG = 12, CrewLimitTolerance = 1;

            /// <summary>The ablator resource and its mass on the shield, kg (spec §2.3: 170 kg).</summary>
            public const string Ablator = "ablator";

            public const double AblatorMass = 170;

            /// <summary>The shield's surface limit, K, and effective heat of ablation, J/kg (RM: 3,300 K, 30 MJ/kg; M5 brief §E).</summary>
            public const double ShieldMaxTemperature = 3300, HeatOfAblation = 3e7;

            /// <summary>The risers' attach point: the capsule's apex, m (part frame; the capsule is 2.4 m long).</summary>
            public const double RiserAttachZ = 1.2;

            /// <summary>
            /// Two drogues, D₀ 4.0 m, C_D 0.55 (C_D·S 6.91 m² each, 13.8 m² the pair): q ≤ 10 kPa, Mach ≤ 0.9, below 10 km; reefed to
            /// 40 % for 6 s; deployed at 7 km by the barometric rule (M5 brief §F; RM).
            /// </summary>
            public static ParachuteModuleData Drogues() => new ParachuteModuleData
            {
                setName = "Drogue", order = 0, canopies = 2, dragAreaPerCanopy = 0.55 * System.Math.PI * 2.0 * 2.0, nominalDiameter = 4.0,
                fillConstant = 8, reefFraction = 0.40, reefDuration = 6, maxDynamicPressure = 10_000, maxMach = 0.9, minAltitude = 0,
                maxAltitude = 10_000, autoDeployAltitude = 7_000, attachZ = RiserAttachZ,
            };

            /// <summary>
            /// Three mains, D₀ 21.3 m, cluster C_D 0.78 (C_D·S 277.9 m² each, 834 m² the three): q ≤ 4 kPa, Mach ≤ 0.9 (U), from 2 km to
            /// 10 km; reefed to 10 % for 8 s; deployed at 3 km (M5 brief §F; Apollo's mains were reefed (U)).
            /// </summary>
            public static ParachuteModuleData Mains() => new ParachuteModuleData
            {
                setName = "Main", order = 1, canopies = 3, dragAreaPerCanopy = 0.78 * System.Math.PI * 10.65 * 10.65, nominalDiameter = 21.3,
                fillConstant = 8, reefFraction = 0.10, reefDuration = 8, maxDynamicPressure = 4_000, maxMach = 0.9, minAltitude = 2_000,
                maxAltitude = 10_000, autoDeployAltitude = 3_000, attachZ = RiserAttachZ,
            };

            /// <summary>
            /// The capsule's hull limits (M5 brief §G, (U)): on land hard above 4 m/s, destroyed above 9 m/s (Soyuz fires soft-landing
            /// rockets to cut ~7 m/s to ~2 m/s); on water hard above 11 m/s (Apollo ≈ 9–10.5 m/s under its mains), destroyed above 15.
            /// </summary>
            public static HullImpactModuleData Hull() => new HullImpactModuleData
            {
                landHardSpeed = 4, landDestructionSpeed = 9, waterHardSpeed = 11, waterDestructionSpeed = 15,
            };
        }

        /// <summary>A part's centre of mass, m, part frame — authored when the part is created or forced, like its other data.</summary>
        static PartAsset Centred(PartAsset part, double x, double y, double z)
        {
            if (ContentUtil.Force || (part.CentreOfMassX == 0 && part.CentreOfMassY == 0 && part.CentreOfMassZ == 0))
            {
                part.EditorSetCentreOfMass(x, y, z);
                EditorUtility.SetDirty(part);
            }

            return part;
        }

        /// <summary>Design compressions (failure in compression), N: <see cref="VehicleContentBuilder.SizingMargin"/> × <see cref="SizingLoad"/>.</summary>
        public static class DesignCompression
        {
            public const double NineMetreTank = SizingMargin * SizingLoad.NineMetreTank, StageJoint = SizingMargin * SizingLoad.StageJoint,
                ThirdStage = SizingMargin * SizingLoad.ThirdStage, Spacecraft = SizingMargin * SizingLoad.Spacecraft,
                Shroud = SizingMargin * SizingLoad.Shroud, Service = SizingMargin * SizingLoad.Service, Capsule = SizingMargin * SizingLoad.Capsule;
        }

        /// <summary>
        /// The second stage's attitude thrusters (M5 brief finding 8): four blocks of 2 kN nozzles on the 9 m aft skirt (r 4.5 m,
        /// the thrust structure's aft face). Torque from geometry: roll 4·2·4.5 = 36 kN·m; pitch/yaw 2·2·(4.5 + L) with L the skirt's
        /// distance from the centre of mass — ≈ 40 m on the post-ascent stack, ≈ 180 kN·m: a 90° turn of the 373 t stack in
        /// ≈ 2.5 min.
        /// </summary>
        internal static AttitudeThrusterModuleData SecondStageThrusters =>
            LivingVehicleContent.Thrusters(4, 2000, NineMetreRadius, -2.25, Spatium.Core.Vehicles.SupplyOrder.Primary);

        /// <summary>One RCS quad: a single block of 220 N nozzles at the quad's own position (radius 0 on its part).</summary>
        internal static AttitudeThrusterModuleData QuadThrusters => LivingVehicleContent.Thrusters(1, 220, 0, 0, Spatium.Core.Vehicles.SupplyOrder.Primary);


        /// <summary>Methalox in one 9 m tank section, kg.</summary>
        public static double NineMetreSectionPropellant => System.Math.PI * NineMetreRadius * NineMetreRadius * 8.0 * SectionFill * BulkDensity;

        /// <summary>A number for a description (invariant culture), so a description quotes the value its part is built from.</summary>
        static string Number(double value, string format) => value.ToString(format, System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The part assets (created or, with <c>-forceContent</c>, re-authored), for the part library.</summary>
        public static List<PartAsset> Parts()
        {
            const double h = 1.0; // placeholder sizes: the art import measures every one of these parts
            return new List<PartAsset>
            {
                Described(Part("tank_9m_l8", "Propellant tank 9 m × 8 m", "tank", 26500, 4.5, 8.0, Stack(8.0, 9.0, 9.0),
                        Methalox(NineMetreSectionPropellant), designCompression: DesignCompression.NineMetreTank),
                    "Stainless-steel methalox tank section of the 9.0 m launcher family, 8 m long: " + Number(NineMetreSectionPropellant / 1000, "0.0")
                    + " t of LOX and methane at 2.5 bar. Stacked sections form one stage-long tank."),
                Described(Part("mount_9m_34", "Thrust structure, 34 engines", "structure", 14000, 4.5, 4.5, Stack(4.5, 9.0, 9.0),
                        new List<PartModuleData> { new LaunchClampModuleData() }),
                    "First-stage aft section of the 9 m family: " + FirstStageEngines
                    + " engine positions in rings of 4, 12 and 18, an aft heat shield and eight hold-down lugs that clamp the vehicle to the pad until release."),
                Described(Part("mount_9m_7", "Thrust structure, 7 engines", "structure", 8000, 4.5, 4.5, Stack(4.5, 9.0, 9.0),
                        With(new List<PartModuleData> { SecondStageThrusters }, LivingVehicleContent.RcsTanks(LivingVehicleContent.S2Rcs)), designCompression: DesignCompression.StageJoint),
                    "Second-stage thrust structure of the 9 m family: the first stage's aft section without its hold-downs, carrying seven engines on its inner positions (the four centre engines and three of the middle ring), and the stage's attitude control: four blocks of "
                    + Number(SecondStageThrusters.thrustPerNozzle / 1000, "0") + " kN thrusters on the aft skirt."),
                Described(Part("engine_heavy", "Heavy methalox engine", "engine", 1700, h, 3.1, Stack(3.1, 1.25, 0),
                        new List<PartModuleData> { Engine(HeavyEngineThrust, HeavyEngineVacuumIsp, HeavyEngineSeaLevelIsp, 0.40, 6, 1, 3.0) }),
                    "Full-flow staged-combustion methalox engine: " + Number(HeavyEngineThrust / 1e6, "0.00") + " MN in vacuum ("
                    + Number(HeavyEngineThrust * HeavyEngineSeaLevelIsp / HeavyEngineVacuumIsp / 1e6, "0.00") + " MN at sea level), Isp "
                    + Number(HeavyEngineVacuumIsp, "0") + " s vacuum / " + Number(HeavyEngineSeaLevelIsp, "0")
                    + " s sea level, throttle 40–100 %, gimbal ±6°, two ignitions."),
                Described(Part("interstage_9m", "Interstage 9 m", "decoupler", 8000, 4.5, 7.0, Stack(7.0, 9.0, 9.0),
                        new List<PartModuleData> { new DecouplerModuleData { ejectionImpulse = 1.0e6, staysWithParent = false } },
                        designCompression: DesignCompression.StageJoint),
                    "7 m interstage between the first and second stages, vented for the second stage's exhaust. Separates at its top ring and falls away with the first stage."),
                Described(Part("adapter_9m_3m7", "Adapter 9 m to 3.7 m", "decoupler", 5000, 4.5, 7.0, Stack(7.0, 3.7, 9.0),
                        new List<PartModuleData> { new DecouplerModuleData { ejectionImpulse = 1.5e5, staysWithParent = false } },
                        AeroShapeTable.ConicalTransition, DesignCompression.ThirdStage, narrowDiameter: 3.7),
                    "Conical 7 m adapter from the 9.0 m second stage to the 3.7 m third stage, enclosing the third stage's vacuum engine. Separates at its narrow end and stays with the second stage."),
                Described(Part("fairing_lander_5m2", "Lander shroud 5.2 m", "structure", 6000, 2.6, 9.5, Stack(9.5, 3.7, 3.7),
                        new List<PartModuleData> { new DecouplerModuleData { ejectionImpulse = 2e4, staysWithParent = false } },
                        AeroShapeTable.ConicalTransition, DesignCompression.Shroud, narrowDiameter: 3.7),
                    "Hammerhead shroud, 9.5 m: a 3.7 m base ring, a 5.2 m barrel over the folded descent stage and an open top ring around the service stage. Jettisoned in one piece above the dense atmosphere."),
                Described(Part("decoupler_3m7", "Decoupler 3.7 m", "decoupler", 300, 1.85, 1.0, Stack(1.0, 3.7, 3.7),
                        new List<PartModuleData> { new DecouplerModuleData { ejectionImpulse = 3e4, staysWithParent = false } },
                        designCompression: DesignCompression.Spacecraft),
                    "1 m separation ring between the third stage and the spacecraft, enclosing the descent engine's bell. Fires a frangible band and eight springs; stays with the third stage."),
                Described(Part("lander_descent_3m7", "Descent stage", "lander", 4722, 2.5, 4.9, Stack(4.9, 3.7, 3.7),
                        With(Separable(Methalox(42772, 0), 5000), new List<PartModuleData> { LivingVehicleContent.LanderLoads() }), designCompression: DesignCompression.Spacecraft),
                    "Lunar descent stage: an octagonal frame 4.2 m across the flats with 42.8 t of methalox in four tanks, an engine bay, four leg hinges and landing radar. Stays on the Moon; the return stage lifts off its top deck."),
                Described(Part("engine_lander", "Lander engine", "engine", 280, h, 1.9, Stack(1.9, 1.25, 0),
                        new List<PartModuleData> { LanderEngine(Engine(150000, 355, 240, 0.20, 6, 9, 1.0)), LivingVehicleContent.EngineLoads() }),
                    "Throttleable methalox engine for landing and lunar ascent: 150 kN in vacuum, Isp 355 s, throttle 20–100 %, gimbal ±6°, ten ignitions. Flies on both the descent and the return stage."),
                Described(LegMechanismSidecar.WithLeg(Part("leg_lander", "Landing leg", "gear", 110, h, h, new List<AttachNodeData>(), new List<PartModuleData>(), AeroShapeTable.Stowed)),
                    "Deployable landing leg with a 0.7 m shock-absorbing stroke and a 0.9 m footpad; four give an 11 m footprint. Folded against the descent stage for launch; deploys in 10 s."),
                Described(Part("service_3m7", "Service and return stage", "service", 2368 + 176 + LivingVehicleContent.ServiceLiOHAdded, 1.85, 3.4, Stack(3.4, 2.5, 3.7),
                        With(Methalox(12228, 0), LivingVehicleContent.Service()), designCompression: DesignCompression.Service),
                    "Service and return stage, 3.7 m tapering to 2.5 m: 12.2 t of methalox for lunar ascent and the return burn, the crew's consumables, batteries and eight hard points for wings, antenna and RCS. Jettisoned before entry."),
                Described(Centred(Part("capsule_2m5", "Crew capsule", "command", Capsule.Dry, 1.25, 2.4, Stack(2.4, 1.25, 2.5),
                        With(new List<PartModuleData>
                        {
                            new CommandModuleData
                            {
                                torquePitch = 0, torqueYaw = 0, torqueRoll = 0, crewSeats = 2, controlPriority = 20,
                                crewLimitG = Capsule.CrewLimitG, crewLimitTolerance = Capsule.CrewLimitTolerance,
                            },
                            Capsule.Drogues(), Capsule.Mains(), Capsule.Hull(),
                        }, LivingVehicleContent.Capsule()),
                        AeroShapeTable.BluntNose, DesignCompression.Capsule), 0, Capsule.LateralCentreOfMass, Capsule.AxialCentreOfMass),
                    "Two-crew capsule, 2.5 m base: flight control, twelve 220 N RCS thrusters on 60 kg of MMH/NTO (sealed until separation), drogue and main parachutes, an entry trim of L/D 0.3, a 4.5 kWh battery, reserve oxygen, water and LiOH, and an omni antenna."),
                Described(Part("heatshield_2m5", "Heat shield 2.5 m", "heatshield", 400, 1.25, 0.3, Stack(0.3, 2.5, 2.5),
                        new List<PartModuleData>
                        {
                            new DecouplerModuleData { ejectionImpulse = 2000, staysWithParent = true },
                            new TankModuleData { resource = Capsule.Ablator, capacity = Capsule.AblatorMass, ullagePressure = 0 },
                            new HeatShieldModuleData { ablator = Capsule.Ablator, maxTemperature = Capsule.ShieldMaxTemperature, ablationHeat = Capsule.HeatOfAblation },
                        },
                        AeroShapeTable.HeatShield, DesignCompression.Capsule),
                    "Ablative heat shield, 2.5 m, nose radius 3.0 m, 170 kg of ablator. Separates the return stage from the capsule at its rim and stays on the capsule for entry."),
                Described(Part("solar_wing", "Solar wing", "power", 40, h, h, new List<AttachNodeData>(), new List<PartModuleData> { LivingVehicleContent.Wing() }, AeroShapeTable.Stowed),
                    "Deployable 6 m² solar wing on a tracking boom, 2.1 kW at 1 AU. Folded for launch and for main-engine burns: deployed, it is torn off above 0.5 g."),
                Described(Part("antenna_hga", "High-gain antenna", "comms", 25, h, h, new List<AttachNodeData>(),
                        new List<PartModuleData> { LivingVehicleContent.HighGain(), LivingVehicleContent.HighGainLoads() }, AeroShapeTable.Stowed),
                    "0.9 m S-band dish on a two-axis gimbal, 23.7 dBi, 20 W. Folded against its boom for launch; deployed, it is torn off above 1 g."),
                Described(Part("rcs_quad", "RCS quad", "rcs", 20, h, h, new List<AttachNodeData>(), new List<PartModuleData> { QuadThrusters }),
                    "Block of four 220 N thrusters fed from the host's MMH/NTO: two fire along the stage's axis, two across it. Four turn the spacecraft. (Translation: later milestone.)"),
            };
        }

        /// <summary><paramref name="modules"/> followed by <paramref name="more"/>.</summary>
        static List<PartModuleData> With(List<PartModuleData> modules, IEnumerable<PartModuleData> more)
        {
            modules.AddRange(more);
            return modules;
        }

        static PartAsset Described(PartAsset part, string description)
        {
            if (ContentUtil.Force || string.IsNullOrEmpty(part.Description))
            {
                part.EditorSetDescription(description);
                EditorUtility.SetDirty(part);
            }

            return part;
        }

        /// <summary><paramref name="modules"/> plus a separation plane at the part's top: the part leaves its parent with what hangs below it.</summary>
        static List<PartModuleData> Separable(List<PartModuleData> modules, double ejectionImpulse)
        {
            modules.Add(new DecouplerModuleData { ejectionImpulse = ejectionImpulse, staysWithParent = false });
            return modules;
        }
    
        /// <summary>
        /// The lander engine's plume: a short, low-expansion bell (its sea-level Isp is two thirds of its vacuum Isp) firing in
        /// vacuum is strongly under-expanded — its exhaust balloons into a wide, thin cone that barely shows against sunlit
        /// regolith (Apollo descent footage).
        /// </summary>
        static EngineModuleData LanderEngine(EngineModuleData engine)
        {
            engine.plumeVacuumExpansion = 7.0;
            engine.plumeVacuumIntensity = 0.02;
            return engine;
        }
    }
}
