using System;
using UnityEngine;

namespace BeatCatch.Beat
{
    // Player movement: WASD, the push-back, body collision with the monster and turning the body.
    public sealed partial class BeatBattleController
    {
        private const float PlayerTurnDegPerSec = 720f, PlayerAimDegPerSec = 900f;
        private bool walking;   // the player walked this frame by WASD

        // WASD: W/S forward / back along the camera, A/D sideways, Shift runs; outside a fight the body turns to where it walks. While a push-back is moving the player the keys wait, so holding W cannot cancel the push.
        private void TickMove(float dt)
        {
            Vector2 move = input.Move;
            bool moving = !retreat.Moving && move.sqrMagnitude > 0.01f;
            walking = moving;
            if (moving)
            {
                bool run = input.Run;
                Vector3 step = BeatMove.Step(move, followCam.Forward, run, advanceSpeedMps, runSpeedMps, dt);
                Vector3 before = playerT.position;
                playerT.position = Walk(before, before + step, playerBody.BodyRadiusM);
                // In a fight AimAtMonster keeps the body on the monster, so walking away from it plays the walk clip in reverse.
                if (!FightOpen) playerT.rotation = BeatMove.TurnToward(playerT.rotation, step, PlayerTurnDegPerSec, dt);
                tutorial.Moved(BeatMonster.DistFlat(playerT.position, before));
                playerBody.SetMoving(true, FightOpen && BeatMove.IsBackward(playerT.forward, step), BeatMove.WalkAnimSpeed(run ? runSpeedMps : advanceSpeedMps));
            }
            else playerBody.SetMoving(false);
        }

        // Push-back: while a battle runs the player is pushed half a cell away from the monster every two input turns
        // (and on a successful defend), stepping back still facing it; W walks them in again.
        private void TickRetreat(double now, float dt)
        {
            if (finishRun || !monster.BattleStarted) { retreat.Reset(); return; }
            int beat = (int)Math.Floor((now - config.OffsetSec) / config.BeatSec);
            if (!retreat.Scheduled) retreat.Begin(beat);
            // Past the engage range the push pauses, so a player who stops giving commands does not drift away from the fight.
            // The push sits on the monster's hit beats, so it also waits while the tutorial holds the monster's attacks.
            else retreat.TickSchedule(beat, blocked: Groggy || ballActive || MonsterDistance >= engageRangeM || monster.AttacksHeld);
            // Never past the shot range: a player standing still must keep shooting.
            float d = BeatLogic.ClampPush(retreat.Step(dt), BeatMonster.DistFlat(playerT.position, monster.Home), ShotLimitM);
            if (d <= 0f) return;
            Vector3 away = BeatMonster.Flat(playerT.position - monster.Home);
            away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.back;
            playerT.position = Walk(playerT.position, playerT.position + away * d, playerBody.BodyRadiusM);
            playerBody.SetMoving(true, backward: BeatMove.IsBackward(playerT.forward, away), BeatMove.WalkAnimSpeed(RetreatSpeedMps));
        }

        // Nothing forced on the player (push-back or a blow) moves them further out than this: still inside shot range.
        private float ShotLimitM => config.RangedAttackRangeM - 0.1f;

        // Player and monster bodies collide: the player is pushed out to the sum of both body radii.
        private void SeparatePlayerFromMonster()
        {
            Vector3 m = monsterT.position;
            Vector3 p = playerT.position;
            Vector3 d = BeatMonster.Flat(p - m);
            float min = CurrentDef.BodyRadiusM + config.PlayerBodyRadiusM;
            float dist = d.magnitude;
            if (dist >= min) return;
            Vector3 dir = dist > 0.0001f ? d / dist : Vector3.back;
            playerT.position = new Vector3(m.x + dir.x * min, p.y, m.z + dir.z * min);
        }

        // While a fight is open the body always faces the monster, walking or not, so the arrows fly from where it looks.
        // Outside a fight it turns to the monster only to shoot or throw the ball, standing still; walking, it keeps its heading.
        private void AimAtMonster(double now, float dt)
        {
            if (FightOpen)
            {
                playerT.rotation = BeatMove.TurnToward(playerT.rotation, monsterT.position - playerT.position, PlayerAimDegPerSec, dt);
                return;
            }
            if (walking || retreat.Moving) return;
            if (now >= attackUntil && !ballActive) return;
            playerT.rotation = BeatMove.TurnToward(playerT.rotation, monsterT.position - playerT.position, PlayerAimDegPerSec, dt);
        }

        // Right-hand side of a forward direction in Unity's left-handed space (facing +X, right is -Z).
        private static Vector3 RightOf(Vector3 forward) => Vector3.Cross(Vector3.up, forward);
    }
}
