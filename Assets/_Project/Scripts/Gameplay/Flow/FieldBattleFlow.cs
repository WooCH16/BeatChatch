using System;
using System.Collections;
using System.Collections.Generic;
using BeatCatch.Audio;
using BeatCatch.Data;
using BeatCatch.Field;
using BeatCatch.Input;
using BeatCatch.Inventory;
using BeatCatch.Presentation;
using BeatCatch.Rhythm;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeatCatch.Flow
{
    public enum FieldBattleState { LoadingField, Field, EnteringBattle, Battle, Reaction, Result, Returning, StartScreen }

    public sealed class FieldBattleFlow : MonoBehaviour
    {
        [SerializeField] private GameInputReader input;
        [SerializeField] private InputModeController modes;
        [SerializeField] private FieldPlayerMovement player;
        [SerializeField] private FieldCameraRig cameraRig;
        [SerializeField] private RhythmAudioPlayer audioPlayer;
        [SerializeField] private RhythmJudgementController judgement;
        [SerializeField] private RhythmClock clock;
        [SerializeField] private GameProgress progress;
        [SerializeField] private string fieldScene = "Assets/_Project/Scenes/Field/FieldValidation.unity";
        [SerializeField] private string battleScene = "Assets/_Project/Scenes/Battle/BattleValidation.unity";
        public FieldBattleState State { get; private set; } = FieldBattleState.LoadingField;
        public bool IsPaused { get; private set; }
        private bool modalOpen;
        private int modalClosedFrame = -1;
        public bool ModalOpen
        {
            get => modalOpen;
            set { if (modalOpen && !value) modalClosedFrame = Time.frameCount; modalOpen = value; }
        }
        public MonsterActor CurrentMonster { get; private set; }
        public MonsterActor Target { get; private set; }
        public FieldSceneBindings Field { get; private set; }
        public CaptureResult LastResult { get; private set; }
        public int EncounterCount { get; private set; }
        public int BattleStartCount { get; private set; }
        public int ResultCount { get; private set; }
        public int ReturnCount { get; private set; }
        public IReadOnlyList<MonsterInstance> Captured => progress != null ? progress.Captured : captured;
        public event Action Changed;
        private readonly List<MonsterInstance> captured = new List<MonsterInstance>();
        private Vector3 returnPosition, monsterPosition;
        private Quaternion returnRotation, monsterRotation;
        private double lastMotionTime;
        private void OnEnable()
        {
            input.InteractRequested += Interact;
            input.PauseRequested += Pause;
            input.CancelRequested += Cancel;
            judgement.Judged += OnJudged;
            judgement.CaptureResolved += OnResolved;
            clock.Started += OnClockStarted;
        }
        private void OnDisable()
        {
            if (input != null) { input.InteractRequested -= Interact; input.PauseRequested -= Pause; input.CancelRequested -= Cancel; }
            if (judgement != null) { judgement.Judged -= OnJudged; judgement.CaptureResolved -= OnResolved; }
            if (clock != null) clock.Started -= OnClockStarted;
        }
        private void OnApplicationFocus(bool focused) { if (!focused) { player.ClearInput(); Pause(); } }
        private void OnApplicationPause(bool paused) { if (paused) { player.ClearInput(); Pause(); } }
        private IEnumerator Start()
        {
            Mode(InputMode.Disabled);
            yield return SceneManager.LoadSceneAsync(fieldScene, LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByPath(fieldScene);
            Field = Find<FieldSceneBindings>(scene);
            Field.Spawner.Spawn();
            player.Teleport(Field.PlayerSpawn.position, Field.PlayerSpawn.rotation);
            cameraRig.SnapField();
            SceneManager.SetActiveScene(scene);
            Field.Spawner.SetFieldActive(false);
            player.CanMove = false;
            Mode(InputMode.UI);
            SetState(FieldBattleState.StartScreen);
        }
        public void BeginAdventure()
        {
            if (State != FieldBattleState.StartScreen || progress != null && !progress.Ready) return;
            Field.Spawner.SetFieldActive(true);
            player.CanMove = true;
            Mode(InputMode.Field);
            SetState(FieldBattleState.Field);
        }
        private static T Find<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            { var value = root.GetComponentInChildren<T>(); if (value != null) return value; }
            throw new InvalidOperationException("Missing scene bindings: " + typeof(T).Name);
        }
        private void Mode(InputMode mode)
        { input.ApplyMode(mode); modes.RequestMode(mode); player.ClearInput(); }
        private void SetState(FieldBattleState value) { State = value; Changed?.Invoke(); }
        private void Update()
        {
            Target = State == FieldBattleState.Field && !IsPaused ? FindTarget() : null;
            if (State != FieldBattleState.Battle || IsPaused || !clock.IsActive || clock.IsScheduled || CurrentMonster == null) return;
            double now = AudioSettings.dspTime - clock.StartDspTime;
            if (now < 0) return;
            double beat = now / clock.SecondsPerBeat;
            CurrentMonster.Motion.TickBeat(beat - Math.Floor(beat));
            foreach (var cue in judgement.Chart.Cues)
            {
                double call = cue.SongTime - 12 * clock.SecondsPerBeat;
                if (call > lastMotionTime && call <= now) CurrentMonster.Motion.PulseCall();
            }
            lastMotionTime = now;
        }
        public MonsterActor FindTarget()
        {
            if (Field == null) return null;
            MonsterActor nearest = null;
            float best = 2.5f;
            foreach (var actor in Field.Spawner.Actors)
            {
                if (actor == null || !actor.gameObject.activeInHierarchy || actor.Instance.State != MonsterState.Field) continue;
                Vector3 delta = Vector3.ProjectOnPlane(actor.transform.position - player.transform.position, Vector3.up);
                float distance = delta.magnitude;
                if (distance > best || distance < .001f || Vector3.Dot(player.transform.forward, delta / distance) < .82f) continue;
                RaycastHit hit;
                if (Physics.Linecast(player.transform.position + Vector3.up * .7f, actor.transform.position + Vector3.up * .7f,
                    out hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<MonsterActor>() != actor) continue;
                nearest = actor; best = distance;
            }
            return nearest;
        }
        private void Interact(InputTimestamp timestamp)
        {
            if (State != FieldBattleState.Field || IsPaused) return;
            var actor = FindTarget();
            if (actor == null || !actor.Instance.TryEnterEncounter()) return;
            CurrentMonster = actor; Target = null; EncounterCount++;
            returnPosition = player.transform.position; returnRotation = player.transform.rotation;
            monsterPosition = actor.transform.position; monsterRotation = actor.transform.rotation;
            player.CanMove = false; Field.Spawner.SetFieldActive(false);
            Mode(InputMode.Transition);
            SetState(FieldBattleState.EnteringBattle);
            StartCoroutine(EnterBattle());
        }
        private IEnumerator EnterBattle()
        {
            yield return SceneManager.LoadSceneAsync(battleScene, LoadSceneMode.Additive);
            while (IsPaused) yield return null;
            var scene = SceneManager.GetSceneByPath(battleScene);
            var bindings = Find<BattleSceneBindings>(scene);
            CurrentMonster.transform.SetParent(null, true);
            SceneManager.MoveGameObjectToScene(CurrentMonster.gameObject, scene);
            CurrentMonster.Teleport(bindings.MonsterAnchor.position, bindings.MonsterAnchor.rotation);
            CurrentMonster.Motion.ResetPresentation();
            CurrentMonster.Motion.SetBattleActive(true);
            player.Teleport(bindings.PlayerAnchor.position, bindings.PlayerAnchor.rotation);
            SceneManager.SetActiveScene(scene);
            cameraRig.TransitionTo(bindings.CameraPose.position, bindings.CameraPose.rotation, false, StartBattle);
        }
        private void StartBattle()
        {
            if (State != FieldBattleState.EnteringBattle) return;
            judgement.BindEncounter(CurrentMonster.Instance.InstanceId, CurrentMonster.Instance.DefinitionId);
            BattleStartCount++;
            audioPlayer.StartPlayback();
            Mode(InputMode.Rhythm);
            SetState(FieldBattleState.Battle);
        }
        private void OnClockStarted()
        { lastMotionTime = clock.PlaybackStartDspTime - clock.StartDspTime - .000001; }
        private void OnJudged(RhythmJudgementResult result)
        { if (State == FieldBattleState.Battle && CurrentMonster != null && result.Kind == RhythmResultKind.Miss) CurrentMonster.Motion.SmallJump(); }
        private void OnResolved(CaptureResult result)
        {
            if (State != FieldBattleState.Battle || CurrentMonster == null ||
                judgement.Battle.MonsterInstanceId != CurrentMonster.Instance.InstanceId) return;
            LastResult = result;
            Mode(InputMode.Transition);
            SetState(FieldBattleState.Reaction);
            bool success = result.Status == CaptureStatus.Captured;
            if (success && CurrentMonster.Instance.TryCapture(result.Gauge, result.ChancePercent))
            {
                if (progress != null) progress.RecordCapture(CurrentMonster.Instance);
                else captured.Add(CurrentMonster.Instance);
            }
            CurrentMonster.Motion.SetBattleActive(false);
            CurrentMonster.Motion.PlayResult(success, () =>
            {
                if (State != FieldBattleState.Reaction) return;
                ResultCount++;
                Mode(InputMode.UI);
                SetState(FieldBattleState.Result);
            });
        }
        public void ReturnToField()
        {
            if (State != FieldBattleState.Result || IsPaused) return;
            Mode(InputMode.Transition);
            SetState(FieldBattleState.Returning);
            StartCoroutine(Return());
        }
        private IEnumerator Return()
        {
            var scene = SceneManager.GetSceneByPath(fieldScene);
            CurrentMonster.Motion.ResetPresentation();
            CurrentMonster.Motion.SetBattleActive(false);
            SceneManager.MoveGameObjectToScene(CurrentMonster.gameObject, scene);
            CurrentMonster.transform.SetParent(Field.Spawner.transform, true);
            if (CurrentMonster.Instance.State == MonsterState.Captured) CurrentMonster.gameObject.SetActive(false);
            else { CurrentMonster.Instance.ReturnToField(); CurrentMonster.Teleport(monsterPosition, monsterRotation); }
            player.Teleport(returnPosition, returnRotation);
            SceneManager.SetActiveScene(scene);
            bool cameraDone = false;
            cameraRig.TransitionTo(cameraRig.FieldPosition, cameraRig.FieldRotation, true, () => cameraDone = true);
            while (!cameraDone) yield return null;
            yield return SceneManager.UnloadSceneAsync(battleScene);
            while (IsPaused) yield return null;
            CurrentMonster = null;
            ReturnCount++;
            Field.Spawner.SetFieldActive(true);
            player.CanMove = true;
            Mode(InputMode.Field);
            SetState(FieldBattleState.Field);
        }
        public void Pause()
        {
            if (IsPaused || State == FieldBattleState.LoadingField || State == FieldBattleState.StartScreen || State == FieldBattleState.Reaction || State == FieldBattleState.Result) return;
            if (State == FieldBattleState.Battle && !judgement.Pause()) return;
            IsPaused = true;
            player.CanMove = false;
            Field.Spawner.SetFieldActive(false);
            if (CurrentMonster != null) CurrentMonster.Motion.SetPaused(true);
            cameraRig.Paused = true;
            Mode(InputMode.UI);
            Changed?.Invoke();
        }
        private void Cancel() { if (IsPaused && !ModalOpen && modalClosedFrame != Time.frameCount) Resume(); }
        public void Resume()
        {
            if (!IsPaused || ModalOpen) return;
            IsPaused = false;
            cameraRig.Paused = false;
            if (CurrentMonster != null) CurrentMonster.Motion.SetPaused(false);
            if (State == FieldBattleState.Battle) { judgement.Resume(); Mode(InputMode.Rhythm); }
            else if (State == FieldBattleState.Field)
            { Field.Spawner.SetFieldActive(true); player.CanMove = true; Mode(InputMode.Field); }
            else Mode(InputMode.Transition);
            Changed?.Invoke();
        }
    }
}
