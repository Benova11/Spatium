using System;
using System.Collections.Generic;
using Spatium.Core.Math;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The engineering centres (UX §7 and <c>Centres</c>), vehicle frame, m. Thrust figures are the lift-off stage's (the
    /// first propulsive stage, at the launch surface). The centre of pressure is where the aerodynamic model's normal force
    /// acts on the axis at <see cref="CopCase"/> with the lift-off engines firing: z_cp = z_cm + M_y / N_x (ω = 0). Control authority is judged at the max-Q
    /// case on the lift-off mass state: the aerodynamic pitching moment about the CoM against the moment the lift-off
    /// engines' gimbals give at full deflection.
    /// </summary>
    public sealed class CentresReadout
    {
        public CentresReadout(Vector3d comWet, Vector3d comDry, IReadOnlyList<CentreAtStage> comTrack, bool hasThrust, Vector3d centreOfThrust,
            Vector3d thrustDirection, double thrustLineOffset, double gimbalRange, bool hasCentreOfPressure, Vector3d centreOfPressure,
            AeroCase copCase, double aeroMomentAtMaxQ, double gimbalMomentAvailable)
        {
            ComWet = comWet;
            ComDry = comDry;
            ComTrack = comTrack ?? Array.Empty<CentreAtStage>();
            HasThrust = hasThrust;
            CentreOfThrust = centreOfThrust;
            ThrustDirection = thrustDirection;
            ThrustLineOffset = thrustLineOffset;
            GimbalRange = gimbalRange;
            HasCentreOfPressure = hasCentreOfPressure;
            CentreOfPressure = centreOfPressure;
            CopCase = copCase;
            AeroMomentAtMaxQ = aeroMomentAtMaxQ;
            GimbalMomentAvailable = gimbalMomentAvailable;
        }

        /// <summary>No vehicle (an empty hall): every figure 0, no thrust, no centre of pressure.</summary>
        public static readonly CentresReadout None = new CentresReadout(Vector3d.Zero, Vector3d.Zero, null, false, Vector3d.Zero, Vector3d.Zero, 0, 0, false,
            Vector3d.Zero, default, 0, 0);

        /// <summary>Centre of mass with tanks as loaded.</summary>
        public Vector3d ComWet { get; }
        /// <summary>Centre of mass with every tank empty.</summary>
        public Vector3d ComDry { get; }
        /// <summary>The CoM at each propulsive stage's burnout, in firing order.</summary>
        public IReadOnlyList<CentreAtStage> ComTrack { get; }
        /// <summary>True when the lift-off stage has engines (else the thrust figures are 0).</summary>
        public bool HasThrust { get; }
        /// <summary>Thrust-weighted centre of the lift-off engines.</summary>
        public Vector3d CentreOfThrust { get; }
        /// <summary>Unit direction of their net thrust.</summary>
        public Vector3d ThrustDirection { get; }
        /// <summary>Angle at the CoT between the thrust line and the line to the wet CoM, rad (UX <c>thrust_line_offset_rad</c>).</summary>
        public double ThrustLineOffset { get; }
        /// <summary>The smallest gimbal range among the lift-off engines, rad (0 without gimballed engines).</summary>
        public double GimbalRange { get; }
        /// <summary>False when the design has no normal-force area (no exposed slender body).</summary>
        public bool HasCentreOfPressure { get; }
        public Vector3d CentreOfPressure { get; }
        /// <summary>The case the CoP is quoted at.</summary>
        public AeroCase CopCase { get; }
        /// <summary>Distance of the CoP behind the wet CoM along the stack, m (+ behind = statically stable; UX <c>cop_margin_m</c>).</summary>
        public double CopMargin => HasCentreOfPressure ? ComWet.Z - CentreOfPressure.Z : 0;
        /// <summary>Destabilising aerodynamic pitching moment about the CoM at max-Q, N·m (≤ 0 when the CoP is behind: stable).</summary>
        public double AeroMomentAtMaxQ { get; }
        /// <summary>Restoring moment the lift-off engines' gimbals give at full deflection, at max-Q thrust, N·m.</summary>
        public double GimbalMomentAvailable { get; }
        /// <summary>Gimbal moment left after holding the aerodynamic moment, N·m (negative: the gimbals cannot hold it).</summary>
        public double ControlMargin => GimbalMomentAvailable - System.Math.Max(0, AeroMomentAtMaxQ);
        /// <summary>True when the vehicle is stable, or its gimbals can hold it (UX <c>control_authority_ok</c>).</summary>
        public bool ControlAuthorityOk => ControlMargin >= 0;
    }
}
