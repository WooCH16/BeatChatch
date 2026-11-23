using UnityEngine;

namespace BeatCatch.Beat
{
    // Values from beat-melee UNITY_PORT.md §2 (web CONFIG). Units: seconds, metres.
    [CreateAssetMenu(menuName = "BeatCatch/Beat Game Config", fileName = "BeatGameConfig")]
    public sealed class BeatGameConfig : ScriptableObject
    {
        [Header("Beat")]
        [SerializeField] private float bpm = 100f;
        [SerializeField] private float windowMs = 100f;
        [SerializeField] private float perfectWindowMs = 80f;   // inside this a key counts as "정확" (bigger drum, combo, damage)
        [SerializeField] private float offsetMs = 0f;

        [Header("Player")]
        [SerializeField] private int playerHp = 100;
        [SerializeField] private int monsterDamage = 10;   // what one monster slam takes from the player or a companion
        [SerializeField] private float playerSpeed = 6f;
        [SerializeField] private float attackRangeM = 3.6f;            // melee reach of the player
        [SerializeField] private float rangedAttackRangeM = 9f;        // how far the player can shoot
        [SerializeField] private float playerScale = 1f;

        [Header("Monster")]
        [SerializeField] private int monsterHp = 150;
        [SerializeField] private float monsterReachM = 7.8f;
        [SerializeField] private float fanRangeM = 9.6f;
        [SerializeField] private float fanHalfAngleDeg = 40f;
        [SerializeField] private float attackLockSec = 0.1f;
        [SerializeField] private float monsterStartRangeM = 4.5f;
        [SerializeField] private float monsterStopM = 3f;
        [SerializeField] private float monsterSpeed = 1.3f;
        [SerializeField] private float gaugeHiddenSec = 0.5f;
        [SerializeField] private float hpBarRangeM = 3.5f;
        [SerializeField] private float monsterScale = 3f;
        [SerializeField] private float monsterBodyRadiusM = 2.2f; // scaled body, used for player/monster collision
        [SerializeField] private float playerBodyRadiusM = 0.4f;

        [Header("Capture")]
        [SerializeField, Range(0f, 1f)] private float captureMin = 0.05f;
        [SerializeField, Range(0f, 1f)] private float captureMax = 0.9f;
        [SerializeField] private float ballFlightSec = 0.6f;
        [SerializeField] private float ballCooldownSec = 1.5f;

        public float Bpm => bpm;
        public float WindowMs => windowMs;
        public float OffsetMs => offsetMs;
        public float BeatSec => 60f / bpm;
        public float WindowSec => windowMs / 1000f;
        public float PerfectWindowSec => perfectWindowMs / 1000f;
        public float OffsetSec => offsetMs / 1000f;

        public int PlayerHp => playerHp;
        public int MonsterDamage => monsterDamage;
        public float PlayerSpeed => playerSpeed;
        public float AttackRangeM => attackRangeM;
        public float RangedAttackRangeM => rangedAttackRangeM;
        public float PlayerScale => playerScale;

        public int MonsterHp => monsterHp;
        public float MonsterReachM => monsterReachM;
        public float FanRangeM => fanRangeM;
        public float FanHalfAngleDeg => fanHalfAngleDeg;
        public float AttackLockSec => attackLockSec;
        public float MonsterStartRangeM => monsterStartRangeM;
        public float MonsterStopM => monsterStopM;
        public float MonsterSpeed => monsterSpeed;
        public float GaugeHiddenSec => gaugeHiddenSec;
        public float HpBarRangeM => hpBarRangeM;
        public float MonsterScale => monsterScale;
        public float MonsterBodyRadiusM => monsterBodyRadiusM;
        public float PlayerBodyRadiusM => playerBodyRadiusM;

        public float CaptureMin => captureMin;
        public float CaptureMax => captureMax;
        public float BallFlightSec => ballFlightSec;
        public float BallCooldownSec => ballCooldownSec;
    }
}
