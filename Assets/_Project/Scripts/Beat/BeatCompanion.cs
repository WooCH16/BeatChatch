using UnityEngine;

namespace BeatCatch.Beat
{
    // One captured monster fighting beside the player. It has its own HP, formation slot and swing schedule;
    // the battle controller moves it and resolves its hits (design: units act independently, on the beat).
    public sealed class BeatCompanion
    {
        // `owned` is the individual in the player's box this body stands for: its HP lives there, so it outlasts the body.
        public BeatCompanion(BeatCharacter body, BeatMonsterDef def, float jitterSec, OwnedMonster owned = null)
        {
            Body = body;
            Def = def;
            Owned = owned ?? new OwnedMonster(0, def.Id, def.CompanionHp);
            JitterSec = jitterSec;
        }

        public BeatCharacter Body { get; }
        public BeatMonsterDef Def { get; }
        public OwnedMonster Owned { get; }
        public int MaxHp => Owned.MaxHp;
        public int Hp { get => Owned.Hp; set => Owned.Hp = value; }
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

        public void LeaveEngage()
        {
            engageOffset = null;
            shiftedDeg = 0f;
        }

        public const float MaxShiftDeg = 40f;
        private float shiftedDeg;   // how far side steps have turned the melee spot from where it was picked

        // A side step: turns the melee spot around the monster, keeping its distance, never far from where it was picked.
        public void ShiftEngage(float degrees, System.Collections.Generic.IReadOnlyList<Vector3> neighbours = null, float minGapM = 0f)
        {
            if (engageOffset == null) return;
            float total = Mathf.Clamp(shiftedDeg + degrees, -MaxShiftDeg, MaxShiftDeg);
            Vector3 next = Quaternion.AngleAxis(total - shiftedDeg, Vector3.up) * engageOffset.Value;
            // Never step in on a neighbour (their spots, relative to the monster too).
            if (neighbours != null)
                foreach (var other in neighbours)
                    if (Vector3.Distance(next, other) < minGapM
                        && Vector3.Distance(next, other) < Vector3.Distance(engageOffset.Value, other)) return;
            engageOffset = next;
            shiftedDeg = total;
        }

        // This unit's melee spot relative to the monster, while it has one.
        public Vector3? MeleeOffset => engageOffset;

        // A melee spot pulled in so the animal can hit from it (a swing connects within reach + 0.5 m), but not closer
        // than `minM` to the monster's centre.
        public static Vector3 WithinReach(Vector3 offset, float reachM, float minM) =>
            Vector3.ClampMagnitude(offset, Mathf.Max(reachM + 0.3f, minM));

        // How it moves while it belongs beside the player.
        public BeatCompanionMotion Motion { get; } = new(() => UnityEngine.Random.value);

        public void Revive()
        {
            LeaveEngage();
            Motion.Reset();
            Hp = MaxHp;
            HitAt = -1;
            SwingUntil = -1;
        }
    }
}
