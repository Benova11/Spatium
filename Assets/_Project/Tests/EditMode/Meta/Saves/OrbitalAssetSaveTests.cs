using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.OrbitalAssets;
using Spatium.Core.Simulation;
using Spatium.Meta.Saves;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.OrbitalAssets;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Meta.Saves
{
    /// <summary>
    /// The orbital assets through the flight save's format, as a section value allow-listed by <see cref="SaveSectionTypes"/> — the seam
    /// the engine-side section (an <c>IFlightSaveSection</c> over <c>IOrbitalAssetRegistry</c>) will use.
    /// </summary>
    public sealed class OrbitalAssetSaveTests
    {
        const string Key = "orbital-assets";

        [Test]
        public void The_registry_round_trips_through_a_save_bit_for_bit()
        {
            var rig = new AssetRig();
            var shell = new List<OrbitalAssetRecord>();
            rig.Recorder.Constellation(rig.Registry.Reserve(12), "satellite", TestBodies.Earth, EquatorialOrbit.Circular(550e3, 53 * AssetRig.Deg, 0.123456789, 1.0 / 3.0),
                ConstellationLayout.Walker(12, 3, 1), TestBodies.GameEpoch, shell);
            foreach (OrbitalAssetRecord record in shell)
            {
                rig.Registry.Add(record);
            }

            rig.Registry.Remove(shell[5].Id);

            var kit = new SaveTestKit(TestSimulation.EarthWithoutAir(), sections: new SaveSectionTypes(new[] { typeof(OrbitalAssetRegistryState) }));
            FlightSaveDocument plain = kit.Document();
            string text = kit.Codec.Encode(new FlightSaveDocument(plain.Header, plain.Summary, plain.Content, plain.Carry, plain.Roots,
                new[] { new KeyValuePair<string, object>(Key, rig.State) })).Text;

            SaveDecodeResult decoded = kit.Decode(text);
            Assert.That(decoded.Succeeded, Is.True, decoded.Failure + " " + decoded.ErrorField);
            Assert.That(decoded.Document.Sections[0].Key, Is.EqualTo(Key));
            var loaded = (OrbitalAssetRegistryState)decoded.Document.Sections[0].Value;

            var hasher = new StateHasher(kit.Shape);
            Assert.That(hasher.Hash(loaded), Is.EqualTo(hasher.Hash(rig.State)), "every element's bits, every id, the next id");

            var other = new AssetRig();
            other.Registry.Restore(loaded);
            Assert.That(other.Registry.Records.Count, Is.EqualTo(11));
            Assert.That(other.Registry.Reserve(1).Value, Is.EqualTo(13));
            double time = TestBodies.GameEpoch + 200 * TestBodies.Day;
            Assert.That(other.WithJ2.StateAt(shell[7].Id, time), Is.EqualTo(rig.WithJ2.StateAt(shell[7].Id, time)));

            // Without the allow-list entry the same file is refused: a save may name only the types it was told about.
            var strict = new SaveTestKit(TestSimulation.EarthWithoutAir());
            Assert.That(strict.Decode(text).Succeeded, Is.False);
        }
    }
}
