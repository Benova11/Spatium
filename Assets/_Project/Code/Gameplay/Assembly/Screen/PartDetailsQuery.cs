using System;
using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Assembly
{
    /// <inheritdoc cref="IPartDetailsQuery"/>
    /// <remarks>
    /// Names and groups come from the catalogue's cards, physics from Core's definitions and <see cref="EnginePerformance"/> (sea-level
    /// thrust at standard sea-level pressure, full-throttle mass flow). Allocates a small record per call: called when the
    /// selection, the hovered card or the design changes, never per frame.
    /// </remarks>
    public sealed class PartDetailsQuery : IPartDetailsQuery
    {
        readonly IPartCatalog _parts;
        readonly IMissingParts _missing;
        readonly ICatalogueModel _catalogue;

        public PartDetailsQuery(IPartCatalog parts, IMissingParts missing, ICatalogueModel catalogue)
        {
            _parts = parts;
            _missing = missing;
            _catalogue = catalogue;
        }

        public bool TryDescribe(string partId, out PartDetails details)
        {
            details = null;
            if (partId == null || !_parts.TryGet(partId, out PartDefinition definition))
            {
                return false;
            }

            details = Describe(definition, null, -1, false, false, -1, 1);
            return true;
        }

        public bool TryDescribe(VehicleDesign design, int instanceId, out PartDetails details)
        {
            details = null;
            if (design == null || !design.TryGetPart(instanceId, out DesignPart part) || !_parts.TryGet(part.PartId, out PartDefinition definition))
            {
                return false;
            }

            details = Describe(definition, part.Tweaks, instanceId, design.RootInstanceId == instanceId, !design.IsConnected(instanceId),
                design.StageOf(instanceId), design.SymmetrySet(instanceId).Count);
            return true;
        }

        PartDetails Describe(PartDefinition part, PartTweaks tweaks, int instanceId, bool isRoot, bool isLoose, int stage, int symmetry)
        {
            string name = part.Name, category = string.Empty;
            IReadOnlyList<double> diameters = Array.Empty<double>();
            if (_catalogue.TryGet(part.Id, out CatalogueEntry entry))
            {
                name = entry.Name;
                category = entry.Category;
                diameters = entry.Diameters;
            }

            var resources = new List<PartResourceRow>();
            PartEngineFigures engine = PartEngineFigures.None;
            double wet = part.DryMass, impulse = 0;
            for (int m = 0; m < part.Modules.Count; m++)
            {
                switch (part.Modules[m])
                {
                    case TankModuleDefinition tank:
                        double fill = tweaks != null ? tweaks.FillOf(tank.Resource) : 1.0;
                        resources.Add(new PartResourceRow(tank.Resource, tank.Capacity, fill));
                        wet += tank.Capacity * fill;
                        break;
                    case EngineModuleDefinition e when !engine.HasEngine:
                        double flow = EnginePerformance.MassFlow(e, 1.0);
                        double seaLevel = EnginePerformance.Thrust(e, 1.0, PhysicalConstants.StandardSeaLevelPressure);
                        engine = new PartEngineFigures(e.VacuumThrust, seaLevel, e.VacuumIsp, e.SeaLevelIsp, flow, e.MinThrottle, e.GimbalRange, e.Restarts,
                            tweaks != null ? tweaks.ThrustLimit : 1.0);
                        break;
                    case DecouplerModuleDefinition d:
                        impulse = d.EjectionImpulse;
                        break;
                }
            }

            return new PartDetails(part.Id, name, category, instanceId, isRoot, isLoose, stage, symmetry, part.DryMass, wet, part.Length, part.Radius * 2,
                diameters, engine, impulse, resources, part.Structure, _missing.IsMissing(part.Id));
        }
    }
}
