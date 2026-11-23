using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Spatium.Gameplay.Hud;

namespace Spatium.Tests.EditMode.Gameplay.Hud
{
    /// <summary>
    /// The hint flags ride in the flight save (UX living-vehicle §13: once per save; S6 T6): what a flight captured comes back on load — a hint
    /// given before the save stays given after it, one given after the save shows again — and a save without the section resets them.
    /// </summary>
    public sealed class HintSaveSectionTests
    {
        static HintConditions Coasting() => new HintConditions
        {
            ReferenceBody = "Earth", NodeEntryBody = string.Empty, PathEntryBody = string.Empty, OrbitedBody = string.Empty,
            TimeToInterface = double.NaN, ReturnCoastAhead = 6 * 3600.0, WarpRate = 1,
            Systems = new HintSystemsState { ShadowBody = string.Empty, LosBehindBody = string.Empty },
        };

        static void Fire(HintScheduler scheduler, HintConditions c) => scheduler.Update(in c, 0.02, 0.02, false, 20, 4);

        [Test]
        public void The_given_hints_round_trip_through_the_section()
        {
            var flight = new HintScheduler();
            HintConditions pad = Coasting();
            pad.OnPad = true;
            Fire(flight, pad);
            HintConditions shadow = Coasting();
            shadow.Systems.ShadowBody = "Moon";
            Fire(flight, shadow);
            Assert.That(flight.Given(), Is.EquivalentTo(new[] { HintKind.Pad, HintKind.FirstShadow }));

            object saved = new HintSaveSection(flight).Capture();
            Assert.That(saved, Is.InstanceOf<List<string>>(), "plain data the state codec writes");

            // After the save the flight shows another hint; loading the save brings back the flags as they were then.
            HintConditions band = Coasting();
            band.Systems.DeadBandSet = true;
            Fire(flight, band);
            var section = new HintSaveSection(flight);
            section.Restore(new List<string>((List<string>)saved));
            Assert.That(flight.Given(), Is.EquivalentTo(new[] { HintKind.Pad, HintKind.FirstShadow }), "the save's flags, no more");
            Assert.That(flight.Current, Is.EqualTo(HintKind.None), "no hint carried across the load");
            Fire(flight, shadow);
            Assert.That(flight.Current, Is.EqualTo(HintKind.None), "once per save: the shadow hint was given before the save");
            Fire(flight, band);
            Assert.That(flight.Current, Is.EqualTo(HintKind.FirstDeadBand), "given only after the save: it shows again");

            // An unknown name (another build) is ignored; a save without the section resets the flags.
            section.Restore(new List<string> { "NoSuchHint", "Pad" });
            Assert.That(flight.Given().ToArray(), Is.EqualTo(new[] { HintKind.Pad }));
            section.ResetToDefault();
            Assert.That(flight.Given(), Is.Empty);
        }
    }
}
