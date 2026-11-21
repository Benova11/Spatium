using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Gameplay.Flight;

namespace Spatium.Tests.EditMode.Gameplay.Flight
{
    /// <summary>The PROG selection (planning UX §6.1): the player's choice holds until the context's default changes, and C wraps.</summary>
    public sealed class ProgramSelectionTests
    {
        [Test]
        public void Selection_holds_the_player_s_choice_until_the_context_default_changes()
        {
            var selection = new ProgramSelection();
            var programs = new[] { FlightProgramId.Ascent, FlightProgramId.Execute, FlightProgramId.Descent };

            Assert.That(selection.Current(FlightProgramId.Execute), Is.EqualTo(FlightProgramId.Execute), "default by context");
            selection.Next(programs, FlightProgramId.Execute);
            Assert.That(selection.Current(FlightProgramId.Execute), Is.EqualTo(FlightProgramId.Descent), "C steps to the next");
            selection.Next(programs, FlightProgramId.Execute);
            Assert.That(selection.Current(FlightProgramId.Execute), Is.EqualTo(FlightProgramId.Ascent), "wraps round");
            Assert.That(selection.Current(FlightProgramId.Descent), Is.EqualTo(FlightProgramId.Descent), "the context changed: its default again");
            Assert.That(selection.Current(FlightProgramId.Execute), Is.EqualTo(FlightProgramId.Execute), "the old choice is not restored");
        }
    }
}
