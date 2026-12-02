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
        [SerializeField] private float heightM;   // how tall the wild body stands at `scale`; written by the setup from the model
        [SerializeField] private string slamClip = "Melee_2H_Attack_Chop"; // attack clip whose hit frame resolves the slam
        [SerializeField] private float slamHitSec = BeatMonster.SlamLeadSec; // where in that clip the blow lands

        // A charger adds a straight-lane charge to its rotation: circle, charge, fan.
        [Header("Charge")]
        [SerializeField] private bool canCharge;
        [SerializeField] private float chargeLengthM = 10f;
        [SerializeField] private float chargeWidthM = 3f;
        public bool CanCharge => canCharge;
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

        public int CompanionHp => companionHp;
        public float CompanionReachM => companionReachM;
        public int CompanionSwingBeats => Mathf.Max(1, companionSwingBeats);
        public int CompanionDamage => companionDamage;
        public float CompanionRangedReachM => companionRangedReachM;
        public int CompanionRangedDamage => companionRangedDamage;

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
        public float HeightM => heightM;
        public string SlamClip => slamClip;
        // Seconds into the slam clip where the blow lands: the clip starts this long before the hit beat.
        public float SlamHitSec => slamHitSec;
    }
}
