using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// Ground contact v1 (ADR-0020, M4 brief §D/§H), between Gravity and Structure: penalty spring-dampers at each deployed
    /// leg's pad and on the hull rims, Coulomb friction (a stick spring to an anchor on the ground, sliding past μF_n), forces on the rigid vehicle at the contact points, settling into the
    /// surface hold, and the touchdown report. No sub-stepping: the step's contact force is evaluated at its start and held
    /// over it (explicit force, RK4 kinematics), which is dissipative while ζ ≥ ω·dt/4 (<see cref="ContactLaws"/>).
    /// <para><b>Each free (<see cref="Situation.Flying"/>) vehicle near the ground</b> (its centre of mass within reach of any
    /// candidate point of the ground under it): for every candidate (<see cref="IContactGeometry"/>) at r_p (BCI) the ground
    /// height h and normal n under it (<see cref="ITerrainModel"/>, body-fixed, rotated to BCI); the penetration along the
    /// normal s = (h − altitude)·(n·û) (exact for a plane); the point's velocity relative to the turning ground
    /// v_p = v + ω_v × ρ − ω_B × r_p; the normal force and friction from <see cref="ContactForces"/> on the point's masses
    /// (its share M/n of the vehicle and its apparent mass, <see cref="ContactMass"/>). The sum goes into the step's force and torque about the centre of mass, and part
    /// by part into the structural model's records (<see cref="PartForceSource.Contact"/>: touchdown loads reach the leg
    /// joints and the stack). Tip-over is emergent: nothing special-cases it.</para>
    /// <para><b>Destroyed</b> when a hull point meets the ground faster than its surface's destruction speed
    /// (<see cref="IContactGeometry.HullLimits"/>: a hull's own data, else <see cref="ContactSettings.Surfaces"/> — 5 m/s on land; the
    /// capsule 9 m/s; <see cref="VehicleDestroyed"/>, cause Impact, with that speed). Legs absorb; a leg past its stroke rides its bump stop
    /// and is reported bottomed, one loaded past its rating overloaded.</para>
    /// <para><b>Touchdown:</b> the first contact after being off the ground publishes <see cref="TouchedDown"/> (speed of the centre of mass relative to the surface) and starts the
    /// report (sink rate, drift, tilt, slope, per-leg peaks). <b>Settled</b> (<see cref="SettlingRule"/>: in contact, surface
    /// speed and relative rotation under their thresholds for the dwell, standing on three loaded legs if it has them down, or on
    /// its hull) the vehicle becomes <see cref="Situation.Landed"/>,
    /// held by the surface hold from this step's integration with its attitude kept (the hull rim's penalty sink, an artefact
    /// of the method, is lifted out; the legs keep their compression), and <see cref="TouchdownAssessed"/> carries the report.
    /// </para>
    /// <para><b>Water</b> (M5 brief §G, the minimal model): the first step every point in contact is below the surface over
    /// <see cref="SurfaceKind.Water"/> (one on land makes it a landing, the points over water carried as ground: the shoreline rule, S5 T9)
    /// decides the outcome by the sink rate v_z of the centre of mass relative to the turning surface —
    /// above the water row's destruction speed (15 m/s) destroyed, else <see cref="Situation.Splashed"/> at once: turned apex (+Z) up
    /// about its centre of mass, its lowest hull point seated at the surface, held there by the surface hold on the rotating body;
    /// the report judges the sink rate against the row's hard speed (11 m/s). No penalty forces on water. Not modelled (stated):
    /// buoyancy dynamics, waves, flotation attitude and uprighting, sinking.</para>
    /// <para>A legless vehicle's touchdown report judges its sink rate against its hull's hard speed on that surface (default land 3 m/s,
    /// the capsule 4 m/s); a legged one
    /// against the legs' <see cref="TouchdownLimits"/>. Every report carries the surface, the place and the flight's peak g.</para>
    /// <para>A landed vehicle lifts off (<see cref="Situation.Flying"/>) once this step's forces would accelerate it upward
    /// relative to the ground by more than the hold's hysteresis: (F/m + g − ω×(ω×r))·up &gt; <see cref="SettlingRule.LiftOffMargin"/>
    /// (and settling needs it below −LiftOffMargin), so a vehicle hovering on its legs at T/W ≈ 1 does not cycle; the legs then
    /// push from where they were held.</para>
    /// </summary>
    public sealed class ContactPhase : ISimulationPhase
    {
        readonly IBodyFrames _frames;
        readonly ITerrainModel _terrain;
        readonly IContactGeometry _geometry;
        readonly IMassProperties _mass;
        readonly IStaticStability _stability;
        readonly ISimulationEventSink _events;
        readonly ContactSettings _settings;

        ContactCandidate[] _candidates = new ContactCandidate[64];
        Hit[] _hits = new Hit[64];


        public ContactPhase(
            IBodyFrames frames,
            ITerrainModel terrain,
            IContactGeometry geometry,
            IMassProperties mass,
            IStaticStability stability,
            ISimulationEventSink events,
            ContactSettings settings)
        {
            _frames = frames;
            _terrain = terrain;
            _geometry = geometry;
            _mass = mass;
            _stability = stability;
            _events = events;
            _settings = settings;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            for (int i = 0; i < universe.Vehicles.Count; i++)
            {
                VehicleState vehicle = universe.Vehicles[i];
                if (vehicle.Situation == Situation.Flying)
                {
                    Evaluate(vehicle, in context);
                }
                else if (vehicle.Situation == Situation.Landed || vehicle.Situation == Situation.Splashed)
                {
                    CheckLiftOff(vehicle, in context);
                }
            }
        }

        void Evaluate(VehicleState vehicle, in StepContext context)
        {
            BodyId body = vehicle.ReferenceBody;
            var frame = new Frame(vehicle, _mass.AsBuilt(vehicle), _frames.BodyFixedToInertial(body, context.Time), _frames.AngularVelocity(body));
            int candidates = _geometry.Collect(vehicle, context.Time, ref _candidates);
            double reach = 0;
            for (int i = 0; i < candidates; i++)
            {
                reach = System.Math.Max(reach, (_candidates[i].Point - frame.CentreOfMass).SqrMagnitude);
            }

            GeodeticCoordinate here = _frames.ToGeodetic(body, frame.Position, context.Time);
            int hits = candidates == 0 || here.Altitude - _terrain.HeightAt(body, here) > System.Math.Sqrt(reach) + _settings.ReachMargin
                ? 0
                : FindHits(body, in frame, candidates, context.Time);
            if (hits == 0)
            {
                Airborne(vehicle, in context);
                return;
            }

            TouchdownState touchdown = vehicle.Touchdown;
            Vector3d up = frame.Position.Normalized;
            Vector3d surfaceVelocity = frame.Velocity - Vector3d.Cross(frame.Spin, frame.Position);
            if (SupportedByWater(hits))
            {
                Splash(vehicle, in frame, candidates, up, surfaceVelocity, here, context.Time);
                return;
            }

            if (!touchdown.Touching && !touchdown.LiftingOff)
            {
                StartTouchdown(vehicle, candidates, up, surfaceVelocity, here, frame.ToInertial, context.Time);
                // Down at a shoreline with the centre over water: still a landing (the support rule above).
                touchdown.Surface = touchdown.Surface == SurfaceKind.Water ? SurfaceKind.Land : touchdown.Surface;
            }

            // The hold's hysteresis (SettlingRule.LiftOffMargin): no settling while the vehicle's own forces nearly carry it.
            double lift = NetUpward(vehicle, frame.Mass, frame.Spin);

            Loads loads = Push(vehicle, in frame, hits, in context);
            if (loads.Impact > _geometry.HullLimits(vehicle, loads.ImpactSurface, _settings.Surfaces).DestructionSpeed)
            {
                Destroy(vehicle, loads.Impact, context.Time);
                return;
            }

            // Settled: still, and standing on three loaded legs if it has them down (on two it balances on an edge) or on its hull.
            int legsDown = 0;
            for (int i = 0; i < candidates; i++)
            {
                legsDown += _candidates[i].Leg != null ? 1 : 0;
            }

            Vector3d relativeRate = frame.AngularVelocity - frame.Attitude.Inverse.Rotate(frame.Spin);
            bool supported = legsDown < 3 || loads.LegsLoaded >= 3 || loads.HullLoaded;
            bool still = supported && lift <= -_settings.Settling.LiftOffMargin && surfaceVelocity.Magnitude < _settings.Settling.Speed && relativeRate.Magnitude < _settings.Settling.Rate;
            touchdown.SettledTime = still ? touchdown.SettledTime + context.DeltaTime : 0;
            if (touchdown.SettledTime >= _settings.Settling.Dwell)
            {
                Land(vehicle, in frame, loads.Seat, context.Time);
            }
        }

        /// <summary>The candidates in the ground this step, into <c>_hits</c>; returns how many.</summary>
        int FindHits(BodyId body, in Frame frame, int candidates, double time)
        {
            if (_hits.Length < candidates)
            {
                System.Array.Resize(ref _hits, candidates);
            }

            int hits = 0;
            for (int i = 0; i < candidates; i++)
            {
                Vector3d arm = _candidates[i].Point - frame.CentreOfMass;
                Vector3d point = frame.Position + frame.Attitude.Rotate(arm);
                GeodeticCoordinate where = _frames.ToGeodetic(body, point, time);
                double gap = _terrain.HeightAt(body, where) - where.Altitude;
                if (!(gap > 0))
                {
                    continue;
                }

                Vector3d normal = frame.ToInertial.Rotate(_terrain.NormalAt(body, where));
                double depth = gap * Vector3d.Dot(normal, point.Normalized);
                if (!(depth > 0))
                {
                    continue;
                }

                Vector3d velocity = frame.Velocity + frame.Attitude.Rotate(Vector3d.Cross(frame.AngularVelocity, arm)) - Vector3d.Cross(frame.Spin, point);
                _hits[hits++] = new Hit(i, depth, gap, point, normal, velocity, _terrain.KindAt(body, where));
            }

            return hits;
        }

        /// <summary>
        /// Each point's normal load and friction, summed into the step's force and torque and recorded part by part; the
        /// contact's points and stick anchors renewed.
        /// </summary>
        Loads Push(VehicleState vehicle, in Frame frame, int hits, in StepContext context)
        {
            double dt = context.DeltaTime;
            double inverseMass = 1.0 / frame.Mass;
            Matrix3d inverseInertia = frame.Inertia.Inverse;
            ContactLaws laws = _settings.Laws;
            QuaternionD toVehicle = frame.Attitude.Inverse, toBodyFixed = frame.ToInertial.Inverse;
            GroundContact contact = vehicle.GroundContact;
            TouchdownState touchdown = vehicle.Touchdown;
            Vector3d local = Vector3d.Zero, torque = Vector3d.Zero;
            var loads = new Loads();
            contact.Begin(context.StepIndex);
            touchdown.AirborneTime = 0;

            // Vehicle frame from here on.
            for (int h = 0; h < hits; h++)
            {
                Hit hit = _hits[h];
                ContactCandidate candidate = _candidates[hit.Candidate];
                Vector3d arm = candidate.Point - frame.CentreOfMass;
                Vector3d normal = toVehicle.Rotate(hit.Normal);
                double normalSpeed = Vector3d.Dot(hit.Velocity, hit.Normal);
                ContactMass normalMass = ContactForces.Masses(arm, normal, inverseMass, in inverseInertia, hits);
                double load, compression;
                bool bottomed = false;
                if (candidate.Leg != null)
                {
                    load = ContactForces.Leg(candidate.Leg, hit.Depth, -normalSpeed, in normalMass, dt, laws, out compression, out bottomed);
                    if (touchdown.Touching)
                    {
                        touchdown.TrackLeg(candidate.PartInstanceId, compression, load, bottomed, load > candidate.Leg.MaxLoad, context.Time);
                    }

                    loads.LegsLoaded += load > 0 ? 1 : 0;
                }
                else
                {
                    load = ContactForces.Hull(hit.Depth, -normalSpeed, in normalMass, dt, laws);
                    compression = hit.Depth;
                    if (hit.Velocity.Magnitude > loads.Impact)
                    {
                        loads.Impact = hit.Velocity.Magnitude;
                        loads.ImpactSurface = hit.Surface;
                    }

                    loads.Seat = System.Math.Max(loads.Seat, hit.Gap);
                    loads.HullLoaded |= load > 0;
                }

                // Friction: the point's stick spring to its anchor on the ground (body-fixed; a new contact anchors where it is).
                Vector3d slip = toVehicle.Rotate(hit.Velocity);
                Vector3d tangentialSlip = slip - normal * Vector3d.Dot(slip, normal);
                Vector3d pointFixed = toBodyFixed.Rotate(hit.Point);
                Vector3d anchor = contact.TryGetAnchor(candidate.Key, out Vector3d kept) ? kept : pointFixed;
                Vector3d offset = toVehicle.Rotate(frame.ToInertial.Rotate(pointFixed - anchor));
                offset -= normal * Vector3d.Dot(offset, normal);
                Vector3d along = offset.SqrMagnitude > 0 ? offset : tangentialSlip;
                double tangentialMass = along.SqrMagnitude > 0
                    ? ContactForces.EffectiveMass(arm, along.Normalized, inverseMass, in inverseInertia, hits)
                    : normalMass.Share;
                Vector3d friction = ContactForces.Friction(offset, tangentialSlip, load, tangentialMass, dt, laws, out double stiffness, out bool sliding);
                if (sliding)
                {
                    // Slipping: the anchor follows so the spring stays at the Coulomb limit (offset = -F/k).
                    anchor = pointFixed + toBodyFixed.Rotate(frame.Attitude.Rotate(friction / stiffness));
                }

                contact.SetAnchor(candidate.Key, anchor);
                Vector3d pointForce = normal * load + friction;
                local += pointForce;
                torque += Vector3d.Cross(arm, pointForce);
                vehicle.Forces.Parts.Add(context.StepIndex, new PartForceRecord(candidate.PartIndex, candidate.PartInstanceId, PartForceSource.Contact, pointForce, candidate.Point));
                contact.Add(new ContactPointLoad(candidate.PartInstanceId, candidate.Element, candidate.Point, load, compression, bottomed));
                touchdown.PeakLoad = touchdown.Touching ? System.Math.Max(touchdown.PeakLoad, load) : touchdown.PeakLoad;
            }

            contact.CommitAnchors();
            vehicle.Forces.Force += frame.Attitude.Rotate(local);
            vehicle.Forces.Torque += torque;
            return loads;
        }

        void StartTouchdown(VehicleState vehicle, int candidates, Vector3d up, Vector3d surfaceVelocity, GeodeticCoordinate here, QuaternionD toInertial, double time)
        {
            double vertical = Vector3d.Dot(surfaceVelocity, up);
            double horizontal = (surfaceVelocity - up * vertical).Magnitude;
            double tilt = Vector3d.Angle(vehicle.Attitude.Rotate(Vector3d.UnitZ), up);
            Vector3d normal = toInertial.Rotate(_terrain.NormalAt(vehicle.ReferenceBody, here));
            GroundContact contact = vehicle.GroundContact;
            TouchdownState touchdown = vehicle.Touchdown;
            touchdown.StartTouchdown(time, -vertical, horizontal, tilt, Vector3d.Angle(normal, up));
            touchdown.Surface = _terrain.KindAt(vehicle.ReferenceBody, here);
            touchdown.Location = here;

            // Every deployed leg (this step's leg candidates, in part order) gets a line in the report.
            for (int i = 0; i < candidates; i++)
            {
                if (_candidates[i].Leg != null)
                {
                    touchdown.AddLeg(_candidates[i].PartInstanceId);
                }
            }

            _events.Publish(new TouchedDown(time, vehicle.Id, surfaceVelocity.Magnitude));
        }

        /// <summary>
        /// The support rule at a shoreline (S5 T9, review C15): a vehicle splashes only when its whole support is water — every point in
        /// contact over water. While any point stands on land it is a landing, and the points over water count as ground too (the water at a
        /// shoreline is shallow: its bottom carries them). True when every hit is water.
        /// </summary>
        bool SupportedByWater(int hits)
        {
            bool land = false;
            for (int h = 0; h < hits; h++)
            {
                land |= _hits[h].Surface != SurfaceKind.Water;
            }

            for (int h = 0; land && h < hits; h++)
            {
                Hit hit = _hits[h];
                _hits[h] = new Hit(hit.Candidate, hit.Depth, hit.Gap, hit.Point, hit.Normal, hit.Velocity, SurfaceKind.Land);
            }

            return !land && hits > 0;
        }

        /// <summary>A hull meets water: destroyed above the water row's destruction speed, else splashed and held apex-up at the surface.</summary>
        void Splash(VehicleState vehicle, in Frame frame, int candidates, Vector3d up, Vector3d surfaceVelocity, GeodeticCoordinate here, double time)
        {
            StartTouchdown(vehicle, candidates, up, surfaceVelocity, here, frame.ToInertial, time);
            TouchdownState touchdown = vehicle.Touchdown;
            touchdown.Surface = SurfaceKind.Water;
            if (touchdown.SinkRate > _geometry.HullLimits(vehicle, SurfaceKind.Water, _settings.Surfaces).DestructionSpeed)
            {
                Destroy(vehicle, touchdown.SinkRate, time);
                return;
            }

            // Apex up about the centre of mass, then the lowest hull point to the surface.
            vehicle.Attitude = (QuaternionD.FromTo(vehicle.Attitude.Rotate(Vector3d.UnitZ), up) * vehicle.Attitude).Normalized;
            BodyId body = vehicle.ReferenceBody;
            double lowest = double.PositiveInfinity;
            for (int i = 0; i < candidates; i++)
            {
                Vector3d point = frame.Position + vehicle.Attitude.Rotate(_candidates[i].Point - frame.CentreOfMass);
                GeodeticCoordinate where = _frames.ToGeodetic(body, point, time);
                lowest = System.Math.Min(lowest, where.Altitude - _terrain.HeightAt(body, where));
            }

            SurfaceSeating.Raise(vehicle, double.IsInfinity(lowest) ? 0 : -lowest, frame.Spin, frame.ToInertial);
            vehicle.SurfaceAnchor = SurfaceAnchor.None;
            vehicle.Situation = Situation.Splashed;
            vehicle.Forces.Clear();
            touchdown.SettledTime = 0;
            _events.Publish(new SituationChanged(time, vehicle.Id, Situation.Flying, Situation.Splashed));
            Finish(vehicle, TouchdownOutcome.Landed, time);
        }

        void Airborne(VehicleState vehicle, in StepContext context)
        {
            GroundContact contact = vehicle.GroundContact;
            TouchdownState touchdown = vehicle.Touchdown;
            contact.Begin(context.StepIndex);
            contact.CommitAnchors();
            touchdown.SettledTime = 0;
            touchdown.LiftingOff = false;
            touchdown.AirborneTime += context.DeltaTime;
            if (touchdown.Touching && touchdown.AirborneTime >= _settings.Settling.BounceWindow)
            {
                // Bounced off and away: not a touchdown after all.
                touchdown.Touching = false;
            }
        }

        void Destroy(VehicleState vehicle, double speed, double time)
        {
            vehicle.Situation = Situation.Destroyed;
            vehicle.Forces.Clear();
            Finish(vehicle, TouchdownOutcome.Destroyed, time);
            _events.Publish(new VehicleDestroyed(time, vehicle.Id, DestructionCause.Impact, speed));
            _events.Publish(new SituationChanged(time, vehicle.Id, Situation.Flying, Situation.Destroyed));
        }

        void Land(VehicleState vehicle, in Frame frame, double seat, double time)
        {
            // The hull's penalty sink is an artefact of the method (the hull is rigid): the vehicle is held where it touches.
            SurfaceSeating.Raise(vehicle, seat, frame.Spin, frame.ToInertial);
            vehicle.SurfaceAnchor = SurfaceAnchor.None;
            vehicle.Situation = Situation.Landed;
            vehicle.Touchdown.SettledTime = 0;
            _events.Publish(new SituationChanged(time, vehicle.Id, Situation.Flying, Situation.Landed));
            Finish(vehicle, TouchdownOutcome.Landed, time);
        }

        /// <summary>Closes the touchdown in progress (if any) with its report: <paramref name="end"/> is Landed or Destroyed.</summary>
        void Finish(VehicleState vehicle, TouchdownOutcome end, double time)
        {
            GroundContact contact = vehicle.GroundContact;
            TouchdownState touchdown = vehicle.Touchdown;
            if (!touchdown.Touching)
            {
                return;
            }

            touchdown.Touching = false;
            TouchdownLimits limits = _settings.Limits;
            var legs = touchdown.LegPeaks();
            TouchdownLimit exceeded = TouchdownLimit.None;
            // Two legs first (fewer than three pads loaded in the window after first contact) is judged like a slope; only a vehicle
            // standing on three or more legs can come down "first" on fewer.
            int firstPads = legs.Count >= 3 ? touchdown.LegsLoadedWithin(limits.FirstPadsWindow) : -1;
            double sinkLimit = firstPads >= 0 ? limits.SinkRateLimit(touchdown.Slope, firstPads)
                : legs.Count == 0 ? _geometry.HullLimits(vehicle, touchdown.Surface, _settings.Surfaces).HardSpeed
                : limits.SinkRateLimit(touchdown.Slope);
            exceeded |= touchdown.SinkRate > sinkLimit ? TouchdownLimit.SinkRate : TouchdownLimit.None;
            exceeded |= touchdown.HorizontalSpeed > limits.MaxHorizontalSpeed ? TouchdownLimit.HorizontalSpeed : TouchdownLimit.None;
            exceeded |= touchdown.Slope > limits.MaxSlope ? TouchdownLimit.Slope : TouchdownLimit.None;
            for (int i = 0; i < legs.Count; i++)
            {
                exceeded |= legs[i].Bottomed ? TouchdownLimit.LegBottomed : TouchdownLimit.None;
                exceeded |= legs[i].Overloaded ? TouchdownLimit.LegOverloaded : TouchdownLimit.None;
            }

            double tilt = Vector3d.Angle(vehicle.Attitude.Rotate(Vector3d.UnitZ), vehicle.Position);
            double tipLimit = _stability.TipLimit(vehicle, time);
            // Tipped when the settled lean (springs included) carries the CoM past the support edge: the rigid angle.
            TouchdownOutcome outcome = end == TouchdownOutcome.Destroyed ? end
                : tilt > _stability.RigidTipLimit(vehicle, time) ? TouchdownOutcome.Tipped
                : exceeded != TouchdownLimit.None ? TouchdownOutcome.HardLanding
                : TouchdownOutcome.Landed;

            SurfaceContactLimits hull = _geometry.HullLimits(vehicle, touchdown.Surface, _settings.Surfaces);
            var report = new TouchdownReport(touchdown.FirstContactTime, touchdown.SinkRate, touchdown.HorizontalSpeed, touchdown.Tilt, touchdown.Slope,
                legs, touchdown.PeakLoad, tilt, tipLimit, exceeded, outcome, firstPads, touchdown.Surface, touchdown.Location, vehicle.Entry.PeakAcceleration,
                hull.HardSpeed, hull.DestructionSpeed);
            touchdown.LastReport = report;
            _events.Publish(new TouchdownAssessed(time, vehicle.Id, report));
        }

        void CheckLiftOff(VehicleState vehicle, in StepContext context)
        {
            if (NetUpward(vehicle, _mass.Get(vehicle).Mass, _frames.AngularVelocity(vehicle.ReferenceBody)) <= _settings.Settling.LiftOffMargin)
            {
                return;
            }

            Situation from = vehicle.Situation;
            vehicle.Situation = Situation.Flying;
            GroundContact contact = vehicle.GroundContact;
            TouchdownState touchdown = vehicle.Touchdown;
            touchdown.LiftingOff = true;
            touchdown.Touching = false;
            touchdown.SettledTime = 0;
            _events.Publish(new SituationChanged(context.Time, vehicle.Id, from, Situation.Flying));
        }

        /// <summary>
        /// The upward specific force on the vehicle without the ground, relative to the turning surface:
        /// (F/m + g − ω×(ω×r))·up, m/s² (F the step's forces so far: thrust, air).
        /// </summary>
        static double NetUpward(VehicleState vehicle, double mass, Vector3d spin)
        {
            Vector3d position = vehicle.Position;
            Vector3d corotating = Vector3d.Cross(spin, Vector3d.Cross(spin, position));
            Vector3d net = vehicle.Forces.Force / mass + vehicle.Forces.GravityAcceleration - corotating;
            return Vector3d.Dot(net, position.Normalized);
        }

        /// <summary>The vehicle's state at the step's start, as contact reads it.</summary>
        readonly struct Frame
        {
            public Frame(VehicleState vehicle, MassProperties mass, QuaternionD toInertial, Vector3d spin)
            {
                Position = vehicle.Position;
                Velocity = vehicle.Velocity;
                Attitude = vehicle.Attitude;
                AngularVelocity = vehicle.AngularVelocity;
                CentreOfMass = mass.CentreOfMass;
                Mass = mass.Mass;
                Inertia = mass.Inertia;
                ToInertial = toInertial;
                Spin = spin;
            }

            public Vector3d Position { get; }
            public Vector3d Velocity { get; }
            public QuaternionD Attitude { get; }

            /// <summary>Vehicle frame, rad/s.</summary>
            public Vector3d AngularVelocity { get; }

            /// <summary>The centre of mass the state was built on, vehicle frame.</summary>
            public Vector3d CentreOfMass { get; }

            public double Mass { get; }
            public Matrix3d Inertia { get; }

            /// <summary>Body-fixed to inertial at the step's start.</summary>
            public QuaternionD ToInertial { get; }

            /// <summary>The body's spin, BCI, rad/s.</summary>
            public Vector3d Spin { get; }
        }

        /// <summary>What one step's contact did, for the destruction and settling rules.</summary>
        struct Loads
        {
            /// <summary>The fastest hull point in the ground, m/s (relative to it).</summary>
            public double Impact;

            /// <summary>The deepest hull point along the local vertical, m (lifted out when the vehicle is held).</summary>
            public double Seat;

            public int LegsLoaded;
            public bool HullLoaded;

            /// <summary>The surface under the fastest hull point.</summary>
            public SurfaceKind ImpactSurface;
        }

        /// <summary>A candidate in contact this step.</summary>
        readonly struct Hit
        {
            public Hit(int candidate, double depth, double gap, Vector3d point, Vector3d normal, Vector3d velocity, SurfaceKind surface)
            {
                Surface = surface;
                Candidate = candidate;
                Depth = depth;
                Gap = gap;
                Point = point;
                Normal = normal;
                Velocity = velocity;
            }

            /// <summary>Where the point is, m, BCI.</summary>
            public Vector3d Point { get; }

            public int Candidate { get; }

            /// <summary>Penetration along the normal, m.</summary>
            public double Depth { get; }

            /// <summary>Penetration along the local vertical, m.</summary>
            public double Gap { get; }

            public Vector3d Normal { get; }

            /// <summary>The point's velocity relative to the ground, m/s, BCI.</summary>
            public Vector3d Velocity { get; }

            /// <summary>What the point is in.</summary>
            public SurfaceKind Surface { get; }
        }
    }
}
