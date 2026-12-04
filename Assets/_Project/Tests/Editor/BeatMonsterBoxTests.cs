using NUnit.Framework;

namespace BeatCatch.Beat.Tests
{
    // The monsters the player owns: a storage of individuals (duplicates allowed, each with its own HP) and a party of
    // five slots that point into it. Editing is locked while a fight is open; a capture is never blocked.
    public sealed class BeatMonsterBoxTests
    {
        private BeatMonsterBox box;

        [SetUp]
        public void SetUp() => box = new BeatMonsterBox();

        [Test]
        public void Add_FillsTheFirstFreeSlotsThenOnlyStores()
        {
            OwnedMonster first = box.Add("rabbit", 80);
            for (int i = 1; i < BeatMonsterBox.PartySize; i++) box.Add("boar", 100);
            OwnedMonster sixth = box.Add("wolf", 120);

            Assert.AreEqual(0, box.SlotOf(first));
            Assert.AreEqual(BeatMonsterBox.PartySize, box.PartyCount);
            Assert.AreEqual(-1, box.SlotOf(sixth), "the party is full: the sixth waits in storage");
            Assert.AreEqual(BeatMonsterBox.PartySize + 1, box.Stored.Count);
        }

        [Test]
        public void Add_TakesTheLowestFreeSlot()
        {
            box.Add("rabbit", 80);
            box.Add("boar", 100);
            box.TryUnregister(0);

            OwnedMonster wolf = box.Add("wolf", 120);

            Assert.AreEqual(0, box.SlotOf(wolf));
        }

        [Test]
        public void Add_ReturnsNullWhenTheStorageIsFull()
        {
            for (int i = 0; i < BeatMonsterBox.StorageSize; i++) Assert.IsNotNull(box.Add("rabbit", 80));

            Assert.IsNull(box.Add("rabbit", 80));
            Assert.AreEqual(BeatMonsterBox.StorageSize, box.Stored.Count);
        }

        [Test]
        public void TheSameSpeciesTwice_AreTwoIndividualsWithTheirOwnHp()
        {
            OwnedMonster a = box.Add("rabbit", 80);
            OwnedMonster b = box.Add("rabbit", 80);

            a.Hp = 10;

            Assert.AreNotEqual(a.Id, b.Id);
            Assert.AreEqual(10, a.Hp);
            Assert.AreEqual(80, b.Hp);
        }

        [Test]
        public void Hp_StaysBetweenZeroAndMax()
        {
            OwnedMonster m = box.Add("rabbit", 80);

            m.Hp = 500;
            Assert.AreEqual(80, m.Hp);
            m.Hp = -5;
            Assert.AreEqual(0, m.Hp);
            Assert.IsTrue(m.Down);
        }

        [Test]
        public void TryPlace_PutsAStoredMonsterInAnEmptySlot()
        {
            for (int i = 0; i < BeatMonsterBox.PartySize; i++) box.Add("rabbit", 80);
            OwnedMonster waiting = box.Add("wolf", 120);
            box.TryUnregister(3);

            Assert.IsTrue(box.TryPlace(waiting, 3));

            Assert.AreSame(waiting, box.PartyAt(3));
        }

        [Test]
        public void TryPlace_IntoAnOccupiedSlotSendsTheOccupantBackToStorageOnly()
        {
            OwnedMonster rabbit = box.Add("rabbit", 80);
            for (int i = 1; i < BeatMonsterBox.PartySize; i++) box.Add("boar", 100);
            OwnedMonster waiting = box.Add("wolf", 120);

            Assert.IsTrue(box.TryPlace(waiting, 0));

            Assert.AreSame(waiting, box.PartyAt(0));
            Assert.AreEqual(-1, box.SlotOf(rabbit));
            Assert.Contains(rabbit, (System.Collections.ICollection)box.Stored, "it is still owned");
            Assert.AreEqual(BeatMonsterBox.PartySize, box.PartyCount);
        }

        [Test]
        public void TryPlace_FromAnotherSlotSwapsTheTwo()
        {
            OwnedMonster a = box.Add("rabbit", 80);
            OwnedMonster b = box.Add("boar", 100);

            Assert.IsTrue(box.TryPlace(a, 1));

            Assert.AreSame(a, box.PartyAt(1));
            Assert.AreSame(b, box.PartyAt(0));
        }

        [Test]
        public void TryPlace_FromASlotIntoAnEmptySlotMovesIt()
        {
            OwnedMonster a = box.Add("rabbit", 80);

            Assert.IsTrue(box.TryPlace(a, 4));

            Assert.AreSame(a, box.PartyAt(4));
            Assert.IsNull(box.PartyAt(0));
            Assert.AreEqual(1, box.PartyCount);
        }

        [Test]
        public void TryPlace_RejectsASlotOutOfRangeAndAMonsterThatIsNotOwned()
        {
            OwnedMonster a = box.Add("rabbit", 80);
            var stranger = new OwnedMonster(999, "wolf", 120);

            Assert.IsFalse(box.TryPlace(a, -1));
            Assert.IsFalse(box.TryPlace(a, BeatMonsterBox.PartySize));
            Assert.IsFalse(box.TryPlace(stranger, 2));
            Assert.AreSame(a, box.PartyAt(0));
        }

        [Test]
        public void TryUnregister_EmptiesTheSlotButKeepsTheMonster()
        {
            OwnedMonster a = box.Add("rabbit", 80);

            Assert.IsTrue(box.TryUnregister(0));

            Assert.IsNull(box.PartyAt(0));
            Assert.AreEqual(-1, box.SlotOf(a));
            Assert.AreEqual(1, box.Stored.Count);
        }

        [Test]
        public void TryUnregister_OfAnEmptySlotChangesNothing()
        {
            int changes = 0;
            box.Changed += () => changes++;

            Assert.IsFalse(box.TryUnregister(2));
            Assert.AreEqual(0, changes);
        }

        [Test]
        public void WhileLocked_NothingCanBeEdited_ButACaptureStillComesIn()
        {
            OwnedMonster a = box.Add("rabbit", 80);
            OwnedMonster b = box.Add("boar", 100);
            box.Locked = true;

            Assert.IsFalse(box.TryPlace(a, 1));
            Assert.IsFalse(box.TryUnregister(0));
            OwnedMonster caught = box.Add("wolf", 120);

            Assert.IsNotNull(caught);
            Assert.AreSame(a, box.PartyAt(0));
            Assert.AreSame(b, box.PartyAt(1));
            Assert.AreEqual(2, box.SlotOf(caught));
        }

        [Test]
        public void StoredIndex_IsTheCaptureOrder_AndMinusOneForAMonsterThatIsNotOwned()
        {
            OwnedMonster a = box.Add("rabbit", 80);
            OwnedMonster b = box.Add("rabbit", 80);

            Assert.AreEqual(0, box.StoredIndex(a));
            Assert.AreEqual(1, box.StoredIndex(b));
            Assert.AreEqual(-1, box.StoredIndex(new OwnedMonster(99, "wolf", 120)));
            Assert.AreEqual(-1, box.StoredIndex(null));
        }

        [Test]
        public void Changed_FiresOncePerEdit()
        {
            int changes = 0;
            box.Changed += () => changes++;

            OwnedMonster a = box.Add("rabbit", 80);
            box.Add("boar", 100);
            box.TryPlace(a, 1);
            box.TryUnregister(0);

            Assert.AreEqual(4, changes);
        }

        [Test]
        public void HealParty_RestoresOnlyThoseInTheParty_HealAllRestoresEveryone()
        {
            OwnedMonster inParty = box.Add("rabbit", 80);
            for (int i = 1; i < BeatMonsterBox.PartySize; i++) box.Add("boar", 100);
            OwnedMonster waiting = box.Add("wolf", 120);
            inParty.Hp = 5;
            waiting.Hp = 0;

            box.HealParty();
            Assert.AreEqual(80, inParty.Hp);
            Assert.AreEqual(0, waiting.Hp, "storage does not heal between fights");

            waiting.Hp = 1;
            inParty.Hp = 1;
            box.HealAll();
            Assert.AreEqual(120, waiting.Hp);
            Assert.AreEqual(80, inParty.Hp);
        }
    }
}
