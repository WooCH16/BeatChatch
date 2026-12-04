using UnityEngine;

namespace BeatCatch.Beat
{
    // The wild monster's slam landing on the player and the party.
    public sealed partial class BeatBattleController
    {
        private void OnMonsterAnimEvent(BeatCharacter from, string key)
        {
            // Only the monster on the field may resolve a hit; events from any other roster body are ignored.
            if (from != monsterBody || key != "monsterHit") return;
            ResolveMonsterSlam(clock.Now);
        }

        private readonly System.Collections.Generic.List<Vector3> standingAnimals = new();
        private readonly System.Collections.Generic.List<BeatCompanion> standingUnits = new();
        private BeatCompanion preyUnit;      // the animal being hunted, kept while no other is clearly nearer
        private const float PreyStickM = 1.2f;

        // How far a hit jerks the drawn model; a guarded blow less.
        private const float HitFlinchM = 0.12f;
        private const float BlockedFlinchM = 0.06f;

        private Vector3 MonsterPrey()
        {
            standingAnimals.Clear();
            standingUnits.Clear();
            foreach (var u in companions)
                if (!u.Down) { standingAnimals.Add(u.Position); standingUnits.Add(u); }
            int i = BeatMonster.PreyIndex(monsterT.position, standingAnimals, config.MonsterStartRangeM,
                standingUnits.IndexOf(preyUnit), PreyStickM);
            preyUnit = i < 0 ? null : standingUnits[i];
            return i < 0 ? playerT.position : standingAnimals[i];
        }

        private void ResolveMonsterSlam(double now)
        {
            if (!monster.Attacking || CurrentPhase != Phase.Play) return;
            Vector3 p = playerT.position;
            if (monster.InArea(p)) DamagePlayer(now);
            foreach (var u in companions)
                if (!u.Down && monster.InArea(u.Position)) DamageCompanion(u, now);
            monster.FinishAttack(now);
            tutorial.MonsterAttackEnded();
        }

        private void DamagePlayer(double now)
        {
            if (mode == CommandKind.Defend)
            {
                playerBody.Flinch(monster.ShoveDir(playerT.position), BlockedFlinchM);
                ShowToast("방어 성공!", now);
                retreat.Push(BeatRetreat.StepM);   // the blow still shoves the guarding player back half a cell
                return;
            }
            PlayerHp = Mathf.Max(0, PlayerHp - config.DamageOf(monster.CurrentKind));
            playerHitTaken = now;
            // Playing Hit mid-swing would cut the Attack clip before its hit event and lose the command's damage.
            if (now >= attackUntil) playerBody.Play("Hit");
            Vector3 dir = monster.ShoveDir(playerT.position);
            playerBody.Flinch(dir, HitFlinchM);
            playerT.position = Walk(playerT.position, BeatMove.Shove(playerT.position, dir * 0.6f, monster.Home, ShotLimitM),
                playerBody.BodyRadiusM);
            ShakeCamera(now, 0.25);
            ShowToast("맞음!", now);
            if (PlayerHp <= 0)
            {
                CurrentPhase = Phase.Lose;
                EndText = "패배";
                playerBody.Play("Death");
            }
        }
    }
}
