using UnityEngine;

namespace BeatCatch.Beat
{
    // Per-monster data: dex text plus the stats that differ between monsters.
    // Timing and shared rules stay in BeatGameConfig.
    [CreateAssetMenu(menuName = "BeatCatch/Beat Monster Def", fileName = "BeatMonsterDef")]
    public sealed class BeatMonsterDef : ScriptableObject
    {
        [SerializeField] private string id = "";
        [SerializeField] private string displayName = "";
        [SerializeField, TextArea] private string description = "";
        [SerializeField] private string habitat = "";
        [SerializeField, TextArea] private string traits = "";

        [Header("Stats")]
        [SerializeField] private int maxHp = 150;
        [SerializeField] private float scale = 3f;
        [SerializeField] private float reachM = 7.8f;
        [SerializeField] private float fanRangeM = 9.6f;
        [SerializeField] private float bodyRadiusM = 2.2f;

        // The attacks this monster repeats, in order, and the clip each of the two standing attacks plays with the second
        // in it where the blow lands (a charge plays the run and has no clip of its own).
        [Header("Attacks")]
        [SerializeField] private BeatMonster.AttackKind[] attacks = { BeatMonster.AttackKind.Fan };
        [SerializeField] private string fanClip = "";
        [SerializeField] private float fanHitSec = BeatMonster.SlamLeadSec;
        [SerializeField] private string circleClip = "";
        [SerializeField] private float circleHitSec = BeatMonster.SlamLeadSec;
        public System.Collections.Generic.IReadOnlyList<BeatMonster.AttackKind> Attacks => attacks;
        public string ClipOf(BeatMonster.AttackKind kind) => kind == BeatMonster.AttackKind.Circle ? circleClip : fanClip;
        public float HitSecOf(BeatMonster.AttackKind kind) => kind == BeatMonster.AttackKind.Circle ? circleHitSec : fanHitSec;

        // The size of the lane when this monster's rotation has a charge; the dash ends where it stops.
        [Header("Charge")]
        [SerializeField] private float chargeLengthM = 10f;
        [SerializeField] private float chargeWidthM = 3f;
        public float ChargeLengthM => chargeLengthM;
        public float ChargeWidthM => chargeWidthM;

        // What this monster is like once it has been captured and fights beside the player.
        [Header("As a companion")]
        [SerializeField] private int companionHp = 80;
        [SerializeField] private float companionReachM = 3f;      // swings only when the monster is this close
        [SerializeField] private int companionSwingBeats = 4;     // beats between its swings in attack mode
        [SerializeField] private int companionDamage = 5;         // damage of one melee swing
        [SerializeField] private float companionRangedReachM = 8f;  // how far it shoots in ranged mode
        [SerializeField] private int companionRangedDamage = 3;     // damage of one shot
        [SerializeField] private float companionShotHitSec = 0.2f;  // seconds into its ranged clip where the shot is released

        public int CompanionHp => companionHp;
        public float CompanionReachM => companionReachM;
        public int CompanionSwingBeats => Mathf.Max(1, companionSwingBeats);
        public int CompanionDamage => companionDamage;
        public float CompanionRangedReachM => companionRangedReachM;
        public int CompanionRangedDamage => companionRangedDamage;
        public float CompanionShotHitSec => companionShotHitSec;

        public string Id => id;
        public string DisplayName => displayName;
        public string Description => description;
        public string Habitat => habitat;
        public string Traits => traits;
        public int MaxHp => maxHp;
        public float Scale => scale;
        public float ReachM => reachM;
        public float FanRangeM => fanRangeM;
        public float BodyRadiusM => bodyRadiusM;
    }
}
