using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeatCatch.Beat
{
    // Beat melee battle (design §3–§9). Owns state, input, rules and the 3rd-person camera.
    // Input comes from the Beat action map through BeatInput.
    // This file holds the state, the Unity callbacks and the frame loop; the rest is split by topic into
    // BeatBattleController.Flow / Movement / Commands / Capture / Party / Monster.cs.
    public sealed partial class BeatBattleController : MonoBehaviour
    {
        public enum Phase { Play, Lose, Win }

        // Command keys are the arrow keys, typed one per beat; the commands and their rules live in BeatCommandRunner.

        [SerializeField] private BeatGameConfig config;
        [SerializeField] private BeatCharacter playerBody;
        [SerializeField] private MonsterSlot[] roster;
        private int fightCount;
        private BeatCharacter monsterBody;
        [SerializeField] private BeatMonster monster;
        [SerializeField] private BeatEffects effects;
        [SerializeField] private BeatMetronome metronome;
        [SerializeField] private Camera battleCamera;
        [SerializeField] private float playerHitSec = 0.2f;   // hit frame of the melee swing clip
        private const float PlayerShotHitSec = 0.1f;            // the shot leaves the gun this long into its clip
        [SerializeField] private float monsterFallbackSec = 0.2f;
        // Wild monsters wait along the road (+X); each one is this far ahead of where the last fight ended.
        [SerializeField] private float encounterSpacingM = 18f;
        // A waiting monster starts fighting once the player walks this close.
        [SerializeField] private float engageRangeM = 9f;
        [SerializeField] private float companionScale = 0.35f;
        // The animals every run starts with (ids of roster species).
        [SerializeField] private string[] starterIds = { "alpaca", "horse" };
        private const float MaxCompanionJitterSec = 0.2f;   // each companion lags the beat by up to this much
        // The run: capture this many monsters, then walk the empty road to the finish line (world X) to clear it.
        public const float DefaultFinishX = 80f;
        [SerializeField] private int monstersBeforeFinish = 2;
        [SerializeField] private float finishX = DefaultFinishX;
        private int monstersCaptured;
        private bool finishRun;

        // WASD walking speed (the field keeps its old name so the scene value survives); Shift runs.
        [SerializeField] private float advanceSpeedMps = 2.9f;
        [SerializeField] private float runSpeedMps = 5.8f;
        private const float RunAnimSpeed = 1.6f;   // the walk cycle plays this much faster while running
        // The floor the player may walk on, written by BeatMeleeSetup.BuildRoad from the tiles it lays.
        [SerializeField] private float roadMinX = -19f;
        [SerializeField] private float roadMaxX = DefaultFinishX + 11f;
        [SerializeField] private float roadHalfWidthM = 10.5f;

        // Captured monsters follow the player (one per species). Each one has its own HP and swing schedule and, in attack
        // mode, walks up to the monster to its own reach and hits it by itself.
        private readonly List<BeatCompanion> companions = new();
        private readonly HashSet<string> companionIds = new();
        public int CompanionCount => companions.Count;
        public bool FinishRun => finishRun;
        public int MonstersCaptured => monstersCaptured;
        public int MonstersBeforeFinish => monstersBeforeFinish;
        public float DistanceToFinish => Mathf.Max(0f, finishX - playerT.position.x);
        public IReadOnlyList<BeatCompanion> Party => companions;
        public int AliveCompanionCount { get { int n = 0; foreach (var u in companions) if (!u.Down) n++; return n; } }

        private readonly BeatClock clock = new();
        private readonly BeatHud hud = new();
        private Transform playerT, monsterT;

        // Runtime state
        public bool Started { get; private set; }
        public bool Paused { get; private set; }
        public bool InSettings { get; set; }
        public Phase CurrentPhase { get; private set; }
        public string EndText { get; private set; } = "";
        public int PlayerHp { get; private set; }
        public int MonsterHp { get; private set; }
        public bool Groggy { get; private set; }
        public float MouseSens { get; set; } = 1f;
        public string Toast { get; private set; } = "";
        public double ToastUntilGame { get; private set; } = -1;
        public float CapturePercent => Mathf.Lerp(config.CaptureMin, config.CaptureMax, 1f - MonsterHp / (float)MonsterMaxHp) * 100f;
        public BeatGameConfig Config => config;
        public string CommandTyped => BeatCommand.ToArrows(runner.Buffer);
        public bool BallActive => ballActive;
        public float PlayerHpShown { get; private set; }
        public float PlayerHpLag { get; private set; }
        public float MonsterHpShown { get; private set; }
        public float MonsterHpLag { get; private set; }
        public float MonsterDistance => BeatMonster.DistFlat(playerT.position, monsterT.position);
        public bool MonsterAlive => MonsterHp > 0;

        private BeatCommandRunner runner;
        private CommandKind? mode => runner.Mode;   // what the party is doing until the next command
        private int swingBeat;       // next beat on which the player shoots
        private bool playerWalking;   // the player moved this frame (companions keep walking with it)
        private Vector3 retreatStep;  // how far the push-back moved the player this frame; companions step back by it too
        public string QueuedName => runner.QueuedName;
        public string ModeName => runner.ModeName;
        public int Combo => runner.Combo;
        public bool Fever => runner.Fever;
        private double attackUntil = -1;
        // One damage per shot: the shoot clip loops, so its shot event can fire again while it blends out.
        private bool shotPending;
        private double playerHitTaken = double.NegativeInfinity;
        private double monsterHitTaken = double.NegativeInfinity;
        private BeatCapture capture;
        private bool ballActive => capture.Active;
        private Transform ball;
        private readonly BeatFollowCamera followCam = new();
        // A back-step walk: 1 m in one beat (0.5 s at 120 BPM).
        private const float RetreatSpeedMps = 2f;
        private readonly BeatRetreat retreat = new(RetreatSpeedMps);
        private BeatInput input;

        // First-fight tutorial: shown until it is finished or skipped once, then remembered in PlayerPrefs.
        public const string TutorialSeenKey = "BeatCatch.TutorialSeen";
        private BeatTutorial tutorial = new(active: false);
        public bool TutorialActive => tutorial.Active;
        public string TutorialText => tutorial.Text;

        [Serializable]
        public sealed class MonsterSlot
        {
            [SerializeField] private BeatMonsterDef def;
            [SerializeField] private BeatCharacter body;
            [SerializeField] private BeatMonster ai;
            public MonsterSlot(BeatMonsterDef d, BeatCharacter b, BeatMonster a) { def = d; body = b; ai = a; }
            public BeatMonsterDef Def => def;
            public BeatCharacter Body => body;
            public BeatMonster Ai => ai;
        }

        // Used by the editor setup so scene wiring is reproducible.
        public void SetReferences(BeatGameConfig cfg, BeatCharacter player, MonsterSlot[] monsterRoster,
            BeatEffects fx, BeatMetronome click, Camera cam)
        {
            config = cfg;
            playerBody = player;
            roster = monsterRoster;
            effects = fx;
            metronome = click;
            battleCamera = cam;
        }

        private BeatMonsterDef[] defs;
        public IReadOnlyList<BeatMonsterDef> Defs => defs ??= Array.ConvertAll(roster, s => s.Def);

        public BeatMonsterDef CurrentDef { get; private set; }
        public BeatMonsterDef LastCaptured { get; private set; }
        public int MonsterMaxHp => CurrentDef != null ? CurrentDef.MaxHp : config.MonsterHp;

        private void Awake()
        {
            runner = new BeatCommandRunner(new BeatTiming(config.Bpm, config.OffsetSec, config.WindowSec, config.PerfectWindowSec));
            runner.KeyAccepted += (key, perfect) => { metronome.PlayDrum(key, perfect); PulseParty(); };
            runner.KeyRejected += () => { metronome.PlayDrum(4); tutorial.CommandFailed(); };
            runner.BeatMissed += () => { ShowToast("박 놓침", clock.Now); tutorial.CommandFailed(); };
            runner.ComboBroken += wasFever => { if (wasFever) ShowToast("피버 끝", clock.Now); };
            runner.CommandExecuted += OnCommandExecuted;
            capture = new BeatCapture(config.BallFlightSec, config.BallCooldownSec);
            input = new BeatInput();
            playerT = playerBody.transform;
            playerBody.AnimEvent += OnPlayerAnimEvent;
            playerBody.AddHitEvent("holding-right-shoot", PlayerShotHitSec, "playerShot");
            foreach (var s in roster)
            {
                s.Body.AnimEvent += OnMonsterAnimEvent;
                s.Body.AddHitEvent(s.Def.SlamClip, BeatMonster.SlamLeadSec, "monsterHit");
                s.Ai.Init(config, s.Def, s.Body, effects);
            }
            SelectMonster(0);
            hud.Init(this);
            ResetFight();
        }

        // Play opens on the title (main) screen; Enter / Space or its start button begins the fight.
        private void Start() => ShowTitle();

        private void OnEnable() => input?.Enable();
        private void OnDisable() => input?.Disable();

        private void OnDestroy()
        {
            input?.Dispose();
            if (playerBody != null) playerBody.AnimEvent -= OnPlayerAnimEvent;
            if (roster != null)
                foreach (var s in roster)
                    if (s.Body != null) s.Body.AnimEvent -= OnMonsterAnimEvent;
        }

        private void OnGUI() => hud.Draw();

        private Vector3 ArenaCenter => transform.position;

        private Vector3 ClampToRoad(Vector3 p) => BeatMove.ClampToRoad(p, roadMinX, roadMaxX, roadHalfWidthM);

        // ---------- Update ----------

        private void Update()
        {
            // Taken every frame, so a key pressed on the title screen or while paused is not judged later.
            int key = input.TakeCommand(out double keyInputTime);
            Vector2 look = input.LookDelta;

            // R is a command key now, so returning to the start screen moved to Tab.
            if (input.Title && Started)
            {
                ShowTitle();
                return;
            }
            if (!Started)
            {
                UpdateCamera(look);
                if (input.StartGame) StartFight();
                return;
            }
            if (input.Dex) hud.ToggleDex();
            if (input.Pause) TogglePause();
            if (Paused) return;

            float dt = Time.deltaTime;
            double now = clock.Now;
            UpdateCamera(look);

            if (CurrentPhase != Phase.Play)
            {
                playerWalking = false;   // the run is over: the party stops walking with the player
                TickCommon(now, dt);
                return;
            }

            if (input.SkipTutorial) tutorial.Skip();
            monster.AttacksHeld = !tutorial.MonsterMayAttack;
            TickMove(dt);
            TickRetreat(now, dt);
            if (finishRun && BeatLogic.HasCrossedFinish(playerT.position.x, finishX)) { EnterWin(now); return; }
            if (!finishRun && !monster.BattleStarted && !Groggy && MonsterDistance <= engageRangeM) monster.StartBattle();
            if (monster.BattleStarted) tutorial.BattleStarted();
            HandleCommandKeys(key, keyInputTime, now);
            metronome.Fever = Fever;
            TickQueuedCommand(now);
            TickAutoShot(now);
            if (input.Throw) TryThrowBall(now);

            TickBall(now);
            TickCommon(now, dt);
            // Fallback: if the hit event never fired, resolve the slam shortly after its frame. A charge has no hit event:
            // it lands on the hit beat itself.
            bool charge = monster.CurrentKind == BeatMonster.AttackKind.Charge;
            if (monster.Attacking && now >= monster.HitTime + (charge ? 0f : monsterFallbackSec)) ResolveMonsterSlam(now);
            // A groggy monster stays down: it neither walks nor attacks until it is captured.
            if (!ballActive && !Groggy && !finishRun) monster.Tick(now, playerT.position, MonsterPrey());
        }

        private void LateUpdate()
        {
            // Camera shake is applied after the follow rig so it stays additive and frame-local.
            if (battleCamera == null) return;
            if (Started && !Paused) followCam.ApplyShake(battleCamera.transform, clock.Now);
        }

        private void TickCommon(double now, float dt)
        {
            playerBody.Tick(dt);
            monsterBody.Tick(dt);
            TickCompanions(dt, now);

            // HP bars: red chases fast (dt*12), yellow waits 0.4 s after damage then follows at dt*2.5.
            PlayerHpShown = Mathf.Lerp(PlayerHpShown, PlayerHp, Mathf.Clamp01(dt * 12f));
            if (PlayerHp > PlayerHpLag) PlayerHpLag = PlayerHp;
            else if (clock.Now - playerHitTaken > 0.4) PlayerHpLag = Mathf.Lerp(PlayerHpLag, PlayerHp, Mathf.Clamp01(dt * 2.5f));
            MonsterHpShown = Mathf.Lerp(MonsterHpShown, MonsterHp, Mathf.Clamp01(dt * 12f));
            if (MonsterHp > MonsterHpLag) MonsterHpLag = MonsterHp;
            else if (clock.Now - monsterHitTaken > 0.4) MonsterHpLag = Mathf.Lerp(MonsterHpLag, MonsterHp, Mathf.Clamp01(dt * 2.5f));

            // A charging (or returning) monster runs straight through the player (the blow is the hit check, not a shove).
            if (!finishRun && !monster.PassesThrough) SeparatePlayerFromMonster();
            // Every frame, so the facing follows the monster that is active now, including while groggy or outside Play.
            FacePlayerTowardsMonster();

            if (Toast.Length > 0 && now > ToastUntilGame) Toast = "";
        }

        // ---------- Camera ----------

        private void UpdateCamera(Vector2 look)
        {
            if (battleCamera == null) return;
            followCam.Apply(battleCamera.transform, playerT.position, monsterT.position, look, MouseSens);
        }

        // Hit feel: the player's blow landing shakes the camera this long (companions' blows do not shake it).
        public const double PlayerHitShakeSec = 0.2;

        private void ShakeCamera(double now, double seconds) => followCam.Shake(now, seconds);

        private void ShowToast(string text, double now)
        {
            Toast = text;
            ToastUntilGame = now + 0.6;
        }
    }
}
