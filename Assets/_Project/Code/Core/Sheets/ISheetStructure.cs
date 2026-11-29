using Spatium.Core.Structure;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Sheets
{
    /// <summary>What a part of a sheet's stack is there for (the builder assigns it; the structure rule's one table reads it).</summary>
    public enum SheetPartRole
    {
        /// <summary>The payload's carrier: its mass is the payload, so only its strength follows the load.</summary>
        Payload = 0,
        Fairing = 1,
        PayloadAdapter = 2,
        Tank = 3,

        /// <summary>A thrust structure.</summary>
        Mount = 4,
        Engine = 5,
        Interstage = 6,

        /// <summary>An adapter between two diameters.</summary>
        Transition = 7,
    }

    /// <summary>
    /// The load case of one part of a sheet's stack, as the builder reads it off the laid-out stack (SI; z along the stack, nose up):
    /// what it carries and where, so that <see cref="SheetStructureSettings"/>' rule has every term.
    /// </summary>
    public readonly struct SheetPartLoad
    {
        public SheetPartLoad(double massAbove, double momentAbove, double contents, double centreZ, double jointZ, double jointRadius, double topRadius,
            double bottomRadius, double shellLength, double noseZ, double noseRadius, double frontalRadius, double thrustBelow,
            double vehicleMass, double vehicleCentreZ, double baseZ)
        {
            VehicleMass = vehicleMass;
            VehicleCentreZ = vehicleCentreZ;
            BaseZ = baseZ;
            MassAbove = massAbove;
            MomentAbove = momentAbove;
            Contents = contents;
            CentreZ = centreZ;
            JointZ = jointZ;
            JointRadius = jointRadius;
            TopRadius = topRadius;
            BottomRadius = bottomRadius;
            ShellLength = shellLength;
            NoseZ = noseZ;
            NoseRadius = noseRadius;
            FrontalRadius = frontalRadius;
            ThrustBelow = thrustBelow;
        }

        /// <summary>The mass the part carries besides itself (every part above its lower joint, as loaded), kg.</summary>
        public double MassAbove { get; }

        /// <summary>Σ m·z of that mass, kg·m.</summary>
        public double MomentAbove { get; }

        /// <summary>The resources the part itself holds as loaded, kg.</summary>
        public double Contents { get; }

        /// <summary>The part's own centre of mass, m.</summary>
        public double CentreZ { get; }

        /// <summary>The part's lower joint (its base when nothing hangs below), m.</summary>
        public double JointZ { get; }

        /// <summary>The narrower of the part's stack joints' radii, m (the bending arm of the equivalent axial load).</summary>
        public double JointRadius { get; }

        /// <summary>The shell's radii at its top and bottom, m (a cylinder: equal; a transition: a frustum).</summary>
        public double TopRadius { get; }

        public double BottomRadius { get; }

        /// <summary>The shell's length along the stack, m.</summary>
        public double ShellLength { get; }

        /// <summary>The nose tip, m, and the nose's base radius, m (the slender-body normal force and its arm).</summary>
        public double NoseZ { get; }

        public double NoseRadius { get; }

        /// <summary>The largest radius at or above the part, m (the drag pressing on it).</summary>
        public double FrontalRadius { get; }

        /// <summary>The largest vacuum thrust of a stage at or below the part, N.</summary>
        public double ThrustBelow { get; }

        /// <summary>The whole vehicle on the pad on the stock parts' masses, kg, its centre of mass, m, and its base (the booster's thrust structure), m.</summary>
        public double VehicleMass { get; }

        public double VehicleCentreZ { get; }
        public double BaseZ { get; }
    }

    /// <summary>
    /// One part's sizing as a sheet's structure rule decided it (immutable, SI): what it carries, the loads the rule derived, the design
    /// compression and wall they give, and the mass that follows — beside the stock part's wall and mass.
    /// </summary>
    public sealed class SheetStructureEntry
    {
        public SheetStructureEntry(int instanceId, SheetPartRole role, string templateId, PartDefinition part, SheetPartLoad load, double peakLoad, double axialLoad,
            double bendingMoment, double designCompression, double wall, double stockWall, double stockDryMass)
        {
            InstanceId = instanceId;
            Role = role;
            TemplateId = templateId;
            Part = part;
            Load = load;
            PeakLoad = peakLoad;
            AxialLoad = axialLoad;
            BendingMoment = bendingMoment;
            DesignCompression = designCompression;
            Wall = wall;
            StockWall = stockWall;
            StockDryMass = stockDryMass;
        }

        public int InstanceId { get; }
        public SheetPartRole Role { get; }

        /// <summary>The catalogue part it was sized from (its shape, nodes, modules and art).</summary>
        public string TemplateId { get; }

        /// <summary>The part the design flies (the template itself when the rule left it alone).</summary>
        public PartDefinition Part { get; }

        public bool IsStock => string.Equals(Part.Id, TemplateId, System.StringComparison.Ordinal);
        public SheetPartLoad Load { get; }

        /// <summary>The peak-acceleration case's N_A, N, at the part's lower joint (the rule's, at the part's final mass).</summary>
        public double PeakLoad { get; }

        /// <summary>The max-q case's N_B, N, and B, N·m.</summary>
        public double AxialLoad { get; }

        public double BendingMoment { get; }

        /// <summary>N_d = margin × (max(N_A, N_B + 2B/r) − preload), N.</summary>
        public double DesignCompression { get; }

        /// <summary>The smeared wall the part flies and the stock part's, m.</summary>
        public double Wall { get; }

        public double StockWall { get; }
        public double DryMass => Part.DryMass;
        public double StockDryMass { get; }
    }

    /// <summary>
    /// How a sheet's parts get their structure (S7 T4): the catalogue part as it is, or one whose wall, joint limits and mass follow the
    /// load it carries. Interchangeable; the builder never asks which one it holds.
    /// </summary>
    public interface ISheetStructure
    {
        /// <summary>
        /// The part instance <paramref name="instanceId"/> flies in place of <paramref name="template"/> under <paramref name="load"/>:
        /// the template itself, or a copy named <paramref name="sizedId"/> with its own limits and dry mass. <paramref name="sizedId"/>
        /// is a working name inside one build: the builder renames the design's own parts under its design key once all are sized.
        /// </summary>
        SheetStructureEntry Size(int instanceId, SheetPartRole role, PartDefinition template, string sizedId, in SheetPartLoad load);
    }

    /// <summary>The catalogue parts as they are (what the spike's generator built: stock joints, whatever they carry).</summary>
    public sealed class StockSheetStructure : ISheetStructure
    {
        public SheetStructureEntry Size(int instanceId, SheetPartRole role, PartDefinition template, string sizedId, in SheetPartLoad load)
        {
            double wall = LoadSizedStructure.WallOf(template);
            return new SheetStructureEntry(instanceId, role, template.Id, template, load, 0, 0, 0, template.Structure.MaxCompression, wall, wall, template.DryMass);
        }
    }

    /// <summary>
    /// Structure that sizes to its load by <see cref="SheetStructureSettings"/>' rule. By role (the one table, <see cref="PolicyOf"/>):
    /// the fairing, payload adapter, interstages and transitions are always sized (thinner than stock when they carry less); tanks and
    /// thrust structures keep the stock part while its compression limit covers the design compression and are reinforced beyond; the
    /// payload's carrier gets the strength but keeps its mass (it is the payload); engines are left alone.
    /// </summary>
    public sealed class LoadSizedStructure : ISheetStructure
    {
        /// <summary>The fixed-point rounds of "the part carries its own mass" (it converges in two or three; a fixed count keeps it deterministic).</summary>
        const int Rounds = 8;

        /// <summary>The shortest arm the engines' trim force is taken on, m (a vehicle whose centre sits on its base).</summary>
        const double MinimumTrimArm = 1.0;

        enum Policy
        {
            AsIs,
            StrengthOnly,
            Resize,
            Reinforce,
        }

        readonly SheetStructureSettings _settings;

        public LoadSizedStructure(SheetStructureSettings settings)
        {
            _settings = settings ?? throw new System.ArgumentNullException(nameof(settings));
        }

        static Policy PolicyOf(SheetPartRole role) => role switch
        {
            SheetPartRole.Payload => Policy.StrengthOnly,
            SheetPartRole.Fairing => Policy.Resize,
            SheetPartRole.PayloadAdapter => Policy.Resize,
            SheetPartRole.Interstage => Policy.Resize,
            SheetPartRole.Transition => Policy.Resize,
            SheetPartRole.Tank => Policy.Reinforce,
            SheetPartRole.Mount => Policy.Reinforce,
            _ => Policy.AsIs,
        };

        public SheetStructureEntry Size(int instanceId, SheetPartRole role, PartDefinition template, string sizedId, in SheetPartLoad load)
        {
            Policy policy = PolicyOf(role);
            double radius = System.Math.Max(template.Radius, StructuralLimitRules.MinimumRadius);
            double stockWall = WallOf(template);
            double preload = template.Structure.PressurePreload;
            double mass = template.DryMass;
            Cases cases = Loads(load, mass, preload);
            if (policy == Policy.AsIs || (policy == Policy.Reinforce && cases.Design <= template.Structure.MaxCompression))
            {
                return new SheetStructureEntry(instanceId, role, template.Id, template, load, cases.Peak, cases.Axial, cases.Bending, cases.Design, stockWall, stockWall,
                    template.DryMass);
            }

            double pressure = StructuralLimitRules.UllagePressure(template.Modules);
            double wall = stockWall;
            for (int round = 0; round < Rounds; round++)
            {
                cases = Loads(load, mass, preload);
                wall = System.Math.Max(StructuralLimitRules.WallFor(radius, cases.Design, pressure), StructuralLimitRules.HoopWall(radius, pressure));
                if (policy == Policy.StrengthOnly)
                {
                    break;
                }

                mass = MassFor(template.DryMass, load, wall, stockWall);
            }

            StructuralLimits limits = StructuralLimitRules.ForDesignCompression(template.Radius, template.Length, template.Modules, cases.Design);
            var part = new PartDefinition(policy == Policy.StrengthOnly ? template.Id : sizedId, template.Name, mass, template.Radius, template.Length,
                template.CentreOfMassOffset, template.AttachNodes, template.Modules, template.Aero, limits, template.Thermal);
            return new SheetStructureEntry(instanceId, role, template.Id, part, load, cases.Peak, cases.Axial, cases.Bending, cases.Design, wall, stockWall, template.DryMass);
        }

        /// <summary>The rule's two cases at the part's lower joint, and the design compression they give.</summary>
        readonly struct Cases
        {
            public Cases(double peak, double axial, double bending, double design)
            {
                Peak = peak;
                Axial = axial;
                Bending = bending;
                Design = design;
            }

            public double Peak { get; }
            public double Axial { get; }
            public double Bending { get; }
            public double Design { get; }
        }

        /// <summary>The rule (<see cref="SheetStructureSettings"/>) for a part of dry mass <paramref name="dryMass"/> whose wall carries <paramref name="preload"/> N of pressure.</summary>
        Cases Loads(in SheetPartLoad load, double dryMass, double preload)
        {
            SheetStructureSettings s = _settings;
            double own = dryMass + load.Contents;
            double carried = load.MassAbove + own;
            double centre = (load.MomentAbove + own * load.CentreZ) / carried;
            double peak = System.Math.Min(carried * s.PeakAcceleration, load.ThrustBelow);

            double nose = s.MaxDynamicPressure * s.AngleOfAttack * s.NoseNormalForceSlope * System.Math.PI * load.NoseRadius * load.NoseRadius;
            double trim = nose * (load.NoseZ - load.VehicleCentreZ) / System.Math.Max(MinimumTrimArm, load.VehicleCentreZ - load.BaseZ);
            double lateral = (nose + trim) / load.VehicleMass;
            double bending = System.Math.Abs(nose * (load.NoseZ - load.JointZ) - lateral * carried * (centre - load.JointZ));
            double axial = System.Math.Min(carried * s.MaxQAcceleration, load.ThrustBelow)
                           + s.MaxDynamicPressure * s.DragCoefficient * System.Math.PI * load.FrontalRadius * load.FrontalRadius;
            double equivalent = System.Math.Max(peak, axial + 2 * bending / load.JointRadius);
            return new Cases(peak, axial, bending, s.Margin * System.Math.Max(equivalent - preload, s.MinimumLoadShare * equivalent));
        }

        /// <summary>The stock mass plus what the wall gained (or less what it shed): μ·(t − t_stock), μ = min(k·ρ·A, m_stock/t_stock).</summary>
        double MassFor(double stockMass, in SheetPartLoad load, double wall, double stockWall)
        {
            double perWall = System.Math.Min(_settings.FittingsFactor * _settings.WallDensity * ShellArea(load), stockMass / stockWall);
            return stockMass + perWall * (wall - stockWall);
        }

        /// <summary>The shell's lateral area, m²: a frustum between its end radii over the stack length between its joints (a cylinder when they are equal).</summary>
        public static double ShellArea(in SheetPartLoad load)
        {
            double run = load.BottomRadius - load.TopRadius;
            return System.Math.PI * (load.TopRadius + load.BottomRadius) * System.Math.Sqrt(load.ShellLength * load.ShellLength + run * run);
        }

        /// <summary>The smeared wall a part's limits were built on, m: its tension limit over σ_allow·2πr (<c>StructuralLimitRules</c>' own relation).</summary>
        public static double WallOf(PartDefinition part)
        {
            double radius = System.Math.Max(part.Radius, StructuralLimitRules.MinimumRadius);
            return part.Structure.MaxTension / (StructuralLimitRules.AllowableStress * 2 * System.Math.PI * radius);
        }
    }
}
