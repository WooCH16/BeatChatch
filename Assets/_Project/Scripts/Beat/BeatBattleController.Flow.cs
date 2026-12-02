using UnityEngine;

namespace BeatCatch.Beat
{
    // Run flow: title, start, pause and resume, resetting a fight and bringing in the next wild monster.
    public sealed partial class BeatBattleController
    {
        public void ShowTitle()
        {
            Started = false;
            Paused = false;
            clock.Stop();
            metronome.Stop();
            SetCursor(true);
        }

        public void StartFight()
        {
            SelectMonster(fightCount % roster.Length);
            fightCount++;
            LastCaptured = null;
            // Each new run shows the tutorial again until it has been finished or skipped once.
            tutorial = new BeatTutorial(active: PlayerPrefs.GetInt(TutorialSeenKey, 0) == 0);
            tutorial.Completed += () => { PlayerPrefs.SetInt(TutorialSeenKey, 1); PlayerPrefs.Save(); };
            ResetFight();
            Started = true;
            Paused = false;
            clock.Begin(0.1);
            metronome.Begin(clock, (float)config.BeatSec, config.OffsetSec);
            SetCursor(false);
            battleCamera.enabled = true;
        }

        public void TogglePause()
        {
            if (!Started || CurrentPhase != Phase.Play) return;
            if (Paused) Resume();
            else
            {
                Paused = true;
                clock.Pause();
                metronome.Stop();
                SetCursor(true);
            }
        }

        public void Resume()
        {
            if (!Paused) return;
            Paused = false;
            InSettings = false;
            clock.Resume();
            metronome.Begin(clock, (float)config.BeatSec, config.OffsetSec);
            SetCursor(false);
        }

        public void QuitToTitle() => ShowTitle();

        private void ResetFight()
        {
            PlayerHp = config.PlayerHp;
            MonsterHp = MonsterMaxHp;
            PlayerHpShown = PlayerHp; PlayerHpLag = PlayerHp;
            MonsterHpShown = MonsterHp; MonsterHpLag = MonsterHp;
            CurrentPhase = Phase.Play;
            EndText = "";
            Groggy = false;
            // The clock restarts, so beat-indexed combo state is cleared as well.
            runner.Reset();
            finishRun = false;
            monstersCaptured = 0;
            attackUntil = -1;
            shotPending = false;
            swingBeat = 0;   // the clock restarts with the fight
            capture.Reset();
            retreat.Reset();
            effects.DestroyBall();
            ball = null;
            Toast = "";
            // Clear timers from the previous run so a restart does not replay shake/flash/toast.
            followCam.Reset();
            playerHitTaken = double.NegativeInfinity;
            monsterHitTaken = double.NegativeInfinity;
            ToastUntilGame = -1;
            if (battleCamera != null) battleCamera.transform.localPosition = Vector3.zero;
            // Player at the arena origin (the road start), facing +X; the first monster waits one encounter ahead.
            playerT.SetPositionAndRotation(ArenaCenter, Quaternion.Euler(0f, 90f, 0f));
            monsterT.SetPositionAndRotation(new Vector3(encounterSpacingM, 0f, 0f) + ArenaCenter, Quaternion.Euler(0f, -90f, 0f));
            ClearCompanions();
            preyUnit = null;
            AddStarterCompanions();
            playerBody.ShowRenderers(true);
            playerBody.ResetPose();   // after a defeat the player is still in the Death state
            monsterBody.ShowRenderers(true);
            monster.ResetFight();
            playerBody.SetMoving(false);
            SettleAll(float.PositiveInfinity);
        }

        // Brings in the next roster monster after a capture; the player keeps HP and position.
        private void NextWildMonster()
        {
            SelectMonster(fightCount % roster.Length);
            fightCount++;
            MonsterHp = MonsterMaxHp;
            MonsterHpShown = MonsterHp;
            MonsterHpLag = MonsterHp;
            monsterHitTaken = double.NegativeInfinity;
            Groggy = false;
            runner.ClearBuffer();
            runner.CancelQueued();
            monster.ResetFight();
            monsterBody.ShowRenderers(true);
            ReviveParty();
            monsterT.SetPositionAndRotation(new Vector3(playerT.position.x + encounterSpacingM, 0f, ArenaCenter.z), Quaternion.Euler(0f, -90f, 0f));
            Settle(monsterBody, float.PositiveInfinity);
        }

        // Only the chosen monster is active in the arena.
        private void SelectMonster(int index)
        {
            for (int i = 0; i < roster.Length; i++)
                roster[i].Body.gameObject.SetActive(i == index);
            var slot = roster[index];
            monsterBody = slot.Body;
            monster = slot.Ai;
            monsterT = slot.Body.transform;
            CurrentDef = slot.Def;
            slot.Body.ResetPose();   // a stale Hit trigger from its last fight must not replay when it comes back
        }

        private void SetCursor(bool visible)
        {
            Cursor.visible = visible;
            Cursor.lockState = visible ? CursorLockMode.None : CursorLockMode.Locked;
        }
    }
}
