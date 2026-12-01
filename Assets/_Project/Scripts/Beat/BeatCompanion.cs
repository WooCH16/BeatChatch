using UnityEngine;

namespace BeatCatch.Beat
{
    // One captured monster fighting beside the player. It has its own HP, formation slot and swing schedule;
    // the battle controller moves it and resolves its hits (design: units act independently, on the beat).
    public sealed class BeatCompanion
    {
        public BeatCompanion(BeatCharacter body, BeatMonsterDef def, float jitterSec)
        {
            Body = body;
            Def = def;
            MaxHp = Mathf.Max(1, def.CompanionHp);
            Hp = MaxHp;
            JitterSec = jitterSec;
        }

        public BeatCharacter Body { get; }
        public BeatMonsterDef Def { get; }
        public int MaxHp { get; }
        public int Hp { get; set; }
        public bool Down => Hp <= 0;
        public Vector3 Position => Body.transform.position;

        // Each unit lags the beat by its own small amount, so the party does not move as one block.
        public float JitterSec { get; }
        public int NextSwingBeat { get; set; }
        public double HitAt { get; set; } = -1;        // game time at which the current swing connects
        public double SwingUntil { get; set; } = -1;   // a hit reaction must not cut the swing before it lands
        public bool HitRanged { get; set; }            // the swing in flight is a shot, not a melee blow

        private Vector3? engageOffset;   // this unit's melee spot, relative to the monster

        // The first call of a melee order picks `wanted`; later calls keep that spot, so the player walking around the
        // monster does not swing the animal around with it.
        public Vector3 EngageSpot(Vector3 monsterPos, Vector3 wanted)
        {
            engageOffset ??= wanted - monsterPos;
            return monsterPos + engageOffset.Value;
        }

        public void LeaveEngage() => engageOffset = null;

        public void Revive()
        {
            LeaveEngage();
            Hp = MaxHp;
            HitAt = -1;
            SwingUntil = -1;
        }
    }
}
