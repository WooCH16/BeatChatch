using System;
using System.Collections.Generic;

namespace BeatCatch.Beat
{
    // One captured individual: its species, its own HP and a number that tells it from others of the same species.
    public sealed class OwnedMonster
    {
        private int hp;

        public OwnedMonster(int id, string speciesId, int maxHp)
        {
            Id = id;
            SpeciesId = speciesId;
            MaxHp = Math.Max(1, maxHp);
            hp = MaxHp;
        }

        public int Id { get; }
        public string SpeciesId { get; }
        public int MaxHp { get; }
        public int Hp { get => hp; set => hp = Math.Max(0, Math.Min(MaxHp, value)); }
        public bool Down => hp <= 0;
    }

    // Everything the player owns: a storage of individuals (duplicates allowed) and a party of PartySize slots that point
    // into it. Plain C# so the rules can be tested without the scene; the controller turns the party into bodies.
    public sealed class BeatMonsterBox
    {
        public const int PartySize = 5;
        public const int StorageSize = 30;

        private readonly List<OwnedMonster> stored = new();
        private readonly OwnedMonster[] party = new OwnedMonster[PartySize];
        private int nextId = 1;

        public event Action Changed;

        // While a fight is open the party and the storage cannot be rearranged (a capture still comes in).
        public bool Locked { get; set; }

        public IReadOnlyList<OwnedMonster> Stored => stored;
        public int PartyCount { get { int n = 0; foreach (var m in party) if (m != null) n++; return n; } }

        public OwnedMonster PartyAt(int slot) => slot >= 0 && slot < PartySize ? party[slot] : null;
        public int SlotOf(OwnedMonster m) => m == null ? -1 : Array.IndexOf(party, m);

        // Where it stands in the storage (capture order), -1 when it is not owned.
        public int StoredIndex(OwnedMonster m) => m == null ? -1 : stored.IndexOf(m);

        // A new capture: it takes the lowest free party slot, or waits in storage when the party is full.
        // Null when the storage itself is full.
        public OwnedMonster Add(string speciesId, int maxHp)
        {
            if (stored.Count >= StorageSize) return null;
            var m = new OwnedMonster(nextId++, speciesId, maxHp);
            stored.Add(m);
            int free = Array.IndexOf(party, null);
            if (free >= 0) party[free] = m;
            Changed?.Invoke();
            return m;
        }

        // Puts an owned monster in a party slot. Whoever stood there swaps into the slot it left, or, when it came from
        // storage, goes back to storage (it is still owned).
        public bool TryPlace(OwnedMonster m, int slot)
        {
            if (Locked || slot < 0 || slot >= PartySize || m == null || !stored.Contains(m)) return false;
            int from = SlotOf(m);
            if (from == slot) return true;
            OwnedMonster displaced = party[slot];
            party[slot] = m;
            if (from >= 0) party[from] = displaced;
            Changed?.Invoke();
            return true;
        }

        // Takes the monster out of the party; it stays owned.
        public bool TryUnregister(int slot)
        {
            if (Locked || slot < 0 || slot >= PartySize || party[slot] == null) return false;
            party[slot] = null;
            Changed?.Invoke();
            return true;
        }

        public void HealParty()
        {
            foreach (var m in party) if (m != null) m.Hp = m.MaxHp;
        }

        public void HealAll()
        {
            foreach (var m in stored) m.Hp = m.MaxHp;
        }
    }
}
