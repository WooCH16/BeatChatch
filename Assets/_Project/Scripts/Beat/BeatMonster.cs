using UnityEngine;

namespace BeatCatch.Beat
{
    // Monster AI (design §6). Waits until the first player attack or capture ball, then approaches,
    // telegraphs (circle / fan, alternating) and sets up the slam. The damage check runs in the
    // controller at the animation hit frame.
    public sealed class BeatMonster : MonoBehaviour
    {
        public enum AttackKind { Circle, Fan }

        private BeatGameConfig cfg;
        private BeatMonsterDef def;
        private BeatCharacter body;
        private BeatEffects effects;
        private bool battleStarted;
        private bool attacking;
        private AttackKind nextKind = AttackKind.Circle;
        private AttackKind currentKind;
        private double attackStart;
        private double hitTime;
        private Vector3 fanDir;
        private double hitStunUntil = -1;
        private double nextAttackAt = 1;
        private bool facingLocked;
        private bool slamPlayed;

        public bool BattleStarted => battleStarted;
        public bool Attacking => attacking;
        public AttackKind CurrentKind => currentKind;
        public double HitTime => hitTime;
        public Vector3 FanDir => fanDir;
        public Vector3 AttackPoint { get; private set; }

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
            nextKind = AttackKind.Circle;
            hitStunUntil = -1;
            nextAttackAt = 1;
            facingLocked = false;
            effects.HideTelegraph();
            body.ShowRenderers(true);
        }

        public void StartBattle() => battleStarted = true;

        public void CancelAttack()
        {
            attacking = false;
            facingLocked = false;
            effects.HideTelegraph();
        }


        public void KnockBack(Vector3 fromPos, float metres, float arenaRadius, Vector3 center)
        {
            Vector3 dir = Flat(transform.position - fromPos).normalized;
            transform.position = ClampArena(transform.position + dir * metres, center, arenaRadius);
        }

        public void ApplyHitStun(double now, double untilGameTime)
        {
            body.Play("Hit");
            hitStunUntil = untilGameTime;
        }

        public void Tick(double now, float dt, Vector3 playerPos, Vector3 center, float arenaRadius)
        {
            if (!battleStarted) return;
            if (attacking)
            {
                if (!facingLocked || now < hitTime - cfg.AttackLockSec) FaceTowards(playerPos);
                if (now >= hitTime - cfg.AttackLockSec) facingLocked = true;
                if (!slamPlayed && now >= hitTime - SlamLeadSec) { body.Play("Slam"); slamPlayed = true; }
                effects.UpdateTelegraph(transform.position, currentKind, fanDir, now - attackStart,
                    hitTime - attackStart, def.ReachM, def.FanRangeM, cfg.FanHalfAngleDeg,
                    now < hitTime - cfg.GaugeHiddenSec, AttackPoint);
                return;
            }
            if (now < hitStunUntil) { body.SetMoving(false); return; }

            float dist = DistFlat(transform.position, playerPos);
            if (dist > cfg.MonsterStopM)
            {
                Vector3 dir = Flat(playerPos - transform.position).normalized;
                transform.position = ClampArena(transform.position + dir * def.MoveSpeed * dt, center, arenaRadius);
                FaceTowards(playerPos);
                body.SetMoving(true);
            }
            else
            {
                body.SetMoving(false);
            }

            // Attacks sit on the measure grid so the player can read the telegraph and answer with a defend command.
            int beatIdx = (int)System.Math.Floor((now - cfg.OffsetSec) / cfg.BeatSec);
            if (dist <= cfg.MonsterStartRangeM && now >= nextAttackAt && dist > 0f && BeatLogic.CanStartMonsterAttack(beatIdx))
                BeginAttack(now, playerPos, beatIdx);
        }

        // The slam animation starts this long before the hit so its hit frame lands on the hit beat.
        public const float SlamLeadSec = 0.3f;

        public void BeginAttack(double now, Vector3 playerPos, int startBeatIdx)
        {
            attacking = true;
            slamPlayed = false;
            facingLocked = false;
            attackStart = now;
            hitTime = cfg.OffsetSec + BeatLogic.MonsterHitBeat(startBeatIdx) * cfg.BeatSec;
            currentKind = nextKind;
            nextKind = nextKind == AttackKind.Circle ? AttackKind.Fan : AttackKind.Circle;
            fanDir = Flat(playerPos - transform.position).normalized;
            // Ground point the attack lands on: monster centre for a circle, halfway along the fan for a fan.
            Vector3 center = transform.position;
            AttackPoint = currentKind == AttackKind.Circle
                ? new Vector3(center.x, 0.03f, center.z)
                : new Vector3(center.x + fanDir.x * def.FanRangeM * 0.5f, 0.03f, center.z + fanDir.z * def.FanRangeM * 0.5f);
            body.SetMoving(false);
            FaceTowards(playerPos);
        }

        // Called by the controller once the hit frame (or the fallback time) is reached.
        public void FinishAttack(double now)
        {
            attacking = false;
            facingLocked = false;
            effects.HideTelegraph();
            effects.Shockwave(AttackPoint);
            nextAttackAt = now + cfg.BeatSec * (1 + Random.value * 2);
        }

        public bool InArea(Vector3 playerPos)
        {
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

        // radius <= 0 means free roam (no arena limit).
        public static Vector3 ClampArena(Vector3 p, Vector3 center, float radius)
        {
            if (radius <= 0f) return p;
            Vector3 local = p - center;
            local.x = Mathf.Clamp(local.x, -radius, radius);
            local.z = Mathf.Clamp(local.z, -radius, radius);
            return new Vector3(center.x + local.x, p.y, center.z + local.z);
        }
    }
}
