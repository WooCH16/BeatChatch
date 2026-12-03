using UnityEngine;

namespace BeatCatch.Beat
{
    // Monster AI (design §6). Waits until the battle starts, then stands its ground, faces the player and,
    // while the player is in range, telegraphs (circle / fan, alternating; a charger charges between them) and sets up the
    // blow. The damage check runs in the controller at the animation hit frame (a charge: on the hit beat).
    public sealed class BeatMonster : MonoBehaviour
    {
        public enum AttackKind { Circle, Fan, Charge }

        // The charge starts this long before the hit beat and crosses its whole lane in ChargeDashSec, so it reaches the
        // player before they can react: only a guard or stepping out of the lane beforehand avoids it.
        public const float ChargeLeadSec = 0.15f;
        public const float ChargeDashSec = 0.35f;

        private BeatGameConfig cfg;
        private BeatMonsterDef def;
        private BeatCharacter body;
        private BeatEffects effects;
        private bool battleStarted;
        private bool attacking;
        private int attackCount;   // attacks begun this fight; the next one is the attackCount-th of the rotation
        private AttackKind nextKind => AttackAt(def.Attacks, attackCount);
        private AttackKind currentKind;
        private double attackStart;
        private double hitTime;
        private Vector3 fanDir;
        private double nextAttackAt = 1;
        private bool facingLocked;
        private bool slamPlayed;
        private bool charging;        // dashing along the lane (the body passes through the player)
        private bool chasing;         // walking toward the player until it is close enough
        private double lastTick = -1;
        private float lastDt;
        private float lastDist;
        private float chaseBlockedSec;   // how long its walking steps have been getting nowhere
        private bool gaveUp;             // the way to the player is blocked: it stopped walking and fights from here
        private float gaveUpDist;        // how far the player was when it gave up
        private Vector3 chargeOrigin;
        private double chargeStart;
        private System.Func<Vector3, Vector3, float, float> laneProbe;
        private float chargeLen;

        public bool BattleStarted => battleStarted;
        // Set by the controller while the tutorial teaches moving and typing: no new attack starts.
        public bool AttacksHeld { get; set; }
        // Set by the controller when no companion is left standing: the monster then walks to a player who has moved off.
        public bool ChasesPlayer { get; set; }
        public bool Attacking => attacking;
        public bool Chasing => chasing;
        public bool Charging => charging;

        // Walking straight at the player has no path finding. A step that got less than a quarter of the way it meant
        // (the controller slid it against a wall, a bank, a rock) counts as blocked; after ChaseGiveUpSec of that the
        // monster stops walking and attacks from where it stands, so a player behind an obstacle cannot shoot it for ever.
        public const float ChaseGiveUpSec = 1f;
        private const float GaveUpMovedM = 1.5f;   // the player moving this much farther or nearer is a new situation

        public static bool IsBlocked(float intendedM, float movedM) => intendedM > 1e-4f && movedM < intendedM * 0.25f;

        // The controller reports each walking step after it has run it through the obstacles.
        public void NoteChaseStep(float intendedM, float movedM)
        {
            if (!chasing) return;
            chaseBlockedSec = IsBlocked(intendedM, movedM) ? chaseBlockedSec + lastDt : 0f;
            if (chaseBlockedSec >= ChaseGiveUpSec)
            {
                gaveUp = true;
                gaveUpDist = lastDist;
                chaseBlockedSec = 0f;
            }
        }
        // Charging: the body passes through the player instead of shoving it along.
        public bool PassesThrough => charging;
        // Where the monster holds its ground: its own position, or the spot a charge started from while it dashes. After the
        // dash it stays where it stopped.
        public Vector3 Home => PassesThrough ? chargeOrigin : transform.position;
        // Which way a blow throws its target: along the charge, else straight away from the monster.
        public Vector3 ShoveDir(Vector3 target) =>
            currentKind == AttackKind.Charge ? fanDir : Flat(target - transform.position).normalized;
        public AttackKind CurrentKind => currentKind;
        public double HitTime => hitTime;
        public Vector3 FanDir => fanDir;
        public Vector3 AttackPoint { get; private set; }

        // Asked how far a body of this monster's size can go from `origin` along `dir` (at most `maxLength`), so a charge
        // stops short of whatever is in its way. Without one the lane is always its full length.
        public void SetLaneProbe(System.Func<Vector3, Vector3, float, float> openLength) => laneProbe = openLength;

        // How long the charge lane is for the attack now under way: the definition's length, cut short where the way is blocked.
        // It follows the aim until the lane locks, then holds, so the gauge, the dash and the damage all use the same value.
        public float ChargeLengthM => chargeLen;

        public static float LaneLength(float open, float full) => Mathf.Clamp(open, 0f, full);

        private float MeasureLane() =>
            laneProbe == null ? def.ChargeLengthM : LaneLength(laneProbe(chargeOrigin, fanDir, def.ChargeLengthM), def.ChargeLengthM);

        public void Init(BeatGameConfig config, BeatMonsterDef monsterDef, BeatCharacter character, BeatEffects fx)
        {
            cfg = config;
            def = monsterDef;
            body = character;
            effects = fx;
            transform.localScale = Vector3.one * def.Scale;
        }

        public void ResetFight()
        {
            battleStarted = false;
            attacking = false;
            charging = false;
            attackCount = 0;
            nextAttackAt = 1;
            facingLocked = false;
            chasing = false;
            gaveUp = false;
            chaseBlockedSec = 0f;
            lastTick = -1;
            effects.HideTelegraph();
            body.ShowRenderers(true);
        }

        public void StartBattle() => battleStarted = true;

        // The hunt is over (the last capture): nothing is fought, so nothing is locked onto either.
        public void EndBattle() => battleStarted = false;

        public void CancelAttack()
        {
            attacking = false;
            charging = false;
            facingLocked = false;
            effects.HideTelegraph();
        }

        // `preyPos` is who it goes for (see PreyPosition); only a charge aims at `playerPos` instead.
        public void Tick(double now, Vector3 playerPos, Vector3 preyPos)
        {
            // Capped: the AI is not ticked while the monster is down, so the first gap after that can be long.
            float dt = lastTick < 0 ? 0f : Mathf.Min((float)(now - lastTick), 0.1f);
            lastTick = now;
            lastDt = dt;
            if (!battleStarted) return;
            if (attacking)
            {
                bool charge = currentKind == AttackKind.Charge;
                // Fan and charge keep aiming at their target while the gauge fills and lock AttackLockSec before the
                // blow, which leaves that long to step out of the locked area. The body turns with the aim.
                bool aimed = currentKind != AttackKind.Circle;
                Vector3 aim = AimTarget(currentKind, preyPos, playerPos);
                if (aimed && !charging)
                {
                    fanDir = AimDir(fanDir, chargeOrigin, aim, now, hitTime, cfg.AttackLockSec);
                    if (charge && now < hitTime - cfg.AttackLockSec) chargeLen = MeasureLane();
                    AttackPoint = PointFor(currentKind, chargeOrigin, fanDir);
                    transform.rotation = Quaternion.LookRotation(fanDir);
                }
                else if (!charging && (!facingLocked || now < hitTime - cfg.AttackLockSec)) FaceTowards(aim);
                if (now >= hitTime - cfg.AttackLockSec) facingLocked = true;
                if (!slamPlayed && now >= hitTime - (charge ? ChargeLeadSec : def.HitSecOf(currentKind)))
                {
                    slamPlayed = true;
                    if (charge) StartCharge(now);
                    else body.Play(currentKind == AttackKind.Circle ? "Circle" : "Slam");   // its own motion for each
                }
                if (charging) TickCharge(now);
                effects.UpdateTelegraph(charge ? chargeOrigin : transform.position, currentKind, fanDir, now - attackStart,
                    hitTime - attackStart, charge ? def.ChargeWidthM : def.ReachM, charge ? chargeLen : def.FanRangeM,
                    cfg.FanHalfAngleDeg, now < hitTime - (aimed ? 0f : cfg.GaugeHiddenSec), AttackPoint);   // an aimed gauge
                    // stays up to the blow, so the locked direction can be seen
                return;
            }
            if (charging) { TickCharge(now); return; }   // the blow is resolved; the dash runs to the end of its lane

            // The monster holds its ground: it only turns to its prey and attacks once the prey is in range. With no
            // companion left it walks to a player who has moved off, and attacks again once it has stopped.
            float dist = DistFlat(transform.position, preyPos);
            lastDist = dist;
            FaceTowards(preyPos);
            if (gaveUp && (dist <= cfg.MonsterStartRangeM || Mathf.Abs(dist - gaveUpDist) > GaveUpMovedM)) gaveUp = false;
            if (ChasesPlayer && !AttacksHeld && !gaveUp) chasing = NextChasing(chasing, dist, cfg.MonsterStartRangeM, cfg.MonsterChaseStopM);
            else chasing = false;
            if (!chasing) chaseBlockedSec = 0f;
            if (chasing)
            {
                Vector3 to = Flat(preyPos - transform.position);
                transform.position += to.normalized * Mathf.Min(cfg.MonsterChaseSpeedMps * dt, dist - cfg.MonsterChaseStopM);
                body.SetMoving(true);
                return;
            }
            body.SetMoving(false);

            // Attacks sit on the measure grid so the player can read the telegraph and answer with a defend command.
            int beatIdx = (int)System.Math.Floor((now - cfg.OffsetSec) / cfg.BeatSec);
            if (!AttacksHeld && (dist <= cfg.MonsterStartRangeM || gaveUp) && now >= nextAttackAt && dist > 0f && BeatLogic.CanStartMonsterAttack(beatIdx))
                BeginAttack(now, AimTarget(nextKind, preyPos, playerPos), beatIdx);
        }

        // The slam animation starts this long before the hit so its hit frame lands on the hit beat.
        public const float SlamLeadSec = 0.3f;

        // Walking starts once the prey is further than `startM` and goes on until it is within `stopM`; in between it keeps
        // doing what it did, so it neither stops short nor starts again at the edge of its range.
        public static bool NextChasing(bool chasing, float dist, float startM, float stopM) =>
            dist > startM || (chasing && dist > stopM + ArrivedSlackM);

        private const float ArrivedSlackM = 0.02f;   // the last step lands on the stop distance up to rounding

        // A monster repeats the attacks its definition lists, in order; with none listed it only fans.
        public static AttackKind AttackAt(System.Collections.Generic.IReadOnlyList<AttackKind> rotation, int index) =>
            rotation.Count == 0 ? AttackKind.Fan : rotation[index % rotation.Count];

        // Who the monster goes for: the nearest standing animal within `rangeM` (so they fall first), else the player.
        // An animal too far to attack must not keep the monster from the player.
        public static Vector3 PreyPosition(Vector3 monsterPos, Vector3 playerPos, System.Collections.Generic.IReadOnlyList<Vector3> animals, float rangeM)
        {
            int i = PreyIndex(monsterPos, animals, rangeM, current: -1, stickM: 0f);
            return i < 0 ? playerPos : animals[i];
        }

        // Which animal to go for (-1: none in range). The one already being hunted is kept unless another is more than
        // `stickM` nearer, so animals stepping back and forth do not make the monster swing between them.
        public static int PreyIndex(Vector3 monsterPos, System.Collections.Generic.IReadOnlyList<Vector3> animals, float rangeM,
            int current, float stickM)
        {
            int best = -1;
            float bestDist = float.PositiveInfinity;
            for (int i = 0; i < animals.Count; i++)
            {
                float d = DistFlat(monsterPos, animals[i]);
                if (d <= rangeM && d < bestDist) { bestDist = d; best = i; }
            }
            if (current < 0 || current >= animals.Count) return best;
            float held = DistFlat(monsterPos, animals[current]);
            return held <= rangeM && held - bestDist <= stickM ? current : best;
        }

        // A charge always runs at the player; the other attacks at the prey.
        public static Vector3 AimTarget(AttackKind kind, Vector3 prey, Vector3 playerPos) =>
            kind == AttackKind.Charge ? playerPos : prey;

        // Where an aimed attack points: at the player until `lockSec` before the blow, then it keeps `current`.
        public static Vector3 AimDir(Vector3 current, Vector3 monsterPos, Vector3 playerPos, double now, double hitTime, double lockSec)
        {
            if (now >= hitTime - lockSec) return current;
            Vector3 d = Flat(playerPos - monsterPos);
            return d.sqrMagnitude > 0.0001f ? d.normalized : current;
        }

        // Ground point the attack lands on: monster centre for a circle, halfway along the fan for a fan, the middle of the
        // lane for a charge.
        private Vector3 PointFor(AttackKind kind, Vector3 center, Vector3 dir)
        {
            if (kind == AttackKind.Circle) return new Vector3(center.x, 0.03f, center.z);
            float mid = kind == AttackKind.Charge ? chargeLen * 0.5f : def.FanRangeM * 0.5f;
            return new Vector3(center.x + dir.x * mid, 0.03f, center.z + dir.z * mid);
        }

        // The charge hits a straight strip `length` long from `origin` along `dir`, `halfWidth` to either side.
        public static bool InChargeLane(Vector3 origin, Vector3 dir, float length, float halfWidth, Vector3 p)
        {
            Vector3 f = Flat(dir).normalized;
            Vector3 d = Flat(p - origin);
            float along = Vector3.Dot(d, f);
            if (along < 0f || along > length) return false;
            return Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, f))) <= halfWidth;
        }

        public void BeginAttack(double now, Vector3 playerPos, int startBeatIdx)
        {
            attacking = true;
            slamPlayed = false;
            facingLocked = false;
            attackStart = now;
            hitTime = cfg.OffsetSec + BeatLogic.MonsterHitBeat(startBeatIdx) * cfg.BeatSec;
            currentKind = nextKind;
            attackCount++;
            fanDir = Flat(playerPos - transform.position).normalized;
            chargeOrigin = transform.position;   // where the monster stands for this attack (and a charge starts from)
            chargeLen = currentKind == AttackKind.Charge ? MeasureLane() : 0f;
            AttackPoint = PointFor(currentKind, chargeOrigin, fanDir);
            body.SetMoving(false);
            FaceTowards(playerPos);
        }

        private void StartCharge(double now)
        {
            // The lane locked AttackLockSec before the blow; the gauge showed where it goes.
            charging = true;
            chargeStart = now;
            transform.rotation = Quaternion.LookRotation(fanDir);
            body.Play("Charge");
        }

        private void TickCharge(double now)
        {
            float k = Mathf.Clamp01((float)((now - chargeStart) / ChargeDashSec));
            transform.position = chargeOrigin + fanDir * (chargeLen * k);
            if (k < 1f) return;
            charging = false;   // it stops where the dash ended; the next Tick turns it to its prey from there
        }

        // Called by the controller once the hit frame (or the fallback time) is reached.
        public void FinishAttack(double now)
        {
            attacking = false;
            facingLocked = false;
            effects.HideTelegraph();
            if (currentKind != AttackKind.Charge) effects.Shockwave(AttackPoint);
            nextAttackAt = now + cfg.BeatSec * (1 + Random.value * 2);
        }

        public bool InArea(Vector3 playerPos)
        {
            if (currentKind == AttackKind.Charge)
                return chargeLen > 0f && InChargeLane(chargeOrigin, fanDir, chargeLen, def.ChargeWidthM * 0.5f, playerPos);
            Vector3 toPlayer = Flat(playerPos - transform.position);
            float dist = toPlayer.magnitude;
            if (currentKind == AttackKind.Circle) return dist <= def.ReachM;
            if (dist > def.FanRangeM) return false;
            if (dist <= 0f) return true;
            float cos = Vector3.Dot(Flat(fanDir).normalized, toPlayer / dist);
            return cos >= Mathf.Cos(cfg.FanHalfAngleDeg * Mathf.Deg2Rad);
        }

        public void FaceTowards(Vector3 target)
        {
            Vector3 d = Flat(target - transform.position);
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d);
        }

        public static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        public static float DistFlat(Vector3 a, Vector3 b) => Flat(a - b).magnitude;
    }
}
