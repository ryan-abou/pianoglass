using NUnit.Framework;
using PianoGlass.UI;

namespace PianoGlass.Tests.EditMode
{
    /// <summary>The first-time setup's steps (#43).</summary>
    public class SetupFlowTests
    {
        [Test]
        public void AFreshInstallWalksEveryStep()
        {
            var f = new SetupFlow(done: false);
            Assert.AreEqual(SetupStep.Room, f.Step);
            Assert.IsFalse(f.HasBack, "the first step has no Back");
            f.Picked(false);
            Assert.AreEqual(SetupStep.Piano, f.Step);
            f.Picked(false);
            Assert.AreEqual(SetupStep.Keys, f.Step);
            Assert.AreEqual(KeysStepState.Ask, f.Keys);
            f.PlaceKeys();
            Assert.IsFalse(f.Showing, "the panel steps aside while placing the keys");
            f.Tick(false);
            Assert.AreEqual(SetupStep.Keys, f.Step);
            f.Tick(true);
            Assert.AreEqual(SetupStep.Song, f.Step);
            Assert.IsTrue(f.Showing);
            f.Next();
            Assert.IsFalse(f.Active);
            Assert.IsFalse(f.Showing);
        }

        [Test]
        public void KeysPlacedBeforeAskForNextOrPlaceAgain()
        {
            var f = new SetupFlow(false);
            f.Picked(true);
            f.Picked(true);
            Assert.AreEqual(KeysStepState.Placed, f.Keys);
            f.Next();
            Assert.AreEqual(SetupStep.Song, f.Step);
            f.Back(true);
            Assert.AreEqual(SetupStep.Keys, f.Step);
            Assert.AreEqual(KeysStepState.Placed, f.Keys);
            f.PlaceKeys();
            Assert.AreEqual(KeysStepState.Placing, f.Keys);
        }

        [Test]
        public void AnAnchorFoundLateShowsAsPlaced()
        {
            var f = new SetupFlow(false);
            f.Picked(false);
            f.Picked(false);
            f.Tick(true);
            Assert.AreEqual(KeysStepState.Placed, f.Keys);
            f.Tick(false);
            Assert.AreEqual(KeysStepState.Ask, f.Keys);
        }

        [Test]
        public void DoneStaysDoneUntilRestarted()
        {
            var f = new SetupFlow(done: true);
            Assert.IsFalse(f.Active);
            f.Picked(false);
            f.Next();
            Assert.AreEqual(SetupStep.Done, f.Step);
            f.Restart();
            Assert.AreEqual(SetupStep.Room, f.Step);
        }

        [Test]
        public void BackFromThePianoStepIsTheRoom()
        {
            var f = new SetupFlow(false);
            f.Picked(false);
            f.Back(false);
            Assert.AreEqual(SetupStep.Room, f.Step);
        }
    }
}
