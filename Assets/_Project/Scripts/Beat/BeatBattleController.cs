using System;
using System.Collections.Generic;
using System.Linq;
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
        // The animals standing in the arena, weakest first. They all wait at their own sites at once; the one nearest the
        // player is the monster on the field (monsterBody, monster, monsterT) until a fight has been opened with it.
        [SerializeField] private MonsterSlot[] roster;
        private bool[] gone;          // captured: no longer in the arena (until it comes back, see TickRespawns)
        private double[] respawnAt;   // game-clock time from which a gone animal may come back
        private Vector3[] spots;      // where the animals stand now (scratch for NearestMonster)
        private int currentIndex;
        private const float SwitchMarginM = 1f;   // another animal must be this much nearer before the field switches to it
        // A captured animal stands at its site again this long after the capture (game clock, so a pause does not count)...
        [SerializeField] private float respawnSec = 60f;
        // ...unless the player is closer than this to the site: it waits until they have walked away.
        private const float RespawnClearM = 12f;
        private BeatCharacter monsterBody;
        [SerializeField] private BeatMonster monster;
        [SerializeField] private BeatEffects effects;
        [SerializeField] private BeatMetronome metronome;
        [SerializeField] private Camera battleCamera;
        [SerializeField] private float playerHitSec = 0.2f;   // hit frame of the melee swing clip
        public const float PlayerShotHitSec = 0.4f;
        // The throw clip lets go of the ball this long after it starts (frame 10 of 30 fps), with the hand here (player space).
        public const float BallReleaseSec = 1f / 3f;
        public static readonly Vector3 BallHandOffset = new(0.18f, 1.42f, 0.62f);             // the arrow leaves the bow this long into the shoot clip
        [SerializeField] private float monsterFallbackSec = 0.2f;
        // A waiting monster starts fighting once the player walks this close.
        [SerializeField] private float engageRangeM = 9f;
        // A captured animal is drawn at this fraction of its wild size (the deer and bear still end up taller than the player).
        [SerializeField] private float companionScale = 0.6f;
        // The animals every run starts with (ids of roster species): the rabbit, so the tutorial has an animal to command.
        [SerializeField] private string[] starterIds = { "rabbit" };
        private const float MaxCompanionJitterSec = 0.2f;   // each companion lags the beat by up to this much
        // The run: capture this many different species, then walk to the portal to clear it. A species caught again (it comes
        // back after a while) fills the box but does not count twice.
        [SerializeField] private int monstersBeforeFinish = 5;
        private int monstersCaptured;
        private readonly HashSet<string> capturedSpecies = new();
        private bool finishRun;

        // The places of the field, written by BeatMeleeSetup (Build Island) from the map's Spawn_* markers: where the player
        // starts, where the animals wait (the n-th animal of the roster at the n-th site, then round again) and where the
        // run ends.
        [SerializeField] private Vector3 playerStart;
        [SerializeField] private Vector3 portal;
        [SerializeField] private Vector3[] encounterSites = Array.Empty<Vector3>();
        // The marker name of each site ("Bear" for Spawn_Bear), in the same order; an animal waits at the site named for its kind.
        [SerializeField] private string[] encounterSiteNames = Array.Empty<string>();
        private int[] siteOfAnimal = Array.Empty<int>();

        // WASD walking speed (the field keeps its old name so the scene value survives); Shift runs.
        [SerializeField] private float advanceSpeedMps = 2.9f;
        [SerializeField] private float runSpeedMps = 5.8f;
        private const float RunAnimSpeed = 1.6f;   // the most a companion's walk cycle is sped up
        // Captured monsters follow the player (one per species). Each one has its own HP and swing schedule and, in attack
        // mode, walks up to the monster to its own reach and hits it by itself.
        private readonly List<BeatCompanion> companions = new();
        public int CompanionCount => companions.Count;
        public bool FinishRun => finishRun;
        public int MonstersCaptured => monstersCaptured;
        public int MonstersBeforeFinish => monstersBeforeFinish;
        // Metres still to walk before the portal takes the player in (0 once close enough).
        public float DistanceToFinish => Mathf.Max(0f, BeatMonster.DistFlat(playerT.position, portal) - BeatCourse.PortalReachM);
        // Which way the portal lies as the camera sees it (the camera is free, so W no longer points there).
        public string PortalArrow => BeatCourse.Arrow(playerT.position, portal, followCam.Forward);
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
            box.Changed += SyncCompanions;
            playerBody.AnimEvent += OnPlayerAnimEvent;
            playerBody.AddHitEvent("shoot", PlayerShotHitSec, "playerShot");
            foreach (var s in roster)
            {
                s.Body.AnimEvent += OnMonsterAnimEvent;
                // The blow of each standing attack this monster has lands on its own clip's hit frame.
                foreach (var kind in s.Def.Attacks.Distinct().Where(k => k != BeatMonster.AttackKind.Charge))
                    s.Body.AddHitEvent(s.Def.ClipOf(kind), s.Def.HitSecOf(kind), "monsterHit");
                s.Ai.Init(config, s.Def, s.Body, effects);
            }
            InitTerrain();
            // A charge stops where its body can no longer stand, so it never runs into a tree or off a bank.
            foreach (var s in roster)
            {
                var body = s.Body;
                s.Ai.SetLaneProbe((origin, dir, max) => WalkGrid.OpenLength(origin, dir, max, body.BodyRadiusM));
            }
            gone = new bool[roster.Length];
            respawnAt = new double[roster.Length];
            spots = new Vector3[roster.Length];
            var siteNames = new string[encounterSites.Length];
            for (int i = 0; i < siteNames.Length; i++) siteNames[i] = i < encounterSiteNames.Length ? encounterSiteNames[i] : "";
            siteOfAnimal = BeatCourse.AssignSites(Array.ConvertAll(roster, s => s.Def.Id), siteNames);
            if (encounterSites.Length < roster.Length)
                Debug.LogWarning($"Beat: {roster.Length} animals but only {encounterSites.Length} sites; some will share a site.", this);
            SelectMonster(0);
            quest = new BeatQuest(monstersBeforeFinish);
            SpawnGuide();
            InitPortalGlow();
            hud.Init(this);
            ResetFight();
        }

        // Play opens on the title (main) screen; Enter / Space or its start button begins the fight.
        private void Start()
        {
            followCam.Face(monsterT.position - playerT.position);   // the title shows the view the run opens with
            ShowTitle();
        }

        private void OnEnable() => input?.Enable();
        private void OnDisable() => input?.Disable();

        private void OnDestroy()
        {
            input?.Dispose();
            if (portalMat != null) Destroy(portalMat);
            if (playerBody != null) playerBody.AnimEvent -= OnPlayerAnimEvent;
            if (roster != null)
                foreach (var s in roster)
                    if (s.Body != null) s.Body.AnimEvent -= OnMonsterAnimEvent;
        }

        private void OnGUI() => hud.Draw();

        // ---------- Update ----------

        private void Update()
        {
            // Taken every frame, so a key pressed on the title screen or while paused is not judged later.
            int key = input.TakeCommand(out double keyInputTime);
            Vector2 look = input.LookDelta;

            // The party cannot be rearranged while a fight is open.
            box.Locked = FightOpen;

            // ESC works everywhere: it closes what is open, and otherwise asks whether to quit the game. While that
            // question is up nothing else is read.
            if (input.Escape) hud.PressEscape();
            if (hud.QuitOpen) return;

            // While the guide talks nothing else is read: the pages turn with Enter / Space / F (or the buttons).
            if (Started && DialogueOpen)
            {
                UpdateCamera(Vector2.zero);   // the view stays on the camp (the mouse does not turn it meanwhile)
                if (input.StartGame || input.Interact) AdvanceDialogue();
                return;
            }

            // Tab opens the party window while playing; on the result screen it still returns to the start screen
            // (R is a command key, so the start screen has no letter key).
            if (input.Title && Started && !opening)
            {
                if (CurrentPhase != Phase.Play) { ShowTitle(); return; }
                hud.TogglePartyWindow();
            }
            if (!Started)
            {
                UpdateCamera(look);
                if (input.StartGame) StartFight();
                return;
            }
            if (input.Pause && !hud.PartyWindowOpen && !opening) TogglePause();
            if (Paused) return;

            float dt = Time.deltaTime;
            double now = clock.Now;
            UpdateCamera(look);

            if (CurrentPhase != Phase.Play)
            {
                TickCommon(now, dt);
                return;
            }

            if (input.SkipTutorial) tutorial.Skip();
            monster.AttacksHeld = !tutorial.MonsterMayAttack;
            // The portal is waking up: the player watches (the camera is the scene's, see ApplyOpeningCamera).
            if (opening) { TickOpening(dt); TickCommon(now, dt); return; }
            TickMove(dt);
            TickRetreat(now, dt);
            TickGuide(dt);
            // The portal only takes the player in once it has been opened (the report to the guide).
            if (finishRun && quest.PortalOpen && BeatLogic.HasReached(playerT.position, portal, BeatCourse.PortalReachM)) { EnterWin(now); return; }
            TickRespawns(now);
            if (!finishRun && !monster.BattleStarted && !Groggy) FocusNearestMonster();
            if (input.Fire) TryOpenFire(now);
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
            if (!ballActive && !Groggy && !finishRun) TickMonster(now);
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
            SettleAll(GroundFollowMps * dt);
            AimAtMonster(now, dt);

            if (Toast.Length > 0 && now > ToastUntilGame) Toast = "";
        }

        // ---------- Camera ----------

        // A fight is open from the click that starts it, through the groggy moment, until the capture: camera and body stay on the monster.
        private bool FightOpen => Started && monster != null && monster.BattleStarted;

        // The beat grid is on screen while a fight is on and the player can type (not while the monster is down).
        public bool BeatGridVisible => FightOpen && CurrentPhase == Phase.Play && !Groggy && !finishRun;
        public double BeatClockNow => clock.Now;

        private void UpdateCamera(Vector2 look)
        {
            if (battleCamera == null) return;
            Vector3? lockOn = FightOpen ? monsterT.position : null;
            followCam.Apply(battleCamera.transform, playerT.position, look, MouseSens, lockOn);
            if (opening) ApplyOpeningCamera();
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
