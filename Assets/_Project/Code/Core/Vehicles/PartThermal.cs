using System;
using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A part's lumped thermal data (immutable; M5 brief §E "heating on other parts"): one temperature for the whole part,
    /// m·c·dT/dt = q̇·A_exposed − εσ(T⁴ − T_amb⁴)·A_wet, failing above <see cref="MaxTemperature"/>. Authored per part, or from the one
    /// default rule <see cref="For"/>.
    /// </summary>
    public sealed class PartThermal
    {
        /// <summary>Specific heat of the lumped structure, J/(kg·K) (aluminium ≈ 900, (U)).</summary>
        public const double DefaultHeatCapacity = 900.0;

        /// <summary>Emissivity of a bare or painted skin (0.8, (U)).</summary>
        public const double DefaultEmissivity = 0.8;

        /// <summary>Failure temperature of structure, K (700 K: aluminium alloy loses its strength, M5 brief §E, (U)).</summary>
        public const double StructureLimit = 700.0;

        /// <summary>Failure temperature of an engine and its nozzle, K (1,500 K, M5 brief §E, (U)).</summary>
        public const double EngineLimit = 1500.0;

        /// <summary>
        /// A crewed capsule's end faces as a skin, J/(m²·K): its aft bulkhead is built to sit behind a heat shield and its apex behind the
        /// airflow's wake — bare in the flow, the face, not the whole capsule, takes the heat (S5 T8; ≈ 20 kg/m² of aluminium honeycomb and
        /// skin × 900 J/(kg·K), (U)). At the flux a shield is qualified for (10 MW/m²) it passes 700 K in under a second.
        /// </summary>
        public const double CapsuleFaceHeatCapacity = 20.0 * DefaultHeatCapacity;

        public PartThermal(double heatCapacity, double emissivity, double maxTemperature, double faceHeatCapacity = double.NaN)
        {
            if (!(heatCapacity > 0) || !(emissivity > 0 && emissivity <= 1) || !(maxTemperature > 0) || faceHeatCapacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(heatCapacity), "Thermal data are positive (emissivity in (0, 1]).");
            }

            HeatCapacity = heatCapacity;
            Emissivity = emissivity;
            MaxTemperature = maxTemperature;
            FaceHeatCapacity = faceHeatCapacity;
        }

        /// <summary>
        /// The windward end face's own heat capacity per area, J/(m²·K), when the face is a skin over the part (a capsule's bulkheads): its
        /// temperature then runs on its own, C·dT_f/dt = q̇_f − εσ(T_f⁴ − T_air⁴), and the part fails when the face passes
        /// <see cref="MaxTemperature"/> (no conduction inward: conservative, stated). NaN: the face is the part's lumped mass.
        /// </summary>
        public double FaceHeatCapacity { get; }

        public bool HasFace => !double.IsNaN(FaceHeatCapacity);

        /// <summary>J/(kg·K).</summary>
        public double HeatCapacity { get; }

        public double Emissivity { get; }

        /// <summary>The part fails above this temperature, K.</summary>
        public double MaxTemperature { get; }

        /// <summary>
        /// The default rule: an engine part fails at <see cref="EngineLimit"/>, anything else at <see cref="StructureLimit"/>; a crewed command
        /// module's end faces are skins (<see cref="CapsuleFaceHeatCapacity"/>).
        /// </summary>
        public static PartThermal For(IReadOnlyList<IPartModuleDefinition> modules)
        {
            for (int i = 0; modules != null && i < modules.Count; i++)
            {
                if (modules[i] is EngineModuleDefinition)
                {
                    return new PartThermal(DefaultHeatCapacity, DefaultEmissivity, EngineLimit);
                }

                if (modules[i] is CommandModuleDefinition)
                {
                    return new PartThermal(DefaultHeatCapacity, DefaultEmissivity, StructureLimit, CapsuleFaceHeatCapacity);
                }
            }

            return new PartThermal(DefaultHeatCapacity, DefaultEmissivity, StructureLimit);
        }
    }
}
