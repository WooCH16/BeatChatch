using BeatCatch.Beat;
using NUnit.Framework;

namespace BeatCatch.Tests.Editor
{
    // After a push-back the advance and melee commands walk the player in again; ranged and defend hold the spot.
    public sealed class BeatWalkInTests
    {
        [Test]
        public void WalksIn_AdvanceAndMelee_True()
        {
            Assert.IsTrue(BeatLogic.WalksIn(CommandKind.Advance));
            Assert.IsTrue(BeatLogic.WalksIn(CommandKind.Melee));
        }

        [Test]
        public void WalksIn_RangedDefendOrNoMode_False()
        {
            Assert.IsFalse(BeatLogic.WalksIn(CommandKind.Ranged));
            Assert.IsFalse(BeatLogic.WalksIn(CommandKind.Defend));
            Assert.IsFalse(BeatLogic.WalksIn(null));
        }
    }
}
