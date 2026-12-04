using UnityEngine;

namespace BeatCatch.Beat
{
    // Values from beat-melee UNITY_PORT.md §2 (web CONFIG). Units: seconds, metres.
    [CreateAssetMenu(menuName = "BeatCatch/Beat Game Config", fileName = "BeatGameConfig")]
    public sealed class BeatGameConfig : ScriptableObject
    {
        [Header("Beat")]
        [SerializeField] private float bpm = 120f;               // one beat 0.5 s
        [SerializeField] private float windowMs = 210f;          // must stay under half a beat (250 ms at 120 BPM)
        [SerializeField] private float perfectWindowMs = 80f;   // inside this a key counts as "정확" (bigger drum, combo, damage)
        [SerializeField] private float offsetMs = 0f;

        [Header("Player")]
        [SerializeField] private int playerHp = 100;
        [SerializeField] private float playerSpeed = 6f;
        [SerializeField] private float attackRangeM = 3.6f;            // melee reach of the player
        [SerializeField] private float rangedAttackRangeM = 9f;        // how far the player can shoot

        [Header("Monster")]
        // What one monster blow takes from the player or a companion, by attack (fan, wide circle, fan, charge).
        [SerializeField] private int fanDamage = 10;
        [SerializeField] private int circleDamage = 30;
        [SerializeField] private int chargeDamage = 20;
        [SerializeField] private int monsterHp = 150;
        [SerializeField] private float fanHalfAngleDeg = 40f;
        [SerializeField] private float attackLockSec = 0.2f;   // fan / charge stop aiming at the player this long before the blow
        [SerializeField] private float monsterStartRangeM = 4.5f;
        // With no companion standing the monster walks toward a player further than the start range, and stops this close.
        [SerializeField] private float monsterChaseStopM = 3.5f;
        [SerializeField] private float monsterChaseSpeedMps = 3f;
        [SerializeField] private float gaugeHiddenSec = 0.5f;
        [SerializeField] private float hpBarRangeM = 9f;   // the monster HP bar shows from this close (the shooting range)
        [SerializeField] private float playerBodyRadiusM = 0.4f;

        [Header("Capture")]
        [SerializeField, Range(0f, 1f)] private float captureMin = 0.05f;
        [SerializeField, Range(0f, 1f)] private float captureMax = 0.9f;
        [SerializeField] private float ballFlightSec = 0.6f;
        [SerializeField] private float ballCooldownSec = 1.5f;

        public float Bpm => bpm;
        public float BeatSec => 60f / bpm;
        public float WindowSec => windowMs / 1000f;
        public float PerfectWindowSec => perfectWindowMs / 1000f;
        public float OffsetSec => offsetMs / 1000f;

        public int PlayerHp => playerHp;
        public int DamageOf(BeatMonster.AttackKind kind) => kind switch
        {
            BeatMonster.AttackKind.Fan => fanDamage,
            BeatMonster.AttackKind.Circle => circleDamage,
            _ => chargeDamage,
        };
        public float PlayerSpeed => playerSpeed;
        public float AttackRangeM => attackRangeM;
        public float RangedAttackRangeM => rangedAttackRangeM;

        public int MonsterHp => monsterHp;
        public float FanHalfAngleDeg => fanHalfAngleDeg;
        public float AttackLockSec => attackLockSec;
        public float MonsterStartRangeM => monsterStartRangeM;
        public float MonsterChaseStopM => monsterChaseStopM;
        public float MonsterChaseSpeedMps => monsterChaseSpeedMps;
        public float GaugeHiddenSec => gaugeHiddenSec;
        public float HpBarRangeM => hpBarRangeM;
        public float PlayerBodyRadiusM => playerBodyRadiusM;

        public float CaptureMin => captureMin;
        public float CaptureMax => captureMax;
        public float BallFlightSec => ballFlightSec;
        public float BallCooldownSec => ballCooldownSec;
    }
}
