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

        private Vector3 MonsterPrey()
        {
            standingAnimals.Clear();
            foreach (var u in companions) if (!u.Down) standingAnimals.Add(u.Position);
            return BeatMonster.PreyPosition(monsterT.position, playerT.position, standingAnimals, config.MonsterStartRangeM);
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
                playerBody.Flash(new Color(0.3f, 0.8f, 1f), 0.25f);
                ShowToast("방어 성공!", now);
                retreat.Push(BeatRetreat.StepM);   // the blow still shoves the guarding player back half a cell
                return;
            }
            PlayerHp = Mathf.Max(0, PlayerHp - config.MonsterDamage);
            playerHitTaken = now;
            playerBody.Flash(Color.red, 0.2f);
            // Playing Hit mid-swing would cut the Attack clip before its hit event and lose the command's damage.
            if (now >= attackUntil) playerBody.Play("Hit");
            Vector3 dir = monster.ShoveDir(playerT.position);
            playerT.position = ClampToRoad(playerT.position + dir * 0.6f);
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
