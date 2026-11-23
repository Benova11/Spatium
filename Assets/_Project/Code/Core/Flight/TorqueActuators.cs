using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The fixed torque sources — every <see cref="IControlTorqueModule"/>: reaction wheels, a capsule's or a stage's attitude
    /// thrusters, their limits from geometry about the centre of mass now — and engine gimbals.
    /// A gimbal command g ∈ [−1, 1] about the engine part's X (or Y) axis deflects thrust by g × range; to first order its
    /// torque is b = r × (T · range · (axis × d)) with r the engine's offset from the centre of mass and d the thrust axis.
    /// <para>Allocation. The gimbals of firing engines take the demand τ first, by the minimum-norm least-squares solve g = Bᵀ(BBᵀ)⁺τ over the columns b_j of every firing engine, (BBᵀ)⁺ the pseudo-inverse with
    /// uncontrollable directions (eigenvalues below <see cref="RankTolerance"/> of the largest) removed — so a demand within
    /// reach is delivered exactly, on every axis together. Past saturation the commands are scaled down together (the
    /// torque keeps its direction). The fixed sources take what the gimbals leave, per axis within their limits (in a coast,
    /// everything; under thrust, roll on a single engine and any demand past the gimbals).</para>
    /// <para>The fixed sources' torque is recorded where it acts (a couple on each source's part, <see cref="PartForceSource.AttitudeControl"/>)
    /// for the structural model.</para>
    /// <para>Supply (M6 brief §5): a source counts only while <see cref="IThrusterSupply.CanFire"/> (bus up; a thruster's host has propellant
    /// and is not sealed). The torque a thruster source delivers burns its propellant over the step: per axis |τᵢ|·(Nᵢ·F/τ_max,i)/(I_sp·g₀)
    /// (<see cref="AttitudeThrusterModuleDefinition.ThrustAbout"/>), drawn from its host.</para>
    /// <para><see cref="AvailableTorque"/> reports, per vehicle axis, the fixed sources' torque plus the largest torque the
    /// allocation delivers about that axis alone with no command beyond ±1: 1/‖P e_i‖∞ with P = Bᵀ(BBᵀ)⁺.</para>
    /// Allocation-free once warm.
    /// </summary>
    public sealed class TorqueActuators : ITorqueActuators
    {
        /// <summary>Eigenvalues of BBᵀ below this fraction of the largest are uncontrollable directions.</summary>
        const double RankTolerance = 1e-9;

        readonly IPartCatalog _parts;
        readonly IThrusterSupply _supply;
        readonly ISystemEventLog _log;

        // Scratch: gimbal torque columns (two per engine) and where each lives.
        Vector3d[] _columns = new Vector3d[32];
        EngineModuleState[] _owners = new EngineModuleState[32];
        int _count;

        // Scratch: the fixed sources found by the last FixedTorque (part index, limits about the centre of mass).
        int[] _sourceParts = new int[8];
        Vector3d[] _sourceLimits = new Vector3d[8];
        IControlTorqueModule[] _sourceModules = new IControlTorqueModule[8];
        int _sourceCount;

        public TorqueActuators(IPartCatalog parts, IThrusterSupply supply, ISystemEventLog log)
        {
            _parts = parts;
            _supply = supply;
            _log = log;
        }

        public Vector3d AvailableTorque(VehicleState vehicle, in MassProperties massProperties)
        {
            Vector3d fixedTorque = FixedTorque(vehicle, massProperties.CentreOfMass);
            Collect(vehicle, massProperties.CentreOfMass);
            if (!TryPseudoInverse(out Matrix3d pseudo))
            {
                return fixedTorque;
            }

            return new Vector3d(
                fixedTorque.X + AxisAuthority(pseudo * Vector3d.UnitX),
                fixedTorque.Y + AxisAuthority(pseudo * Vector3d.UnitY),
                fixedTorque.Z + AxisAuthority(pseudo * Vector3d.UnitZ));
        }

        public void Apply(VehicleState vehicle, in MassProperties massProperties, Vector3d torque, in StepContext context)
        {
            long stepIndex = context.StepIndex;
            Vector3d fixedTorque = FixedTorque(vehicle, massProperties.CentreOfMass);
            Vector3d delivered = Vector3d.Zero;
            Collect(vehicle, massProperties.CentreOfMass);
            ZeroGimbals(vehicle);
            if (TryPseudoInverse(out Matrix3d pseudo))
            {
                // g_j = b_j · (BBᵀ)⁺ τ; scale all down together if any would pass ±1.
                Vector3d lambda = pseudo * torque;
                double largest = 0;
                for (int j = 0; j < _count; j++)
                {
                    largest = System.Math.Max(largest, System.Math.Abs(Vector3d.Dot(_columns[j], lambda)));
                }

                double scale = largest > 1 ? 1 / largest : 1;
                for (int j = 0; j < _count; j += 2)
                {
                    double gx = MathD.Clamp(Vector3d.Dot(_columns[j], lambda) * scale, -1, 1);
                    double gy = MathD.Clamp(Vector3d.Dot(_columns[j + 1], lambda) * scale, -1, 1);
                    _owners[j].GimbalX = gx;
                    _owners[j].GimbalY = gy;
                    delivered += _columns[j] * gx + _columns[j + 1] * gy;
                }
            }

            // The fixed sources take what the gimbals leave (per axis, within their limits).
            Vector3d remainder = torque - delivered;
            var fixedShare = new Vector3d(
                MathD.Clamp(remainder.X, -fixedTorque.X, fixedTorque.X),
                MathD.Clamp(remainder.Y, -fixedTorque.Y, fixedTorque.Y),
                MathD.Clamp(remainder.Z, -fixedTorque.Z, fixedTorque.Z));
            vehicle.Forces.Torque += fixedShare;
            RecordCouples(vehicle, fixedShare, fixedTorque, stepIndex);
            Burn(vehicle, fixedShare, fixedTorque, massProperties.CentreOfMass, in context);
        }

        /// <summary>Each thruster source's share of <paramref name="applied"/> burns its propellant over the step (brief §5 active control).</summary>
        void Burn(VehicleState vehicle, Vector3d applied, Vector3d limits, Vector3d com, in StepContext context)
        {
            if (!(applied.SqrMagnitude > 0))
            {
                return;
            }

            for (int k = 0; k < _sourceCount; k++)
            {
                PartState part = vehicle.Parts[_sourceParts[k]];
                if (!(_sourceModules[k] is AttitudeThrusterModuleDefinition thrusters) || thrusters.Propulsion.IsFree)
                {
                    continue;
                }

                Vector3d own = _sourceLimits[k];
                Vector3d thrust = thrusters.ThrustAbout(part.Position, part.Rotation, com);
                double force = Share(applied.X, own.X, limits.X, thrust.X) + Share(applied.Y, own.Y, limits.Y, thrust.Y) + Share(applied.Z, own.Z, limits.Z, thrust.Z);
                double mass = force * context.DeltaTime / (thrusters.Propulsion.Isp * PhysicalConstants.StandardGravity);
                _supply.Draw(vehicle, _supply.HostOf(vehicle, _sourceParts[k], thrusters.Propulsion), thrusters.Propulsion, mass, context.Time + context.DeltaTime, _log);
            }
        }

        /// <summary>The thrust a source spends on one axis: its share |τ|·τ_k/Στ of the torque, at Nᵢ·F per τ_max of its own.</summary>
        static double Share(double applied, double own, double total, double thrust) =>
            total > 0 && own > 0 ? System.Math.Abs(applied) * (own / total) * (thrust / own) : 0;

        /// <summary>Gathers every firing engine's two gimbal columns about the centre of mass.</summary>
        void Collect(VehicleState vehicle, Vector3d com)
        {
            _count = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (!(definition.Modules[m] is EngineModuleDefinition engine) || !(part.Modules[m] is EngineModuleState state))
                    {
                        continue;
                    }

                    double scale = state.CurrentThrust * engine.GimbalRange;
                    if (!(scale > 0))
                    {
                        continue;
                    }

                    if (_count + 2 > _columns.Length)
                    {
                        System.Array.Resize(ref _columns, _columns.Length * 2);
                        System.Array.Resize(ref _owners, _owners.Length * 2);
                    }

                    Vector3d d = part.Rotation.Rotate(Vector3d.UnitZ);
                    Vector3d r = part.Position - com;
                    _columns[_count] = Vector3d.Cross(r, Vector3d.Cross(part.Rotation.Rotate(Vector3d.UnitX), d) * scale);
                    _columns[_count + 1] = Vector3d.Cross(r, Vector3d.Cross(part.Rotation.Rotate(Vector3d.UnitY), d) * scale);
                    _owners[_count] = state;
                    _owners[_count + 1] = state;
                    _count += 2;
                }
            }
        }

        /// <summary>(BBᵀ)⁺ by a symmetric eigen-decomposition; false when no gimbal has authority.</summary>
        bool TryPseudoInverse(out Matrix3d pseudo)
        {
            double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
            for (int j = 0; j < _count; j++)
            {
                Vector3d b = _columns[j];
                xx += b.X * b.X;
                xy += b.X * b.Y;
                xz += b.X * b.Z;
                yy += b.Y * b.Y;
                yz += b.Y * b.Z;
                zz += b.Z * b.Z;
            }

            var gram = new Matrix3d(xx, xy, xz, xy, yy, yz, xz, yz, zz);
            pseudo = SymmetricEigen.PseudoInverse(gram, RankTolerance);
            return xx + yy + zz > 0;
        }

        /// <summary>The largest torque about one axis with no command past ±1: 1/max_j |b_j · λ| for λ = (BBᵀ)⁺e.</summary>
        double AxisAuthority(Vector3d lambda)
        {
            double largest = 0;
            for (int j = 0; j < _count; j++)
            {
                largest = System.Math.Max(largest, System.Math.Abs(Vector3d.Dot(_columns[j], lambda)));
            }

            return largest > 0 ? 1 / largest : 0;
        }

        void ZeroGimbals(VehicleState vehicle)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                var modules = vehicle.Parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is EngineModuleState state)
                    {
                        state.GimbalX = 0;
                        state.GimbalY = 0;
                    }
                }
            }
        }

        /// <summary>
        /// The fixed sources' limits about <paramref name="com"/>: every control-torque module on every part (each one's limits kept
        /// for <see cref="RecordCouples"/>).
        /// </summary>
        Vector3d FixedTorque(VehicleState vehicle, Vector3d com)
        {
            Vector3d sum = Vector3d.Zero;
            _sourceCount = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (!(definition.Modules[m] is IControlTorqueModule source) || !_supply.CanFire(vehicle, i, source))
                    {
                        continue;
                    }

                    Vector3d limits = source.TorqueAbout(part.Position, part.Rotation, com);
                    sum += limits;
                    if (_sourceCount == _sourceParts.Length)
                    {
                        System.Array.Resize(ref _sourceParts, _sourceParts.Length * 2);
                        System.Array.Resize(ref _sourceLimits, _sourceLimits.Length * 2);
                        System.Array.Resize(ref _sourceModules, _sourceModules.Length * 2);
                    }

                    _sourceModules[_sourceCount] = source;
                    _sourceParts[_sourceCount] = i;
                    _sourceLimits[_sourceCount] = limits;
                    _sourceCount++;
                }
            }

            return sum;
        }

        /// <summary>
        /// Records <paramref name="applied"/> where it acts, for the structural model: each source's share (per axis, in proportion to
        /// its limit in <paramref name="limits"/>) as a couple on its own part — two opposite forces 1 m apart. (The thrusters' push
        /// is not modelled, so neither is its load path; with the gimbals taking a firing stage's demand first, the couples act
        /// in a coast, where they are the only loads.)
        /// </summary>
        void RecordCouples(VehicleState vehicle, Vector3d applied, Vector3d limits, long stepIndex)
        {
            for (int k = 0; k < _sourceCount; k++)
            {
                Vector3d own = _sourceLimits[k];
                var share = new Vector3d(
                    limits.X > 0 ? applied.X * own.X / limits.X : 0,
                    limits.Y > 0 ? applied.Y * own.Y / limits.Y : 0,
                    limits.Z > 0 ? applied.Z * own.Z / limits.Z : 0);
                double size = share.Magnitude;
                if (!(size > 0))
                {
                    continue;
                }

                // d ⟂ τ, |d| = 1 m; F = τ × d: d × F = τ(d·d) − d(d·τ) = τ.
                Vector3d unit = share / size;
                Vector3d other = System.Math.Abs(unit.X) < 0.9 ? Vector3d.UnitX : Vector3d.UnitY;
                Vector3d d = Vector3d.Cross(unit, other).Normalized;
                Vector3d force = Vector3d.Cross(share, d);
                PartState part = vehicle.Parts[_sourceParts[k]];
                vehicle.Forces.Parts.Add(stepIndex, new PartForceRecord(_sourceParts[k], part.InstanceId, PartForceSource.AttitudeControl, force, part.Position + d * 0.5));
                vehicle.Forces.Parts.Add(stepIndex, new PartForceRecord(_sourceParts[k], part.InstanceId, PartForceSource.AttitudeControl, -force, part.Position - d * 0.5));
            }
        }
    }
}
