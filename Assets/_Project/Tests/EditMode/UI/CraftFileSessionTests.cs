using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Spatium.Core.Assembly;
using Spatium.Meta.Crafts;
using Spatium.Tests.EditMode.Core.AssemblyModel;
using Spatium.UI.Assembly;
using HallModel = Spatium.Gameplay.Assembly.AssemblyModel;
using P = Spatium.Tests.EditMode.Core.AssemblyModel.AssemblyTestParts;

namespace Spatium.Tests.EditMode.UI
{
    /// <summary>
    /// The craft file behind the hall (<see cref="CraftFileSession"/>, UX §11): the unsaved mark follows the design against its
    /// file — an edit marks it, undoing back to the saved design clears it, an edit made while the save is writing keeps it, a
    /// stock copy has it until saved — and one file operation runs at a time: the rest are refused as Busy before they change
    /// anything. Over the real assembly model and craft library; the storage holds a write open to put a save in flight.
    /// </summary>
    public sealed class CraftFileSessionTests
    {
        const string StockId = "stock-lv1";

        AssemblyRig _rig;
        GatedCraftStorage _storage;
        CraftFileSession _session;

        [SetUp]
        public void SetUp()
        {
            _rig = new AssemblyRig();
            _storage = new GatedCraftStorage();
            var serializer = new CraftFileSerializer(_rig.Catalog, _rig.Catalog, _rig.Tweakables, CraftMigrationTable.Default);
            var stock = new CraftDocument(StockId, string.Empty, DateTime.MinValue, DateTime.MinValue, string.Empty, "none", default, _rig.Lv1());
            var library = new CraftLibrary(_storage, serializer, new StockCraftList(new[] { stock }), _rig.Catalog);
            var model = new HallModel(_rig.Editor, _rig.Editor, _rig.Rules, _rig.Geometry, _rig.Preview, _rig.Converter, _rig.Settings);
            var screen = new FakeAssemblyScreen();
            var stamp = new FixedFileStamp();
            _session = new CraftFileSession(library, model, screen, screen, new InertHallCommands(), new CraftFileContext(stamp, stamp));
            _session.Present(0);
        }

        [TearDown]
        public void TearDown() => _session.Dispose();

        [Test]
        public void An_edit_marks_the_design_unsaved_and_undoing_back_to_the_saved_design_clears_it()
        {
            _rig.Editor.AddRoot(P.Pod);
            _session.Present(0);
            Assert.That(_session.IsDirty, Is.True, "a new design with parts and no file");

            Assert.That(Run(_session.SaveAsAsync("Rocket", CancellationToken.None)), Is.EqualTo(CraftLoadError.None));
            _session.Present(0);
            Assert.That(_session.IsDirty, Is.False, "saved");

            _rig.Editor.AddPart(P.Tank, "stack_top", new AttachTarget(_rig.Editor.Design.RootInstanceId, "stack_bottom"), 1);
            _session.Present(0);
            Assert.That(_session.IsDirty, Is.True, "edited after the save");

            _rig.Editor.Undo();
            _session.Present(0);
            Assert.That(_session.IsDirty, Is.False, "undone back to the saved design");
        }

        [Test]
        public void An_edit_made_while_the_save_is_writing_stays_unsaved_and_every_other_operation_is_refused_meanwhile()
        {
            _rig.Editor.AddRoot(P.Pod);
            Assert.That(Run(_session.SaveAsAsync("Rocket", CancellationToken.None)), Is.EqualTo(CraftLoadError.None));
            string craftId = _session.CraftId;

            _storage.HoldNextWrite();
            UniTask<CraftLoadError> save = _session.SaveAsync(CancellationToken.None);
            Assert.That(_session.IsBusy, Is.True, "the write is in flight");

            _rig.Editor.AddPart(P.Tank, "stack_top", new AttachTarget(_rig.Editor.Design.RootInstanceId, "stack_bottom"), 1);
            VehicleDesign edited = _rig.Editor.Design;
            _session.Present(0);

            Assert.That(Run(_session.SaveAsync(CancellationToken.None)), Is.EqualTo(CraftLoadError.Busy), "save");
            Assert.That(Run(_session.SaveAsAsync("Other", CancellationToken.None)), Is.EqualTo(CraftLoadError.Busy), "save as");
            Assert.That(_session.Name, Is.EqualTo("Rocket"), "a refused save as renames nothing");
            Assert.That(Run(_session.SaveOverAsync(craftId, "Other", CancellationToken.None)), Is.EqualTo(CraftLoadError.Busy), "replace");
            Assert.That(Run(_session.OpenAsync(StockId, CancellationToken.None)), Is.EqualTo(CraftLoadError.Busy), "open");
            Assert.That(Run(_session.DeleteAsync(craftId, CancellationToken.None)), Is.EqualTo(CraftLoadError.Busy), "delete");
            Assert.That(_session.New(), Is.EqualTo(CraftLoadError.Busy), "new");
            Assert.That(_session.Rename("Other"), Is.EqualTo(CraftLoadError.Busy), "rename");
            Assert.That(_rig.Editor.Design, Is.SameAs(edited), "no refused operation touched the design");

            _storage.ReleaseWrite();
            Assert.That(Run(save), Is.EqualTo(CraftLoadError.None), "the first save completes");
            _session.Present(0);
            Assert.That(_session.IsBusy, Is.False);
            Assert.That(_session.IsDirty, Is.True, "the save wrote the design before the edit");
        }

        [Test]
        public void A_stock_vehicle_opens_as_an_unsaved_copy()
        {
            Assert.That(Run(_session.OpenAsync(StockId, CancellationToken.None)), Is.EqualTo(CraftLoadError.None));
            _session.Present(0);
            Assert.That(_session.CraftId, Is.Empty, "no file");
            Assert.That(_session.IsDirty, Is.True, "a copy is unsaved until saved");
        }

        /// <summary>The operation's result; every await in these runs completes at once or when the test releases the write.</summary>
        static CraftLoadError Run(UniTask<CraftLoadError> operation) => operation.GetAwaiter().GetResult();
    }
}
