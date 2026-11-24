using System;
using UnityEngine;

namespace BeatCatch.Beat
{
    // Companions: joining, formation, their own swings, being hit, and reviving.
    public sealed partial class BeatBattleController
    {
        // A copy of the captured monster's body joins the party; the wild-monster AI is stripped from it.
        private void AddCompanion()
        {
            if (!companionIds.Add(CurrentDef.Id)) return;
            var go = Instantiate(monsterBody.gameObject, transform);
            Destroy(go.GetComponent<BeatMonster>());
            go.name = "Companion_" + CurrentDef.Id;
            go.SetActive(true);
            go.transform.localScale = Vector3.one * CurrentDef.Scale * companionScale;
            go.transform.position = playerT.position - playerT.forward * 2f;
            var body = go.GetComponent<BeatCharacter>();
            body.ShowRenderers(true);
            companions.Add(new BeatCompanion(body, CurrentDef, UnityEngine.Random.Range(0f, MaxCompanionJitterSec)));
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

        // Each unit acts on its own. In attack mode it walks to its own reach from the monster and swings on its own
        // schedule (a few beats apart, a little behind the beat); otherwise it keeps its formation slot beside the player,
        // in pairs (left, right) a little further back each, out of the follow camera's view.
        private void TickCompanions(float dt, double now)
        {
            bool ranged = mode == CommandKind.Ranged;
            bool engaging = (mode == CommandKind.Melee || ranged) && !Groggy && !ballActive && MonsterHp > 0;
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
                Vector3 target = playerT.position - playerT.forward * (0.3f + (slot / 2) * 1.8f) + RightOf(playerT.forward) * (2.4f * side);
                if (engaging)
                {
                    // Stand at this unit's own reach (never inside the monster's body), spread sideways by slot.
                    Vector3 away = BeatMonster.Flat(playerT.position - monsterT.position);
                    away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.back;
                    float reach = ranged ? u.Def.CompanionRangedReachM : u.Def.CompanionReachM;
                    float stand = Mathf.Max(reach * 0.85f, CurrentDef.BodyRadiusM + 0.4f);
                    target = monsterT.position + away * stand + RightOf(-away) * (1.2f * side * (1 + slot / 2));
                }
                slot++;

                if (pushed)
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
                    // Keep walking while the player walks: a slow advance would otherwise make it catch up and stop over and over.
                    bool moving = playerWalking || !arrived;
                    u.Body.SetMoving(moving);
                    Vector3 look = engaging && arrived ? BeatMonster.Flat(monsterT.position - t.position)
                        : moving ? (to.magnitude > 0.05f ? to : BeatMonster.Flat(playerT.forward))
                        : BeatMonster.Flat(monsterT.position - t.position);
                    if (look.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(look);
                }

                // Swing on the unit's own schedule, starting early by the hit time so the blow lands on its beat plus
                // the unit's own lag; a slot it cannot reach is simply skipped.
                double lead = playerHitSec - u.JitterSec;
                if (engaging && now >= config.OffsetSec + u.NextSwingBeat * config.BeatSec - lead)
                {
                    int unitBeat = (int)Math.Floor((now + lead - config.OffsetSec) / config.BeatSec);
                    float swingReach = (ranged ? u.Def.CompanionRangedReachM : u.Def.CompanionReachM) + 0.5f;
                    if (BeatMonster.DistFlat(t.position, monsterT.position) <= swingReach)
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

        // The swing connects (about playerHitSec after it starts) if the monster is still within this unit's reach.
        private void ResolveCompanionHit(BeatCompanion u, double now)
        {
            if (MonsterHp <= 0 || CurrentPhase != Phase.Play) return;
            bool shot = u.HitRanged;
            float reach = (shot ? u.Def.CompanionRangedReachM : u.Def.CompanionReachM) + 0.5f;
            if (BeatMonster.DistFlat(u.Position, monsterT.position) > reach) return;
            if (shot) effects.Tracer(u.Position + Vector3.up * 1.2f, monsterT.position + Vector3.up * 1.2f, new Color(0.6f, 1f, 0.6f));
            ApplyHitOnMonster(now, shot ? u.Def.CompanionRangedDamage : u.Def.CompanionDamage, u.Position, byPlayer: false, stagger: false);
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
