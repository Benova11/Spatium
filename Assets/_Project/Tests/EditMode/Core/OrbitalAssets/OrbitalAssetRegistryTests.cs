using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.OrbitalAssets;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;

namespace Spatium.Tests.EditMode.Core.OrbitalAssets
{
    /// <summary>The registry state as simulation state: one hash for one content, and a copy that is the same state.</summary>
    public sealed class OrbitalAssetRegistryTests
    {
        const double Epoch = TestBodies.GameEpoch;

        static readonly IStateShape Shape = new StateShape();
        static readonly IStateHasher Hasher = new StateHasher(Shape);

        static List<OrbitalAssetRecord> Shell(AssetRig rig, OrbitalAssetId first)
        {
            var records = new List<OrbitalAssetRecord>();
            rig.Recorder.Constellation(first, "satellite", TestBodies.Earth, EquatorialOrbit.Circular(550e3, 53 * AssetRig.Deg, 0, 0),
                new ConstellationLayout(2, 3, 0.1), Epoch, records);
            return records;
        }

        [Test]
        public void The_whole_state_hash_depends_on_what_is_held_not_on_the_order_it_was_added_in()
        {
            var forward = new AssetRig();
            foreach (OrbitalAssetRecord record in Shell(forward, forward.Registry.Reserve(6)))
            {
                forward.Registry.Add(record);
            }

            var backward = new AssetRig();
            List<OrbitalAssetRecord> shell = Shell(backward, backward.Registry.Reserve(6));
            for (int i = shell.Count - 1; i >= 0; i--)
            {
                backward.Registry.Add(shell[i]);
            }

            ulong hash = Hasher.Hash(forward.State);
            Assert.That(Hasher.Hash(backward.State), Is.EqualTo(hash));
            Assert.That(backward.Registry.TryGet(shell[4].Id, out OrbitalAssetRecord found) && ReferenceEquals(found, shell[4]), Is.True);

            // One satellite a millimetre higher is another state.
            OrbitalAssetRecord old = shell[2];
            OrbitalElements e = old.Elements;
            backward.Registry.Remove(old.Id);
            backward.Registry.Add(new OrbitalAssetRecord(old.Id, old.Kind, old.Body, new OrbitalElements(
                e.SemiMajorAxis + 1e-3, e.Eccentricity, e.Inclination, e.LongitudeOfAscendingNode, e.ArgumentOfPeriapsis, e.MeanAnomalyAtEpoch, e.Epoch)));
            Assert.That(Hasher.Hash(backward.State), Is.Not.EqualTo(hash));

            // Removing one and issuing again never reuses its id.
            forward.Registry.Remove(shell[0].Id);
            Assert.That(forward.Registry.Reserve(1).Value, Is.EqualTo(7));
        }

        [Test]
        public void A_checkpoint_copy_restored_into_another_registry_is_the_same_state_and_places_the_assets_the_same()
        {
            var rig = new AssetRig();
            foreach (OrbitalAssetRecord record in Shell(rig, rig.Registry.Reserve(6)))
            {
                rig.Registry.Add(record);
            }

            OrbitalAssetRegistryState copy = new StateCopier(Shape).Copy(rig.State);
            Assert.That(copy.Records[0], Is.Not.SameAs(rig.State.Records[0]), "a deep copy");

            var other = new AssetRig();
            other.Registry.Restore(copy);
            Assert.That(Hasher.Hash(other.State), Is.EqualTo(Hasher.Hash(rig.State)));
            Assert.That(other.Registry.Reserve(1).Value, Is.EqualTo(7), "the id sequence continues");

            double time = Epoch + 90 * TestBodies.Day;
            OrbitalAssetId id = rig.State.Records[3].Id;
            Assert.That(other.WithJ2.StateAt(id, time), Is.EqualTo(rig.WithJ2.StateAt(id, time)));
        }

        /// <summary>A record is held only under an id the registry issued: positive (a record cannot be made with none), reserved, and not held already.</summary>
        [Test]
        public void Only_an_id_the_registry_issued_is_added_and_only_once()
        {
            var rig = new AssetRig();
            OrbitalAssetId issued = rig.Registry.Reserve(1);
            OrbitalAssetRecord At(int id) =>
                rig.Recorder.FromOrbit(new OrbitalAssetId(id), "satellite", TestBodies.Earth, EquatorialOrbit.Circular(550e3, 53 * AssetRig.Deg, 0, 0), Epoch);

            Assert.That(() => rig.Registry.Add(At(-3)), Throws.ArgumentException.With.Message.Contains("positive"));
            Assert.That(() => rig.Registry.Add(At(issued.Value + 1)), Throws.ArgumentException.With.Message.Contains("never issued"));
            rig.Registry.Add(At(issued.Value));
            Assert.That(() => rig.Registry.Add(At(issued.Value)), Throws.ArgumentException.With.Message.Contains("already held"));
            Assert.That(rig.Registry.Records.Count, Is.EqualTo(1));
        }
    }
}
