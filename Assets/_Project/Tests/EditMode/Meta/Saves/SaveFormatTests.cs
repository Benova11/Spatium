using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Power;
using Spatium.Core.Recovery;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Meta.Saves;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Meta.Saves
{
    /// <summary>
    /// The flight save format's invariants (S6 T5; M6 brief §7): doubles bit-exact at their edges, no culture, collection order and object
    /// identity kept, save → load → save byte-identical, a loaded flight continuing bit-identically, the state-graph guard (every field type
    /// reachable from the state is one the save writes), and each refusal found before anything is replaced — content changed or missing,
    /// a truncated file, a newer format, not a save at all.
    /// </summary>
    public sealed class SaveFormatTests
    {
        [Test]
        public void Doubles_round_trip_bit_exactly_at_their_edges()
        {
            double[] values =
            {
                0.0, -0.0, double.Epsilon, -double.Epsilon, 2.2250738585072009e-308 /* largest denormal */, 2.2250738585072014e-308, double.MaxValue,
                double.MinValue, double.PositiveInfinity, double.NegativeInfinity, double.NaN, BitConverter.Int64BitsToDouble(0x7ff0000000000001) /* signalling NaN */,
                BitConverter.Int64BitsToDouble(unchecked((long)0xfff8deadbeef0001)) /* negative NaN with a payload */, 0.1, 1.0 / 3.0, 6.02214076e23,
                1e300 * 1.7, 9.80665, 694656000.0 + 0.02 * 3,
            };
            var holder = new Probe { Values = values, Single = BitConverter.ToSingle(BitConverter.GetBytes(0x7fc00123), 0), Big = ulong.MaxValue };
            var codec = new FlightSaveCodec(new StateShape(), SaveMigrationTable.Default, SaveSectionTypes.None);
            string text = codec.Encode(Document(holder)).Text;
            var back = (Probe)codec.Decode(text, new[] { typeof(Probe) }).Document.Roots[0];

            Assert.That(back.Values.Length, Is.EqualTo(values.Length));
            for (int i = 0; i < values.Length; i++)
            {
                Assert.That(BitConverter.DoubleToInt64Bits(back.Values[i]), Is.EqualTo(BitConverter.DoubleToInt64Bits(values[i])), $"value {i} ({values[i]:R}) bit for bit");
            }

            Assert.That(BitConverter.ToInt32(BitConverter.GetBytes(back.Single), 0), Is.EqualTo(0x7fc00123), "a float's NaN payload kept");
            Assert.That(back.Big, Is.EqualTo(ulong.MaxValue));
        }

        [Test]
        public void Dictionary_order_and_shared_objects_survive_a_round_trip()
        {
            var shared = new ProbeNode { Name = "shared" };
            var holder = new Probe { Values = new double[0], Map = new Dictionary<int, ProbeNode>(), Nodes = new List<ProbeNode>() };
            // Removals free slots that later additions reuse: enumeration order is then not insertion order — what the save must keep.
            for (int i = 0; i < 20; i++) holder.Map[i * 7] = new ProbeNode { Name = "n" + i };
            for (int i = 0; i < 20; i += 3) holder.Map.Remove(i * 7);
            holder.Map[1000] = shared;
            holder.Map[-5] = new ProbeNode { Name = "late" };
            holder.Nodes.Add(shared);
            holder.Nodes.Add(shared);
            shared.Next = holder.Nodes[0]; // a cycle

            var codec = new FlightSaveCodec(new StateShape(), SaveMigrationTable.Default, SaveSectionTypes.None);
            var back = (Probe)codec.Decode(codec.Encode(Document(holder)).Text, new[] { typeof(Probe) }).Document.Roots[0];

            Assert.That(Keys(back.Map), Is.EqualTo(Keys(holder.Map)), "the dictionary enumerates in the saved order");
            Assert.That(back.Nodes[0], Is.SameAs(back.Nodes[1]), "an object reachable twice loads as one");
            Assert.That(back.Map[1000], Is.SameAs(back.Nodes[0]));
            Assert.That(back.Nodes[0].Next, Is.SameAs(back.Nodes[0]), "the cycle closes on the loaded object");
        }

        [Test]
        public void Save_load_save_is_byte_identical_and_the_loaded_flight_continues_bit_identically()
        {
            var kit = new SaveTestKit(LeoReturnStack());
            string first = kit.Save();
            SaveDecodeResult decoded = kit.Decode(first);
            Assert.That(decoded.Succeeded, Is.True, decoded.ErrorField);
            Assert.That(decoded.SchemaMatches, Is.True, "the same build reads its own shape");
            string again = kit.Codec.Encode(new FlightSaveDocument(decoded.Document.Header, decoded.Document.Summary, decoded.Document.Content,
                decoded.Document.Carry, decoded.Document.Roots, null)).Text;
            Assert.That(again, Is.EqualTo(first), "save → load → save gives the same bytes");

            ulong uninterrupted = Fly(kit.Sim);
            kit.Load(first);
            Assert.That(Fly(kit.Sim), Is.EqualTo(uninterrupted), "the loaded flight continues bit-identically (steps, then rails jumps, systems running)");
        }

        /// <summary>
        /// T16 (the LongRun mission's 'coast' hash): the power read-out's forecasts walk the systems ahead on the live vehicle — tanks drain,
        /// the mass cache refills from the forecast amounts — and restore the numbers; they left that future mass in the cache, so a flight
        /// whose read-outs were read (the HUD; the mission test's eclipse probe after a load) differed from one whose were not.
        /// </summary>
        [Test]
        public void A_loaded_flight_whose_power_readouts_are_read_continues_bit_identically_to_the_unread_uninterrupted_one()
        {
            var kit = new SaveTestKit(LeoReturnStack());
            string saved = kit.Save();
            ulong uninterrupted = Fly(kit.Sim);

            kit.Load(saved);
            VehicleId id = kit.Sim.Universe.ActiveVehicleId;
            ulong before = StateHash.Of(new object[] { kit.Sim.Universe, kit.Sim.Inputs });
            Assert.That(kit.Sim.PowerReadouts.TryGet(id, out _), Is.True, "the stack has a power read-out");
            Assert.That(StateHash.Of(new object[] { kit.Sim.Universe, kit.Sim.Inputs }), Is.EqualTo(before), "reading the power read-out leaves the state as it was");

            Assert.That(Fly(kit.Sim, () => kit.Sim.PowerReadouts.TryGet(id, out _)), Is.EqualTo(uninterrupted),
                "the loaded flight, read every frame, continues bit-identically (steps, then rails jumps, systems running)");
        }

        /// <summary>
        /// T17 (S6 fix-batch gate-4 S1): only the step writes state, a read never does. Every Core read-out the HUD reaches — power, separation
        /// power, attitude propellant, life support, comms, appendages, crew load, system stops, surface/stop, telemetry, orbit, structure,
        /// parachutes, entry and the vehicle reader's mass figures — read after every frame, at 1× and warped, leaves the loaded flight
        /// bit-identical (the full continuity hash) to the uninterrupted one that read nothing.
        /// </summary>
        [Test]
        public void A_loaded_flight_whose_every_hud_readout_is_read_continues_bit_identically_to_the_unread_uninterrupted_one()
        {
            var kit = new SaveTestKit(LeoReturnStack());
            string saved = kit.Save();
            ulong uninterrupted = Fly(kit.Sim);

            kit.Load(saved);
            TestSimulation sim = kit.Sim;
            VehicleId id = sim.Universe.ActiveVehicleId;
            var stops = new SystemStopReadouts(sim.Universe, sim.Systems, SystemsForecastSettings.Default);
            var separation = new SeparationPowerReadouts(sim.Universe, sim.Stages, sim.PowerReadouts);
            var appendages = new AppendageReadouts(sim.Universe, sim.Parts, sim.Mechanisms);
            var crew = new CrewLoadReadouts(sim.Universe, sim.Parts);
            var chutes = new ParachuteSetReadout[8];
            void ReadAll()
            {
                sim.PowerReadouts.TryGet(id, out _);
                separation.TryGetAfter(id, 0, sim.Universe.Time + 600, sim.Universe.Time + 1800, 3600, out _);
                sim.RcsReadouts.TryGet(id, out _);
                sim.LifeSupportReadouts.TryGet(id, out _);
                sim.CommsReadouts.TryGet(id, out _);
                appendages.TryGet(id, out _);
                crew.TryGet(id, out _);
                stops.TryGetNextStop(id, out _);
                sim.Readouts.TryGet(id, 2.0, out _);
                sim.Telemetry.TryGet(id, out _);
                sim.Orbits.TryGet(id, out _);
                sim.StructureReader.TryGet(id, out _);
                sim.ParachuteReadouts.Read(id, chutes, out _);
                sim.EntryReadouts.TryGet(id, out _);
                if (sim.UniverseReader.TryGetActiveVehicle(out IVehicleReader vehicle))
                {
                    _ = vehicle.Mass + vehicle.ReferencePosition.X + vehicle.CentreOfMass.X + vehicle.Inertia.M00;
                }
            }

            ulong before = StateHash.Of(new object[] { sim.Universe, sim.Inputs });
            ReadAll();
            Assert.That(StateHash.Of(new object[] { sim.Universe, sim.Inputs }), Is.EqualTo(before), "reading every read-out leaves the state as it was");

            Assert.That(Fly(sim, ReadAll), Is.EqualTo(uninterrupted),
                "the loaded flight, every read-out read every frame, continues bit-identically (steps, then rails jumps, systems running)");
        }

        [Test]
        public void Every_field_type_reachable_from_the_state_is_one_the_save_writes()
        {
            var shape = new StateShape();
            var names = new StateTypeNames(shape);
            var unwritable = new List<string>();
            List<StateGraphWalk.Reach> reaches = StateGraphWalk.From(shape, out HashSet<Type> seen);
            foreach (StateGraphWalk.Reach reach in reaches)
            {
                if (!Writable(reach, names))
                {
                    unwritable.Add(reach.ToString());
                }
            }

            Assert.That(unwritable, Is.Empty, "state fields a save could not write (or read back by name)");
            Assert.That(seen.Count, Is.GreaterThan(20));
        }

        /// <summary>
        /// S6 gate-4 S4: a load builds every state class through its parameterless constructor (public or private), so a field a save lacks
        /// keeps the constructor's default — never an uninitialised object. Every class the state graph reaches must have one.
        /// </summary>
        [Test]
        public void Every_state_class_reachable_from_the_state_has_a_parameterless_constructor()
        {
            var missing = new List<string>();
            StateGraphWalk.From(new StateShape(), out HashSet<Type> seen);
            foreach (Type type in seen)
            {
                if (!type.IsValueType && !type.IsAbstract && !type.IsInterface &&
                    type.GetConstructor(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                        null, Type.EmptyTypes, null) == null)
                {
                    missing.Add(type.FullName);
                }
            }

            missing.Sort(string.CompareOrdinal);
            Assert.That(missing, Is.Empty, "state classes without a parameterless constructor (give each a private one)");
        }

        [Test]
        public void A_save_from_another_part_catalogue_is_refused_as_content_changed_naming_the_part()
        {
            var kit = new SaveTestKit(LeoReturnStack());
            string text = kit.Save();
            var altered = new List<PartDefinition>();
            string changed = null;
            foreach (PartDefinition part in TestLv9.Catalog().Parts)
            {
                if (changed == null && kit.Sim.Universe.Vehicles[0].Parts.Exists(p => p.DefinitionId == part.Id))
                {
                    changed = part.Id;
                    // The same part with 1 % more dry mass (a deep copy with one number changed).
                    PartDefinition heavier = new StateCopier(new StateShape()).Copy(part);
                    typeof(PartDefinition).GetField("<DryMass>k__BackingField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        .SetValue(heavier, part.DryMass * 1.01);
                    altered.Add(heavier);
                    continue;
                }

                altered.Add(part);
            }

            var other = new SaveTestKit(kit.Sim, new PartCatalog(altered));
            ContentCheck check = other.Content.Check(other.Decode(text).Document.Content);
            Assert.That(check.Failure, Is.EqualTo(LoadFailure.ContentChanged));
            Assert.That(check.First, Is.EqualTo("part:" + changed));
            Assert.That(check.Count, Is.EqualTo(1));

            altered.RemoveAll(p => p.Id == changed);
            ContentCheck missing = new SaveTestKit(kit.Sim, new PartCatalog(altered)).Content.Check(other.Decode(text).Document.Content);
            Assert.That(missing.Failure, Is.EqualTo(LoadFailure.MissingContent));
            Assert.That(missing.First, Is.EqualTo("part:" + changed));
            Assert.That(kit.Content.Check(kit.Decode(text).Document.Content).Failure, Is.EqualTo(LoadFailure.None), "the same catalogue passes");
        }

        /// <summary>
        /// S6 gate-4 N3: a file may name only the types the state roots and the registered sections reach. A section (read as <c>object</c>)
        /// naming any other Spatium type — here a test class the shape accepts — is a corrupt file, not an object of that type.
        /// </summary>
        [Test]
        public void A_save_naming_a_type_the_state_does_not_hold_is_refused_as_corrupt()
        {
            var kit = new SaveTestKit(LeoReturnStack());
            string text = kit.Save();
            StringAssert.Contains("\"sections\":{}", text);
            string foreign = text.Replace("\"sections\":{}", "\"sections\":{\"probe\":{\"$t\":\"" + typeof(ProbeNode).FullName + "\",\"Name\":\"x\"}}");

            SaveDecodeResult decoded = kit.Decode(foreign);
            Assert.That(decoded.Failure, Is.EqualTo(LoadFailure.Corrupt));
            StringAssert.Contains("sections.probe", decoded.ErrorField);
            Assert.That(kit.Decode(text).Succeeded, Is.True, "the file as written loads");
        }

        [Test]
        public void Damaged_newer_and_foreign_files_are_typed_refusals()
        {
            var kit = new SaveTestKit(LeoReturnStack());
            string text = kit.Save();

            SaveDecodeResult truncated = kit.Decode(text.Substring(0, text.Length * 2 / 3));
            Assert.That(truncated.Failure, Is.EqualTo(LoadFailure.Corrupt));
            Assert.That(truncated.Line, Is.GreaterThan(0), "where it broke");
            Assert.That(truncated.ErrorField, Is.Not.Empty);

            SaveDecodeResult flipped = kit.Decode(text.Replace("\"Situation\":\"Coasting\"", "\"Situation\":\"Hovering\""));
            Assert.That(flipped.Failure, Is.EqualTo(LoadFailure.Corrupt), "an enum name this build lacks is refused, not guessed");
            StringAssert.Contains("Situation", flipped.ErrorField);

            string newer = text.Replace("\"format_version\":" + SaveFormat.Version, "\"format_version\":" + (SaveFormat.Version + 1));
            Assert.That(kit.Decode(newer).Failure, Is.EqualTo(LoadFailure.NewerBuild));
            Assert.That(kit.Codec.ReadHeader(newer).Document.Header.Name, Is.EqualTo("quicksave"), "a newer save still lists by its head");

            string older = text.Replace("\"format_version\":" + SaveFormat.Version, "\"format_version\":0");
            Assert.That(kit.Decode(older).Failure, Is.EqualTo(LoadFailure.OlderFormat), "no migration from 0: refused");

            Assert.That(kit.Decode("{\"craft_id\":\"x\",\"format_version\":2}").Failure, Is.EqualTo(LoadFailure.Unreadable));
            Assert.That(kit.Decode("not json").Failure, Is.EqualTo(LoadFailure.Unreadable));
            Assert.That(kit.Decode(string.Empty).Failure, Is.EqualTo(LoadFailure.Unreadable));
        }

        [Test]
        public void The_list_reads_a_save_head_without_its_state()
        {
            var kit = new SaveTestKit(LeoReturnStack());
            string text = kit.Save();
            SaveDecodeResult head = kit.Codec.ReadHeader(text);
            Assert.That(head.Succeeded, Is.True);
            Assert.That(head.Document.Header.Kind, Is.EqualTo(SaveSlotKind.Quick));
            Assert.That(head.Document.Header.SavedUtc, Is.EqualTo(SaveTestKit.SavedUtc));
            Assert.That(head.Document.Summary.Situation, Is.EqualTo(Situation.Coasting));
            Assert.That(head.Document.Summary.Body, Is.EqualTo(TestBodies.Earth));
            Assert.That(head.Document.Roots, Is.Empty);
            Assert.That(kit.Codec.ReadHeader(text.Substring(0, text.IndexOf("\"state\"", StringComparison.Ordinal))).Succeeded, Is.True,
                "the head reads even when the state is cut off");
        }

        /// <summary>The M6 return stack in a 300 km LEO with the wings and antenna deploying and a hold burning RCS (SystemsCheckpointTests' scene).</summary>
        static TestSimulation LeoReturnStack()
        {
            PartCatalog parts = TestLv9.Catalog();
            TestSimulation sim = TestSimulation.EarthWithoutAir(parts);
            sim.Universe.Restore(TestBodies.GameEpoch, 0, sim.Settings.FixedStep);
            double r = TestBodies.EarthRadius + 300e3;
            VehicleState stack = sim.Spawn(TestLv9.ReturnStack(parts), new Vector3d(r, 0, 0), new Vector3d(0, System.Math.Sqrt(TestBodies.EarthMu / r), 0),
                QuaternionD.Identity, Situation.Coasting);
            sim.Universe.ActiveVehicleId = stack.Id;
            sim.Inputs.Write(stack.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, 0).WithAppendages(DeployCommand.Deploy, DeployCommand.Deploy));
            sim.Steps(50);
            sim.Clock.RequestWarpRate(1);
            sim.Coordinator.Advance(0.5 * sim.Settings.FixedStep); // leave half a step in the accumulator: the carry must travel
            return sim;
        }

        /// <summary>2000 frames at 1×, then 300 at 1000× (rails jumps), calling <paramref name="read"/> after each frame as a HUD would.</summary>
        static ulong Fly(TestSimulation sim, Action read = null)
        {
            for (int i = 0; i < 2000; i++)
            {
                sim.Clock.RequestWarpRate(1);
                sim.Coordinator.Advance(1.0 / 60);
                read?.Invoke();
            }

            for (int i = 0; i < 300; i++)
            {
                sim.Clock.RequestWarpRate(1000);
                sim.Coordinator.Advance(1.0 / 60);
                read?.Invoke();
            }

            return StateHash.Of(new object[] { sim.Universe, sim.Inputs });
        }

        static bool Writable(StateGraphWalk.Reach reach, StateTypeNames names)
        {
            if (reach.Kind == StateKind.Unsupported || (reach.Type.IsArray && reach.Type.GetArrayRank() != 1))
            {
                return false;
            }

            if (reach.Type.IsPrimitive && reach.Type != typeof(IntPtr) && reach.Type != typeof(UIntPtr))
            {
                return true;
            }

            try
            {
                return names.TryResolve(names.NameOf(reach.Type), out Type back) && back == reach.Type;
            }
            catch (NotSupportedException)
            {
                return false;
            }
        }

        static FlightSaveDocument Document(object root) =>
            new FlightSaveDocument(new SaveHeader(SaveFormat.Version, "b", "p", string.Empty, SaveSlotKind.Named, "probe", "f", AutosaveMoment.None, SaveTestKit.SavedUtc),
                null, null, CoordinatorCarry.None, new[] { root }, null);

        static List<int> Keys(Dictionary<int, ProbeNode> map) => new List<int>(map.Keys);
    }

    /// <summary>A state-like holder for the format's edge cases (a Spatium type, so the state walker accepts it).</summary>
    public sealed class Probe
    {
        public double[] Values;
        public float Single;
        public ulong Big;
        public Dictionary<int, ProbeNode> Map;
        public List<ProbeNode> Nodes;
    }

    public sealed class ProbeNode
    {
        public string Name;
        public ProbeNode Next;
    }
}
