using System;
using UnityEngine;

namespace BeatCatch.Beat
{
    // Companions: joining, formation, their own swings, being hit, and reviving.
    public sealed partial class BeatBattleController
    {
        // The player's box (the animals they own and the five in the party) lives as long as the session, not the run.
        private readonly BeatMonsterBox box = new();
        public BeatMonsterBox Box => box;

        // A copy of that species' roster body joins the party; the wild-monster AI is stripped from it.
        private BeatCompanion SpawnCompanion(OwnedMonster owned)
        {
            var source = Array.Find(roster, s => s.Def.Id == owned.SpeciesId);
            if (source == null) { Debug.LogError($"Beat: '{owned.SpeciesId}' is not in the roster", this); return null; }
            var def = source.Def;
            var go = Instantiate(source.Body.gameObject, transform);
            Destroy(go.GetComponent<BeatMonster>());
            go.name = $"Companion_{def.Id}_{owned.Id}";
            go.SetActive(true);
            go.transform.localScale = Vector3.one * def.Scale * companionScale;
            go.transform.SetPositionAndRotation(FormationSlot(companions.Count), playerT.rotation);
            var body = go.GetComponent<BeatCharacter>();
            body.ShowRenderers(true);
            Settle(body, float.PositiveInfinity);
            return new BeatCompanion(body, def, UnityEngine.Random.Range(0f, MaxCompanionJitterSec), owned);
        }

        // The bodies beside the player are the box's party, in slot order: those leaving are removed, those joining
        // are made, and the ones that stay keep their body (and so their place, their swing schedule and their HP).
        private void SyncCompanions()
        {
            if (roster == null || playerT == null) return;
            var kept = new System.Collections.Generic.List<BeatCompanion>(BeatMonsterBox.PartySize);
            for (int slot = 0; slot < BeatMonsterBox.PartySize; slot++)
            {
                OwnedMonster owned = box.PartyAt(slot);
                if (owned == null) continue;
                BeatCompanion unit = companions.Find(u => u.Owned == owned) ?? SpawnCompanion(owned);
                if (unit != null) kept.Add(unit);
            }
            foreach (var u in companions)
            {
                if (kept.Contains(u)) continue;
                if (u == preyUnit) preyUnit = null;
                if (u.Body != null) Destroy(u.Body.gameObject);
            }
            companions.Clear();
            companions.AddRange(kept);
        }

        // Every run starts with these animals at the player's side when the box is empty (the first run); later runs
        // start with the party the player left. They count as known in the dex, not as captures.
        private void AddStarterCompanions()
        {
            if (box.Stored.Count > 0) return;
            foreach (var id in starterIds)
            {
                var slot = Array.Find(roster, s => s.Def.Id == id);
                if (slot == null) { Debug.LogError($"Beat: starter '{id}' is not in the roster", this); continue; }
                box.Add(id, slot.Def.CompanionHp);
                BeatPokedex.Register(id);
            }
        }

        // Formation beside the player: pairs (left, right), each pair a little further back, out of the camera's view.
        private Vector3 FormationSlot(int slot)
        {
            float side = slot % 2 == 0 ? 1f : -1f;
            return playerT.position - playerT.forward * (0.3f + (slot / 2) * 1.8f) + RightOf(playerT.forward) * (2.4f * side);
        }

        private void ClearCompanions()
        {
            foreach (var u in companions) if (u.Body != null) Destroy(u.Body.gameObject);
            companions.Clear();
        }

        // The next wild monster arrives and the fallen get back on their feet with full HP.
        private void ReviveParty()
        {
            foreach (var u in companions)
            {
                u.Revive();
                u.Body.ResetPose();
            }
        }

        private const float SideStepChance = 0.35f;   // after a melee blow lands
        private const float SideStepDeg = 20f;
        private const float TurnDegPerSec = 540f;
        private const float NeighbourGapM = 1.2f;     // a side step never ends closer to another unit than this
        private readonly System.Collections.Generic.List<Vector3> neighbourSpots = new();

        // Each unit acts on its own. A melee order sends it to its own spot by the monster, where it steps back after a
        // blow and now and then to the side; a ranged order (or none) lets it rest near its place beside the player and
        // follow only when left behind; guarding holds it where it stands. After an attack order it swings or shoots on
        // its own schedule (a few beats apart, a little behind the beat).
        private void TickCompanions(float dt, double now)
        {
            bool ranged = mode == CommandKind.Ranged;
            bool canFight = !Groggy && !ballActive && MonsterHp > 0;
            var stance = BeatLogic.StanceFor(mode, canFight);
            bool attacking = BeatLogic.CompanionsAttack(mode, canFight);
            int slot = 0;   // formation place among the units still standing
            foreach (var u in companions)
            {
                u.Body.Tick(dt);
                if (u.Down) continue;
                if (u.HitAt >= 0 && now >= u.HitAt) { u.HitAt = -1; ResolveCompanionHit(u, now); }

                Transform t = u.Body.transform;
                Vector3 before = t.position;
                float side = slot % 2 == 0 ? 1f : -1f;
                Vector3 target = FormationSlot(slot);
                // The blow of a swing lands playerHitSec after it starts; a shot is released where its own clip lets go.
                float hitSec = ranged ? u.Def.CompanionShotHitSec : playerHitSec;
                double lead = hitSec - u.JitterSec;
                bool engaged = stance == CompanionStance.Engage;
                bool holds = BeatCompanionMotion.HoldsStill(now < u.SwingUntil, u.HitAt >= 0, engaged);
                float toSpot = 0f;

                if (stance == CompanionStance.Hold) u.Motion.Reset();   // guarding: not a step, whatever the player does
                else if (engaged)
                {
                    u.Motion.Reset();
                    // At this unit's own reach (never inside the monster's body), spread sideways by slot. The spot is
                    // picked once, from where the player stood at the order, and measured from the monster's home so a
                    // charge does not drag the animal along.
                    Vector3 away = BeatMonster.Flat(playerT.position - monster.Home);
                    away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.back;
                    float stand = Mathf.Max(u.Def.CompanionReachM * 0.85f, CurrentDef.BodyRadiusM + 0.4f);
                    Vector3 wanted = away * stand + RightOf(-away) * (1.2f * side * (1 + slot / 2));
                    wanted = BeatCompanion.WithinReach(wanted, u.Def.CompanionReachM, CurrentDef.BodyRadiusM + 0.4f);
                    Vector3 spot = u.EngageSpot(monster.Home, monster.Home + wanted);
                    double nextStart = config.OffsetSec + u.NextSwingBeat * config.BeatSec - lead;
                    target = Clear(spot + BeatMonster.Flat(spot - monster.Home).normalized
                        * BeatCompanionMotion.BackOffM(now, u.SwingUntil, nextStart), u.Body.BodyRadiusM);
                    target.y = t.position.y;
                    toSpot = BeatMonster.DistFlat(t.position, target);
                    if (!holds) t.position = Walk(t.position,
                        Vector3.MoveTowards(t.position, target, config.PlayerSpeed * 1.2f * dt), u.Body.BodyRadiusM);
                }
                else
                {
                    u.LeaveEngage();
                    // Stuck behind a wall or a tree, far from the player: it appears at its place beside them.
                    if (BeatCompanionMotion.IsLostBehind(t.position, playerT.position))
                    {
                        Vector3 beside = Clear(target, u.Body.BodyRadiusM);
                        t.position = beside;
                        Settle(u.Body, float.PositiveInfinity);
                        u.Motion.Reset();
                        before = t.position;   // the jump is not a walk: no walk cycle for it
                    }
                    // By a tree or a bank the slot may be somewhere nothing can stand, so it could never be reached.
                    target = Clear(target, u.Body.BodyRadiusM);
                    target.y = t.position.y;
                    var playerAt = new Vector3(playerT.position.x, t.position.y, playerT.position.z);
                    if (!holds) t.position = Walk(t.position, u.Motion.Step(t.position, target, dt, playerAt), u.Body.BodyRadiusM);
                }
                slot++;

                // Walking only when it really moves. A short adjustment in a fight keeps facing the monster (stepping back
                // plays the walk in reverse); a longer move faces where it goes; standing idle it may look around.
                Vector3 moved = BeatMonster.Flat(t.position - before);
                float speed = dt > 0f ? moved.magnitude / dt : 0f;
                bool moving = speed > 0.3f;
                Vector3 toMonster = BeatMonster.Flat(monsterT.position - t.position);
                bool shuffle = engaged && toSpot < 1.5f;
                u.Body.SetMoving(moving, backward: moving && shuffle && Vector3.Dot(moved, toMonster) < 0f,
                    speed: Mathf.Clamp(speed / 3f, 0.6f, RunAnimSpeed));
                Vector3 look = moving && !shuffle ? moved
                    : stance == CompanionStance.Beside && !attacking ? Quaternion.Euler(0f, u.Motion.LookOffsetDeg, 0f) * toMonster
                    : toMonster;
                if (look.sqrMagnitude > 0.0001f)
                    t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(look), TurnDegPerSec * dt);

                // Swing on the unit's own schedule, starting early by the hit time so the blow lands on its beat plus
                // the unit's own lag; a slot it cannot reach is simply skipped.
                if (attacking && now >= config.OffsetSec + u.NextSwingBeat * config.BeatSec - lead)
                {
                    int unitBeat = (int)Math.Floor((now + lead - config.OffsetSec) / config.BeatSec);
                    bool inReach = ranged
                        ? CanShoot(u, u.Motion.Settled)
                        : BeatMonster.DistFlat(t.position, monsterT.position) <= u.Def.CompanionReachM + 0.5f;
                    if (inReach)
                    {
                        Vector3 aim = BeatMonster.Flat(monsterT.position - t.position);
                        if (aim.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(aim);
                        monster.StartBattle();
                        u.HitRanged = ranged;
                        u.Body.Play(ranged ? "Shoot" : "Attack");
                        u.SwingUntil = now + Math.Max(0.45, hitSec + 0.15);   // it holds still until the release is behind it
                        u.HitAt = now + hitSec;
                    }
                    u.NextSwingBeat = BeatLogic.NextScheduledBeat(unitBeat, u.NextSwingBeat, u.Def.CompanionSwingBeats);
                }
            }
        }

        private bool CanShoot(BeatCompanion u, bool settled) =>
            BeatLogic.CompanionCanShoot(BeatMonster.DistFlat(u.Position, monsterT.position), u.Def.CompanionRangedReachM,
                MonsterDistance, config.RangedAttackRangeM, settled);

        // The swing connects (playerHitSec after it starts) or the shot is released (CompanionShotHitSec after) if the
        // monster is still within this unit's reach.
        private void ResolveCompanionHit(BeatCompanion u, double now)
        {
            if (MonsterHp <= 0 || CurrentPhase != Phase.Play) return;
            bool shot = u.HitRanged;
            bool inReach = shot
                ? CanShoot(u, settled: true)
                : BeatMonster.DistFlat(u.Position, monsterT.position) <= u.Def.CompanionReachM + 0.5f;
            if (!inReach) return;
            if (shot) effects.Tracer(u.Position + Vector3.up * 1.2f, monsterT.position + Vector3.up * 1.2f, new Color(0.6f, 1f, 0.6f));
            // Now and then a melee unit works its way sideways; it moves there once the swing is over.
            else if (UnityEngine.Random.value < SideStepChance)
            {
                neighbourSpots.Clear();
                foreach (var other in companions)
                    if (other != u && !other.Down && other.MeleeOffset.HasValue) neighbourSpots.Add(other.MeleeOffset.Value);
                u.ShiftEngage(UnityEngine.Random.value < 0.5f ? -SideStepDeg : SideStepDeg, neighbourSpots, NeighbourGapM);
            }
            ApplyHitOnMonster(now, shot ? u.Def.CompanionRangedDamage : u.Def.CompanionDamage, u.Position, byPlayer: false);
        }

        // The monster's slam reached this unit: HP down, flinch, hit reaction and a small shove away from the monster.
        private void DamageCompanion(BeatCompanion u, double now)
        {
            if (mode == CommandKind.Defend)
            {
                u.Body.Flinch(monster.ShoveDir(u.Position), BlockedFlinchM);
                return;
            }
            u.Hp = Mathf.Max(0, u.Hp - config.DamageOf(monster.CurrentKind));
            Vector3 dir = monster.ShoveDir(u.Position);
            u.Body.Flinch(dir, HitFlinchM);
            u.Body.transform.position = Walk(u.Position, u.Position + dir * 0.8f, u.Body.BodyRadiusM);
            if (u.Down)
            {
                u.HitAt = -1;
                u.Body.Play("Death");
                ShowToast($"{u.Def.DisplayName} 쓰러짐", now);
                return;
            }
            // Playing Hit mid-swing would cut the Attack clip before it lands.
            if (now >= u.SwingUntil) u.Body.Play("Hit");
        }
    }
}
