using System;
using UnityEngine;

namespace BeatCatch.Beat
{
    // Companions: joining, formation, their own swings, being hit, and reviving.
    public sealed partial class BeatBattleController
    {
        // A copy of that species' roster body joins the party; the wild-monster AI is stripped from it.
        private void AddCompanion(MonsterSlot source)
        {
            var def = source.Def;
            if (!companionIds.Add(def.Id)) return;
            var go = Instantiate(source.Body.gameObject, transform);
            Destroy(go.GetComponent<BeatMonster>());
            go.name = "Companion_" + def.Id;
            go.SetActive(true);
            go.transform.localScale = Vector3.one * def.Scale * companionScale;
            go.transform.SetPositionAndRotation(FormationSlot(companions.Count), playerT.rotation);
            var body = go.GetComponent<BeatCharacter>();
            body.ShowRenderers(true);
            companions.Add(new BeatCompanion(body, def, UnityEngine.Random.Range(0f, MaxCompanionJitterSec)));
        }

        // Every run starts with these animals at the player's side; they count as known in the dex, not as captures.
        private void AddStarterCompanions()
        {
            foreach (var id in starterIds)
            {
                var slot = Array.Find(roster, s => s.Def.Id == id);
                if (slot == null) { Debug.LogError($"Beat: starter '{id}' is not in the roster", this); continue; }
                AddCompanion(slot);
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
            companionIds.Clear();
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

        // Each unit acts on its own. A melee order sends it to its own reach from the monster; a ranged order (or none)
        // keeps it in its formation slot beside the player; guarding holds it where it stands. After an attack order it
        // swings or shoots on its own schedule (a few beats apart, a little behind the beat).
        private void TickCompanions(float dt, double now)
        {
            bool ranged = mode == CommandKind.Ranged;
            bool canFight = !Groggy && !ballActive && MonsterHp > 0;
            var stance = BeatLogic.StanceFor(mode, canFight);
            bool attacking = BeatLogic.CompanionsAttack(mode, canFight);
            int slot = 0;   // formation place among the units still standing
            Vector3 step = retreatStep;
            bool pushed = step.sqrMagnitude > 0f;
            retreatStep = Vector3.zero;   // used once, so a frame outside Play never repeats it
            foreach (var u in companions)
            {
                u.Body.Tick(dt);
                if (u.Down) continue;
                if (u.HitAt >= 0 && now >= u.HitAt) { u.HitAt = -1; ResolveCompanionHit(u, now); }

                Transform t = u.Body.transform;
                float side = slot % 2 == 0 ? 1f : -1f;
                Vector3 target = FormationSlot(slot);
                bool engaged = stance == CompanionStance.Engage;
                if (engaged)
                {
                    // Stand at this unit's own reach (never inside the monster's body), spread sideways by slot. The spot
                    // is picked once, from where the player stood at the order, and measured from the monster's home so
                    // a charge does not drag the animal along.
                    Vector3 away = BeatMonster.Flat(playerT.position - monster.Home);
                    away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.back;
                    float stand = Mathf.Max(u.Def.CompanionReachM * 0.85f, CurrentDef.BodyRadiusM + 0.4f);
                    target = u.EngageSpot(monster.Home, monster.Home + away * stand + RightOf(-away) * (1.2f * side * (1 + slot / 2)));
                }
                else if (stance == CompanionStance.Beside) u.LeaveEngage();   // guarding keeps the spot
                slot++;

                if (stance == CompanionStance.Hold)
                {
                    // Guarding: stays on its spot, facing the monster, whatever the player does.
                    u.Body.SetMoving(false);
                    Vector3 face = BeatMonster.Flat(monsterT.position - t.position);
                    if (face.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(face);
                }
                else if (pushed && !engaged)
                {
                    // The party is pushed back together: step back the player's distance, still facing the monster.
                    t.position = ClampToRoad(t.position + step);
                    u.Body.SetMoving(true, backward: true);
                    Vector3 face = BeatMonster.Flat(monsterT.position - t.position);
                    if (face.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(face);
                }
                else
                {
                    Vector3 to = BeatMonster.Flat(target - t.position);
                    bool arrived = to.magnitude <= 0.3f;
                    if (to.sqrMagnitude > 0.0001f) t.position += to.normalized * Mathf.Min(to.magnitude, config.PlayerSpeed * 1.2f * dt);
                    // Beside the player, keep walking while the player walks: a slow advance would otherwise make it catch up
                    // and stop over and over. A fighting animal moves only for itself.
                    bool moving = (playerWalking && !engaged) || !arrived;
                    u.Body.SetMoving(moving);
                    Vector3 look = attacking && arrived ? BeatMonster.Flat(monsterT.position - t.position)
                        : moving ? (to.magnitude > 0.05f ? to : BeatMonster.Flat(playerT.forward))
                        : BeatMonster.Flat(monsterT.position - t.position);
                    if (look.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(look);
                }

                // Swing on the unit's own schedule, starting early by the hit time so the blow lands on its beat plus
                // the unit's own lag; a slot it cannot reach is simply skipped.
                double lead = playerHitSec - u.JitterSec;
                if (attacking && now >= config.OffsetSec + u.NextSwingBeat * config.BeatSec - lead)
                {
                    int unitBeat = (int)Math.Floor((now + lead - config.OffsetSec) / config.BeatSec);
                    float distToSlot = BeatMonster.DistFlat(t.position, target);
                    bool inReach = ranged
                        ? CanShootFromSlot(u, distToSlot)
                        : BeatMonster.DistFlat(t.position, monsterT.position) <= u.Def.CompanionReachM + 0.5f;
                    if (inReach)
                    {
                        monster.StartBattle();
                        u.HitRanged = ranged;
                        u.Body.Play(ranged ? "Shoot" : "Attack");
                        u.SwingUntil = now + 0.45;
                        u.HitAt = now + playerHitSec;
                    }
                    u.NextSwingBeat = BeatLogic.NextScheduledBeat(unitBeat, u.NextSwingBeat, u.Def.CompanionSwingBeats);
                }
            }
        }

        private bool CanShootFromSlot(BeatCompanion u, float distToSlot) =>
            BeatLogic.CompanionCanShoot(BeatMonster.DistFlat(u.Position, monsterT.position), u.Def.CompanionRangedReachM,
                MonsterDistance, config.RangedAttackRangeM, distToSlot);

        // The swing connects (about playerHitSec after it starts) if the monster is still within this unit's reach.
        private void ResolveCompanionHit(BeatCompanion u, double now)
        {
            if (MonsterHp <= 0 || CurrentPhase != Phase.Play) return;
            bool shot = u.HitRanged;
            bool inReach = shot
                ? CanShootFromSlot(u, 0f)
                : BeatMonster.DistFlat(u.Position, monsterT.position) <= u.Def.CompanionReachM + 0.5f;
            if (!inReach) return;
            if (shot) effects.Tracer(u.Position + Vector3.up * 1.2f, monsterT.position + Vector3.up * 1.2f, new Color(0.6f, 1f, 0.6f));
            ApplyHitOnMonster(now, shot ? u.Def.CompanionRangedDamage : u.Def.CompanionDamage, byPlayer: false);
        }

        // The monster's slam reached this unit: HP down, flash, hit reaction and a small shove away from the monster.
        private void DamageCompanion(BeatCompanion u, double now)
        {
            if (mode == CommandKind.Defend)
            {
                u.Body.Flash(new Color(0.3f, 0.8f, 1f), 0.25f);
                return;
            }
            u.Hp = Mathf.Max(0, u.Hp - config.MonsterDamage);
            u.Body.Flash(Color.red, 0.2f);
            Vector3 dir = monster.ShoveDir(u.Position);
            u.Body.transform.position = ClampToRoad(u.Position + dir * 0.8f);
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
