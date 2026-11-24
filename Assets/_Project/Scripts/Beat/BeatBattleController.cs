using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

namespace BeatCatch.Beat
{
    // Beat melee battle (design §3–§9). Owns state, input, rules and the 3rd-person camera.
    // Input is read from the active Input System devices directly (activeInputHandler = new system only).
    public sealed class BeatBattleController : MonoBehaviour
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
        [SerializeField] private float arenaRadius = 0f; // 0 = free roam on the Field map
        [SerializeField] private float playerHitSec = 0.2f;
        [SerializeField] private float monsterFallbackSec = 0.2f;
        // Wild monsters wait along the road (+X); each one is this far ahead of where the last fight ended.
        [SerializeField] private float encounterSpacingM = 18f;
        // A waiting monster starts fighting once the player walks this close.
        [SerializeField] private float engageRangeM = 9f;
        [SerializeField] private float companionScale = 0.35f;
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
        public double GameNow => clock.Now;
        public string CommandTyped => runner.Buffer.Replace('Q', '←').Replace('W', '↑').Replace('E', '→').Replace('R', '↓');
        public bool BallActive => ballActive;
        public float PlayerHpShown { get; private set; }
        public float PlayerHpLag { get; private set; }
        public float MonsterHpShown { get; private set; }
        public float MonsterHpLag { get; private set; }
        public float MonsterDistance => BeatMonster.DistFlat(playerT.position, monsterT.position);
        public Transform PlayerTransform => playerT;
        public Transform MonsterTransform => monsterT;
        public bool PlayerAlive => PlayerHp > 0;
        public bool MonsterAlive => MonsterHp > 0;

        private BeatCommandRunner runner;
        private CommandKind? mode => runner.Mode;   // what the party is doing until the next command
        private int swingBeat;       // next beat on which attack mode swings
        private bool playerWalking;   // the player moved this frame (companions keep walking with it)
        private Vector3 retreatStep;  // how far the push-back moved the player this frame; companions step back by it too
        public string QueuedName => runner.QueuedName;
        public string ModeName => runner.ModeName;
        private int pendingDamage;
        public int Combo => runner.Combo;
        public bool Fever => runner.Fever;
        private double attackUntil = -1;
        private double playerHitTaken = double.NegativeInfinity;
        private double monsterHitTaken = double.NegativeInfinity;
        private double monsterFlashUntil = -1;
        private BeatCapture capture;
        private bool ballActive => capture.Active;
        private Transform ball;
        private readonly BeatFollowCamera followCam = new();
        // A back-step walk: 1 m in one beat (0.5 s at 120 BPM).
        private const float RetreatSpeedMps = 2f;
        private readonly BeatRetreat retreat = new(RetreatSpeedMps);
        private BeatInput input;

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

        public IReadOnlyList<BeatMonsterDef> Defs
        {
            get
            {
                var list = new List<BeatMonsterDef>();
                foreach (var s in roster) list.Add(s.Def);
                return list;
            }
        }

        public BeatMonsterDef CurrentDef { get; private set; }
        public BeatMonsterDef LastCaptured { get; private set; }
        public int MonsterMaxHp => CurrentDef != null ? CurrentDef.MaxHp : config.MonsterHp;

        private void Awake()
        {
            runner = new BeatCommandRunner(new BeatTiming(config.Bpm, config.OffsetSec, config.WindowSec, config.PerfectWindowSec));
            runner.KeyAccepted += (key, perfect) => { metronome.PlayDrum(key, perfect); PulseParty(); };
            runner.KeyRejected += () => metronome.PlayDrum(4);
            runner.BeatMissed += () => ShowToast("박 놓침", clock.Now);
            runner.ComboBroken += wasFever => { if (wasFever) ShowToast("피버 끝", clock.Now); };
            runner.CommandExecuted += OnCommandExecuted;
            capture = new BeatCapture(config.BallFlightSec, config.BallCooldownSec);
            input = new BeatInput();
            playerT = playerBody.transform;
            playerBody.AnimEvent += OnPlayerAnimEvent;
            playerBody.AddHitEvent("attack-melee-right", playerHitSec, "playerHit");
            playerBody.AddHitEvent("holding-right-shoot", 0.1f, "playerShot");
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

        // Play mode goes straight into the fight; the start screen is only reached with Tab.
        private void Start() => StartFight();

        // Brings in the next roster monster after a capture; the player keeps HP and position.
        private void NextWildMonster()
        {
            SelectMonster(fightCount % roster.Length);
            fightCount++;
            MonsterHp = MonsterMaxHp;
            MonsterHpShown = MonsterHp;
            MonsterHpLag = MonsterHp;
            monsterHitTaken = double.NegativeInfinity;
            monsterFlashUntil = -1;
            Groggy = false;
            runner.ClearBuffer();
            runner.CancelQueued();
            monster.ResetFight();
            monsterBody.ShowRenderers(true);
            ReviveParty();
            monsterT.SetPositionAndRotation(new Vector3(playerT.position.x + encounterSpacingM, 0f, ArenaCenter.z), Quaternion.Euler(0f, -90f, 0f));
        }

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
            int beatNow = (int)Math.Floor((now - config.OffsetSec) / config.BeatSec);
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
                    t.position = BeatMonster.ClampArena(t.position + step, ArenaCenter, arenaRadius);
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

                // Swing on the unit's own schedule; a slot it cannot reach is simply skipped.
                if (engaging && now >= config.OffsetSec + u.NextSwingBeat * config.BeatSec + u.JitterSec)
                {
                    int unitBeat = (int)Math.Floor((now - u.JitterSec - config.OffsetSec) / config.BeatSec);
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
            Vector3 dir = BeatMonster.Flat(u.Position - monsterT.position).normalized;
            u.Body.transform.position = BeatMonster.ClampArena(u.Position + dir * 0.8f, ArenaCenter, arenaRadius);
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

        // ---------- Flow ----------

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
            pendingDamage = 0;
            attackUntil = -1;
            capture.Reset();
            retreat.Reset();
            effects.DestroyBall();
            ball = null;
            Toast = "";
            // Clear timers from the previous run so a restart does not replay shake/flash/toast.
            followCam.Reset();
            playerHitTaken = double.NegativeInfinity;
            monsterHitTaken = double.NegativeInfinity;
            monsterFlashUntil = -1;
            ToastUntilGame = -1;
            if (battleCamera != null) battleCamera.transform.localPosition = Vector3.zero;
            // Player at the arena origin (the road start), facing +X; the first monster waits one encounter ahead.
            playerT.SetPositionAndRotation(ArenaCenter, Quaternion.Euler(0f, 90f, 0f));
            monsterT.SetPositionAndRotation(new Vector3(encounterSpacingM, 0f, 0f) + ArenaCenter, Quaternion.Euler(0f, -90f, 0f));
            ClearCompanions();
            playerBody.ShowRenderers(true);
            playerBody.ResetPose();   // after a defeat the player is still in the Death state
            monsterBody.ShowRenderers(true);
            monster.ResetFight();
            playerBody.SetMoving(false);
        }

        private Vector3 ArenaCenter => transform.position;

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
                TickCommon(now, dt);
                return;
            }

            TickMove(dt);
            TickRetreat(now, dt);
            if (finishRun && BeatLogic.HasCrossedFinish(playerT.position.x, finishX)) { EnterWin(now); return; }
            if (!finishRun && !monster.BattleStarted && !Groggy && MonsterDistance <= engageRangeM) monster.StartBattle();
            HandleCommandKeys(key, keyInputTime, now);
            metronome.Fever = Fever;
            TickQueuedCommand(now);
            TickMode(now);
            if (input.Throw) TryThrowBall(now);

            TickBall(now);
            TickCommon(now, dt);
            // Fallback: if the hit event never fired, resolve the slam shortly after its frame.
            if (monster.Attacking && now >= monster.HitTime + monsterFallbackSec) ResolveMonsterSlam(now);
            // A groggy monster stays down: it neither walks nor attacks until it is captured.
            if (!ballActive && !Groggy && !finishRun) monster.Tick(now, playerT.position);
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

            if (monsterFlashUntil > 0 && now > monsterFlashUntil) monsterFlashUntil = -1;

            if (!finishRun) SeparatePlayerFromMonster();
            // Every frame, so the facing follows the monster that is active now, including while groggy or outside Play.
            FacePlayerTowardsMonster();

            if (Toast.Length > 0 && now > ToastUntilGame) Toast = "";
        }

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

        private void FacePlayerTowardsMonster()
        {
            Vector3 d = BeatMonster.Flat(monsterT.position - playerT.position);
            if (d.sqrMagnitude > 0.0001f) playerT.rotation = Quaternion.LookRotation(d);
        }

        // Right-hand side of a forward direction in Unity's left-handed space (facing +X, right is -Z).
        private static Vector3 RightOf(Vector3 forward) => Vector3.Cross(Vector3.up, forward);

        // ---------- Command attack / groggy / capture ----------

        // Arrow keys typed one per beat. Each key must land on the next beat of the run. A wrong key, or a beat
        // that passes with no key, fails the whole command; a stray off-beat press is just ignored.
        // Once four keys match a pattern the attack is played.
        private void HandleCommandKeys(int key, double keyInputTime, double now)
        {
            // Input is ignored while the monster is down or the ball flies, so the combo waits instead of breaking.
            bool blocked = Groggy || ballActive;
            runner.Tick(now, blocked);
            if (blocked) return;
            if (key < 0) return;
            // Judge at the moment the key went down, not at this frame's start: a slow frame would otherwise push it off the beat.
            double pressAge = Math.Clamp(InputState.currentTime - keyInputTime, 0.0, 0.1);
            runner.Press(key, now - pressAge);
        }

        // Every accepted key makes the party pop a little, on the beat; in fever they jump much bigger.
        private void PulseParty()
        {
            float amount = Fever ? 0.35f : 0.18f;
            playerBody.Pulse(amount);
            foreach (var u in companions) if (!u.Down) u.Body.Pulse(amount);
        }

        // Fires the queued command on its response beat (time-based, so pause and clock restarts stay correct).
        private void TickQueuedCommand(double now)
        {
            if (!runner.HasQueued) return;
            if (Groggy || CurrentPhase != Phase.Play) { runner.CancelQueued(); return; }
            runner.ExecuteDue(now);
        }

        // WASD: W/S toward / away from the monster, A/D sideways, Shift runs; the player keeps facing the monster.
        // While a push-back is moving the player the keys wait, so holding W cannot cancel the push.
        private void TickMove(float dt)
        {
            Vector2 move = input.Move;
            bool moving = !retreat.Moving && move.sqrMagnitude > 0.01f;
            if (moving)
            {
                bool run = input.Run;
                Vector3 step = BeatMove.Step(move, monsterT.position - playerT.position, run, advanceSpeedMps, runSpeedMps, dt);
                playerT.position = BeatMove.ClampToRoad(playerT.position + step, roadMinX, roadMaxX, roadHalfWidthM);
                playerBody.SetMoving(true, BeatMove.IsBackward(move), run ? RunAnimSpeed : 1f);
            }
            else playerBody.SetMoving(false);
            playerWalking = moving;
        }

        // Push-back: while a battle runs the player is pushed half a cell away from the monster every two input turns
        // (and on a successful defend), stepping back still facing it; W walks them in again.
        private void TickRetreat(double now, float dt)
        {
            if (finishRun || !monster.BattleStarted) { retreat.Reset(); return; }
            int beat = (int)Math.Floor((now - config.OffsetSec) / config.BeatSec);
            if (!retreat.Scheduled) retreat.Begin(beat);
            // Past the engage range the push pauses, so a player who stops giving commands does not drift off the road.
            else retreat.TickSchedule(beat, blocked: Groggy || ballActive || MonsterDistance >= engageRangeM);
            float d = retreat.Step(dt);
            if (d <= 0f) return;
            Vector3 away = BeatMonster.Flat(playerT.position - monsterT.position);
            away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.back;
            playerT.position = BeatMove.ClampToRoad(playerT.position + away * d, roadMinX, roadMaxX, roadHalfWidthM);
            retreatStep = away * d;
            playerWalking = true;
            playerBody.SetMoving(true, backward: true);
        }

        // Melee / ranged mode: one swing or shot every 4 beats (measure beats 4 and 0) until the next command.
        private void TickMode(double now)
        {
            bool melee = mode == CommandKind.Melee;
            if (!(melee || mode == CommandKind.Ranged) || Groggy || ballActive || MonsterHp <= 0) return;
            if (now < config.OffsetSec + swingBeat * config.BeatSec) return;
            while (now >= config.OffsetSec + swingBeat * config.BeatSec) swingBeat += BeatLogic.CommandLength;
            monster.StartBattle();
            playerBody.Play(melee ? "Attack" : "Shoot");
            attackUntil = now + 0.45;
            pendingDamage = runner.ModeDamage;
        }

        private void OnCommandExecuted(BeatCommand command, int execBeat, string toast)
        {
            swingBeat = execBeat;   // attack mode swings right away, then every 4 beats
            // Every companion starts its own swing schedule from this beat (plus its own lag).
            foreach (var u in companions) u.NextSwingBeat = execBeat;
            if (command.Kind == CommandKind.Defend) playerBody.Flash(new Color(0.3f, 0.8f, 1f), 0.25f);
            ShowToast(toast, clock.Now);
        }

        // Hit frame of the player's attack animation (event "playerHit").
        private void OnPlayerAnimEvent(BeatCharacter from, string key)
        {
            if (from != playerBody || (key != "playerHit" && key != "playerShot") || CurrentPhase != Phase.Play || !Started || Paused) return;
            double now = clock.Now;
            if (MonsterHp <= 0) return;
            bool shot = key == "playerShot";
            if (BeatMonster.DistFlat(playerT.position, monsterT.position) <= (shot ? config.RangedAttackRangeM : config.AttackRangeM))
            {
                if (shot) effects.Tracer(playerT.position + Vector3.up * 1.2f, monsterT.position + Vector3.up * 1.2f, new Color(1f, 0.9f, 0.3f));
                // A shot does not stagger the monster: that is what melee is for.
                ApplyHitOnMonster(now, pendingDamage, playerT.position, byPlayer: true, stagger: !shot);
            }
            else
                ShowToast("빗나감", now);
        }

        // `from` is where the blow came from (the player or a companion); only the player's blows shake the camera.
        private void ApplyHitOnMonster(double now, int damage, Vector3 from, bool byPlayer, bool stagger = true)
        {
            // Every blow (player and companions) is scaled by the current command's perfect keys and by fever, at hit time.
            damage = BeatLogic.ScaledDamage(damage, runner.Combo, runner.ModePerfect);
            MonsterHp = Math.Max(0, MonsterHp - damage);
            monsterHitTaken = now;
            monsterFlashUntil = now + 0.15;
            monsterBody.Flash(Color.white, 0.15f);
            effects.HitSprite(monsterT.position);
            if (byPlayer)
            {
                ShakeCamera(now, 0.12);
                ShowToast("HIT", now);
            }
            if (MonsterHp <= 0)
            {
                EnterGroggy(now);
                return;
            }
            // Only the player blows stagger it: a busy party would otherwise keep it from ever attacking on its beat.
            if (byPlayer && stagger && !monster.Attacking) monster.ApplyHitStun(now, now + 0.5);
        }

        // The last capture clears the road: no more wild monsters, and the (hidden) monster body stands past the finish
        // line so the follow camera, facing and the advance command all point down the road.
        private void BeginFinishRun(double now)
        {
            finishRun = true;
            Groggy = false;
            MonsterHp = 0;
            MonsterHpShown = 0; MonsterHpLag = 0;
            runner.ClearMode();
            runner.CancelQueued();
            runner.ClearBuffer();
            ReviveParty();
            monsterBody.ShowRenderers(false);
            monsterT.position = new Vector3(finishX + 3f, 0f, ArenaCenter.z);
            ShowToast("종료선까지 W로 걸어가세요!", now);
        }

        private void EnterWin(double now)
        {
            CurrentPhase = Phase.Win;
            EndText = "클리어!";
            runner.ClearMode();
            runner.CancelQueued();
            playerBody.SetMoving(false);
            ShowToast("종료선 통과!", now);
        }

        // HP at zero: the monster goes down and the player is prompted to throw a capture ball.
        private void EnterGroggy(double now)
        {
            Groggy = true;
            runner.CancelQueued();
            runner.ClearMode();
            monster.CancelAttack();
            monsterBody.Play("Hit");
            ShowToast("그로기!", now);
        }

        private void TryThrowBall(double now)
        {
            if (!Groggy || CurrentPhase != Phase.Play) return;
            Vector3 from = playerT.position + Vector3.up * 1.4f;
            if (!capture.TryThrow(now, from, monsterT.position + Vector3.up * 1.2f)) return;
            monster.StartBattle();
            monster.CancelAttack();
            ball = effects.CreateBall(0.18f, new Color(0.9f, 0.15f, 0.15f)).transform;
            ball.position = from;
            monsterBody.ShowRenderers(false);
            playerBody.Play("Attack");
        }

        private void TickBall(double now)
        {
            if (capture.Tick(now, out var p)) { ball.position = p; return; }
            if (!capture.Landed) return;
            effects.DestroyBall();
            ball = null;
            float chance = BeatCapture.Chance(config.CaptureMin, config.CaptureMax, MonsterHp, MonsterMaxHp);
            if (UnityEngine.Random.value < chance)
            {
                // A capture does not end the run: register it and bring in the next wild monster.
                LastCaptured = CurrentDef;
                BeatPokedex.Register(CurrentDef.Id);
                bool joined = !companionIds.Contains(CurrentDef.Id);
                AddCompanion();
                ShowToast(joined ? $"포획 성공! {CurrentDef.DisplayName} 동료 합류" : $"포획 성공! {CurrentDef.DisplayName} 도감 등록", now);
                monster.CancelAttack();
                monstersCaptured++;
                if (BeatLogic.ShouldStartFinishRun(monstersCaptured, monstersBeforeFinish)) BeginFinishRun(now);
                else NextWildMonster();
                return;
            }
            // Still groggy: the monster stays down and the player can throw again after the cooldown.
            monsterBody.ShowRenderers(true);
            capture.Fail(now);
            ShowToast("포획 실패! 다시 던지세요", now);
        }

        // ---------- Monster side ----------

        private void OnMonsterAnimEvent(BeatCharacter from, string key)
        {
            // Only the monster on the field may resolve a hit; events from any other roster body are ignored.
            if (from != monsterBody || key != "monsterHit") return;
            ResolveMonsterSlam(clock.Now);
        }

        private void ResolveMonsterSlam(double now)
        {
            if (!monster.Attacking || CurrentPhase != Phase.Play) return;
            Vector3 p = playerT.position;
            if (monster.InArea(p)) DamagePlayer(now);
            foreach (var u in companions)
                if (!u.Down && monster.InArea(u.Position)) DamageCompanion(u, now);
            monster.FinishAttack(now);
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
            Vector3 dir = BeatMonster.Flat(playerT.position - monsterT.position).normalized;
            playerT.position = BeatMonster.ClampArena(playerT.position + dir * 0.6f, ArenaCenter, arenaRadius);
            ShakeCamera(now, 0.25);
            ShowToast("맞음!", now);
            if (PlayerHp <= 0)
            {
                CurrentPhase = Phase.Lose;
                EndText = "패배";
                playerBody.Play("Death");
            }
        }

        // ---------- Camera ----------

        private void UpdateCamera(Vector2 look)
        {
            if (battleCamera == null) return;
            followCam.Apply(battleCamera.transform, playerT.position, monsterT.position, look, MouseSens);
        }

        private void ShakeCamera(double now, double seconds) => followCam.Shake(now, seconds);

        private void SetCursor(bool visible)
        {
            Cursor.visible = visible;
            Cursor.lockState = visible ? CursorLockMode.None : CursorLockMode.Locked;
        }

        private void ShowToast(string text, double now)
        {
            Toast = text;
            ToastUntilGame = now + 0.6;
        }
    }
}
