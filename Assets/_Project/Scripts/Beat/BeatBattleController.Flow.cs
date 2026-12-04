using System;
using UnityEngine;

namespace BeatCatch.Beat
{
    // Run flow: title, start, pause and resume, resetting a fight and choosing the monster on the field.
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
            LastCaptured = null;
            // For now every new run shows the tutorial. (Showing it only until it has been finished or skipped once is
            // `active: PlayerPrefs.GetInt(TutorialSeenKey, 0) == 0`; the key is still written below.)
            tutorial = new BeatTutorial(active: true);
            tutorial.Completed += () => { PlayerPrefs.SetInt(TutorialSeenKey, 1); PlayerPrefs.Save(); };
            ResetFight();
            Started = true;
            Paused = false;
            clock.Begin(0.1);
            metronome.Begin(clock, (float)config.BeatSec, config.OffsetSec);
            SetCursor(false);
            battleCamera.enabled = true;
            OpenIntroDialogue();   // the guide at the camp gives the quest before anything else happens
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

        // Closes the program (in the editor, which cannot be closed from the game, it leaves Play mode).
        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ResetFight()
        {
            PlayerHp = config.PlayerHp;
            PlayerHpShown = PlayerHp; PlayerHpLag = PlayerHp;
            CurrentPhase = Phase.Play;
            EndText = "";
            Groggy = false;
            // The clock restarts, so beat-indexed combo state is cleared as well.
            runner.Reset();
            finishRun = false;
            monstersCaptured = 0;
            capturedSpecies.Clear();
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
            ToastUntilGame = -1;
            if (battleCamera != null) battleCamera.transform.localPosition = Vector3.zero;
            // The player starts at the map's start spot. Every animal stands at its own site, facing the start; the one
            // nearest is on the field first (and the camera opens on it).
            playerT.SetPositionAndRotation(playerStart, Quaternion.identity);
            Array.Clear(gone, 0, gone.Length);
            Array.Clear(respawnAt, 0, respawnAt.Length);
            for (int i = 0; i < roster.Length; i++)
            {
                roster[i].Body.gameObject.SetActive(true);
                roster[i].Body.ShowRenderers(true);
                roster[i].Ai.ResetFight();
                PlaceMonsterAt(roster[i].Body.transform, SiteAt(i));
                Settle(roster[i].Body, float.PositiveInfinity);
            }
            SelectMonster(NearestMonster(-1));
            Vector3 first = monsterT.position;
            ResetQuest(first);
            playerT.rotation = Facing(playerStart, first);
            followCam.Face(first - playerStart);   // the camera opens on it; from here on it is the player's to turn
            ClearCompanions();
            preyUnit = null;
            AddStarterCompanions();
            box.HealAll();        // a new run starts with everyone they own on their feet
            SyncCompanions();
            playerBody.ShowRenderers(true);
            playerBody.ResetPose();   // after a defeat the player is still in the Death state
            playerBody.SetMoving(false);
            SettleAll(float.PositiveInfinity);
        }

        // A captured monster leaves the field and the party gets back on its feet with full HP; the player keeps HP and
        // position. The nearest of the animals still standing is the one on the field next (none left ends the hunt).
        private void NextWildMonster(double now)
        {
            Groggy = false;
            runner.ClearBuffer();
            runner.CancelQueued();
            ReviveParty();
            int next = NearestMonster(currentIndex);
            if (next < 0) { BeginFinishRun(now); return; }
            SelectMonster(next);
        }

        // A captured animal stands at its own site again once its time is up and the player is not near it. Nothing comes
        // back while a fight is open (resetting it would hide the fight's gauge) or once the hunt is over.
        private void TickRespawns(double now)
        {
            if (finishRun || Groggy || ballActive || monster.BattleStarted) return;
            for (int i = 0; i < roster.Length; i++)
            {
                if (!gone[i] || !BeatCourse.CanRespawn(now, respawnAt[i], playerT.position, SiteAt(i), RespawnClearM)) continue;
                gone[i] = false;
                var body = roster[i].Body;
                body.gameObject.SetActive(true);
                roster[i].Ai.ResetFight();   // also shows its renderers again
                body.ResetPose();
                PlaceMonsterAt(body.transform, SiteAt(i));
                Settle(body, float.PositiveInfinity);
            }
        }

        // While nobody has been shot at, the animal the player stands nearest to is the one on the field: the one in range
        // for the opening shot, and the one whose HP bar shows.
        private void FocusNearestMonster()
        {
            int near = NearestMonster(currentIndex);
            if (near >= 0 && near != currentIndex) SelectMonster(near);
        }

        private int NearestMonster(int current)
        {
            for (int i = 0; i < roster.Length; i++) spots[i] = roster[i].Body.transform.position;
            return BeatCourse.NearestIndex(playerT.position, spots, gone, current, SwitchMarginM);
        }

        // The site of the n-th animal of the roster: the marker named for its kind, else a free one (see BeatCourse.AssignSites).
        private Vector3 SiteAt(int animal) => encounterSites[siteOfAnimal[animal]];

        // An animal waits at `site` facing the player, and the ground round it is read for its attack gauge.
        private void PlaceMonsterAt(Transform animal, Vector3 site)
        {
            animal.SetPositionAndRotation(site, Facing(site, playerT.position));
            WarmAround(site);
        }

        private static Quaternion Facing(Vector3 from, Vector3 to)
        {
            Vector3 d = BeatMonster.Flat(to - from);
            return d.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(d) : Quaternion.identity;
        }

        // Puts the monster on the field: the one the HP bar, the shot range and the fight are about. The animals not yet
        // captured all stay standing in the arena; they only wait.
        private void SelectMonster(int index)
        {
            for (int i = 0; i < roster.Length; i++)
                roster[i].Body.gameObject.SetActive(!gone[i]);
            var slot = roster[index];
            currentIndex = index;
            monsterBody = slot.Body;
            monster = slot.Ai;
            monsterT = slot.Body.transform;
            CurrentDef = slot.Def;
            slot.Body.ResetPose();   // a stale Hit trigger from its last fight must not replay when it comes back
            MonsterHp = MonsterMaxHp;
            MonsterHpShown = MonsterHp; MonsterHpLag = MonsterHp;
            monsterHitTaken = double.NegativeInfinity;
        }

        private void SetCursor(bool visible)
        {
            Cursor.visible = visible;
            Cursor.lockState = visible ? CursorLockMode.None : CursorLockMode.Locked;
        }
    }
}
