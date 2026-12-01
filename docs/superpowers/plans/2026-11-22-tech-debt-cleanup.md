# 기술 부채 정리 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 옛 시스템을 지우고, 전투 입력을 액션 맵(키보드·마우스 + 게임패드)으로 옮기고, `BeatBattleController`를 4개 단위로 나눈다. 동작은 바꾸지 않는다.

**Architecture:** 컨트롤러(MonoBehaviour)는 흐름·연결·피해만 남는다. `BeatCommandRunner`(Unity 의존 없음, 이벤트로 결과 알림), `BeatCapture`, `BeatFollowCamera`, `BeatInput`(생성된 `GameInputActions`의 `Beat` 맵 소유)은 일반 C# 클래스다.

**Tech Stack:** Unity 6 URP, Input System, NUnit EditMode 테스트, Unity MCP(execute_code, run_tests, read_console).

**Spec:** `docs/superpowers/specs/2026-11-22-tech-debt-cleanup-design.md`

## Global Constraints

- 게임 규칙·수치·판정 창은 바꾸지 않는다 (windowMs 250, perfectWindowMs 80, bpm 100 그대로).
- 아트·소리 에셋은 지우지 않는다.
- 커밋하지 않는다 (사용자 규칙: 요청할 때만). 각 작업 끝은 커밋 대신 컴파일·테스트 확인.
- 새 파일은 `Assets/_Project/Scripts/Beat/`, 테스트는 `Assets/_Project/Tests/Editor/`. 네임스페이스 `BeatCatch.Beat`.
- 씬 변경은 에디터(MCP)로 하고 저장한다. YAML 직접 수정 금지.

## Review Focus

1. 일시정지 후 재개: 명령 예약 박·콤보 만료 박이 시계 기준이라 이전처럼 유지돼야 한다 → Task 2 테스트 `Tick_AfterLongGap_ExpiresComboOnce`.
2. 그로기·공 비행 중 입력: 콤보가 끊기지 않고 기다려야 한다 → Task 2 테스트 `Tick_WhileBlocked_KeepsCombo`.
3. 한 프레임에 두 키가 눌림(키보드 화살표 + 게임패드 동시): 첫 키만 처리, 둘째는 같은 박 두 번째 입력이라 거부 → Task 4 Play 확인 항목.
4. 게임패드가 연결되지 않은 상태: 키보드·마우스만으로 그대로 동작, null 오류 없음 → Task 4 Play 확인 항목.
5. 타이틀(Tab)로 나갔다 다시 시작: 러너 상태가 초기화돼야 한다 → Task 2 테스트 `Reset_ClearsBufferComboModeAndQueue`.

---

### Task 1: 옛 시스템 삭제와 빌드 목록

**Files:**
- Delete (파일과 `.meta` 함께): `Assets/_Project/Scripts/{Data,Gameplay,Persistence,Presentation}/`, `Assets/_Project/Scripts/Input/{GameInputReader,InputModeController,InputRebindingController,RhythmInputBridge}.cs`, `Assets/_Project/Editor/{DemoArtBuilder,DemoAudioBuilder,DemoUiBuilder}.cs`, `Assets/_Project/Tests/Manual/`, `Assets/_Project/Tests/Editor/FieldSceneWiringTests.cs`, 씬 `Battle/BattleValidation`, `Bootstrap/GameplayValidation`, `Bootstrap/InputValidation`, `Field/FieldValidation`, `Assets/Scenes/SampleScene.unity`, `Data/Definitions/Monsters/Validation_*.asset`, `Prefabs/Monsters/ValidationMonster.prefab`, 참조 확인 후 `Data/Spawning/`, `Data/Settings/`
- Modify: `Assets/_Project/Editor/BeatMeleeSetup.cs` (FieldCameraRig 찾는 부분 제거), `PlayerModelBuilder.cs` (옛 네임스페이스 참조가 있으면 제거), `BeatBattleController.cs` (`fieldCameraRig` 필드·`SetFieldCamera`·`SetReferences`의 rig 인자 제거)
- Scene: FieldScene의 `Input` 오브젝트 삭제
- ProjectSettings: Build Settings = FieldScene 하나

- [ ] **Step 1:** 삭제 대상 각 `.meta`의 GUID를 남는 파일(FieldScene, `Scripts/Beat`, 남는 Editor 도구, `Data/Definitions` 나머지, Prefabs, Animations)에서 grep. 남는 파일이 참조하는 항목은 목록에서 빼고 보고.
- [ ] **Step 2:** FieldScene에서 `Input` 오브젝트를 MCP로 삭제하고 씬 저장.
- [ ] **Step 3:** 파일 삭제(`rm`, git 스테이징 안 함), 남는 코드의 옛 참조 제거.
- [ ] **Step 4:** `refresh_unity` 후 `read_console` 오류 0개 확인. 생성 클래스 `GameInputActions.cs`는 이 단계에서 그대로 컴파일돼야 한다.
- [ ] **Step 5:** `EditorBuildSettings.scenes = { FieldScene }` (execute_code). `ProjectSettings/EditorBuildSettings.asset` diff 확인.
- [ ] **Step 6:** EditMode 전체 실행. Expected: `BeatLogicTests` 전부 PASS (Wiring 테스트 삭제로 34개).
- [ ] **Step 7:** FieldScene에 Missing Script 없는지 execute_code로 `GameObjectUtility.GetMonoBehavioursWithMissingScriptCount` 합계 0 확인.

### Task 2: BeatCommandRunner

**Files:**
- Create: `Assets/_Project/Scripts/Beat/BeatCommandRunner.cs`
- Test: `Assets/_Project/Tests/Editor/BeatCommandRunnerTests.cs`
- Modify: `BeatBattleController.cs` (명령 관련 필드·`HandleCommandKeys`·`TickQueuedCommand`·`ExecuteCommand`·`BreakCombo`·`Commands` 배열을 러너로 대체)

**Interfaces:**
- Produces:
  - `public enum CommandKind { Advance, Melee, Ranged, Defend }` (컨트롤러 안의 private enum을 옮김)
  - `public readonly struct BeatCommand { string Keys; CommandKind Kind; int Damage; string Name; }` + `public static readonly BeatCommand[] All` (지금 `Commands` 배열 값 그대로: QQWW 전진 0, QWER 근접 공격 5, WWEE 원거리 공격 3, EERR 방어 0)
  - `public readonly struct BeatTiming(double bpm, double offsetSec, double windowSec, double perfectWindowSec)` + `double BeatSec`
  - `public enum PressResult { Rejected, Accepted, Completed }`
  - `BeatCommandRunner(BeatTiming timing)`
  - 상태: `string Buffer`, `int Combo`, `bool Fever`, `CommandKind? Mode`, `int ModeDamage`, `int ModePerfect`, `bool HasQueued`, `string QueuedName`, `string ModeName` (지금 문자열 그대로)
  - `PressResult Press(int keyIndex, double pressTime)` — keyIndex 0..3 = ←↑→↓ (Q W E R)
  - `void Tick(double now, bool blocked)` — blocked = 그로기 또는 공 비행. 콤보 만료, 박 놓침, 예약 명령 실행을 처리
  - `void CancelQueued()`, `void ClearBuffer()`, `void ClearMode()`, `void Reset()`
  - 이벤트: `event Action<int, bool> KeyAccepted` (keyIndex, perfect), `event Action KeyRejected`, `event Action BeatMissed`, `event Action<bool> ComboBroken` (wasFever), `event Action<BeatCommand, int, string> CommandExecuted` (명령, 실행 박, 토스트 문구)
- 판정 알고리즘은 지금 `HandleCommandKeys`(582–662행)와 `TickQueuedCommand`(687–694행)를 그대로 옮긴다. 시작 키는 측정 박 `MeasureBeat(index) == CommandLength`에서만, 이후 키는 `HitsExpectedBeat`, 접두어 아니면 거부. 토스트 규칙: 피버 진입이면 `"피버! " + Name`, 4키 전부 정확이면 `Name + " 정확!"`, 아니면 `Name`.

테스트 공통: `new BeatTiming(100, 0, 0.25, 0.08)` (한 박 0.6 s, 측정 박 4 = 2.4 s).

- [ ] **Step 1: 실패하는 테스트 작성**
  - `Press_StartOffTheCommandBeat_IsRejected`: `Press(0, 0.6)` == Rejected, `Buffer == ""`.
  - `Press_FourKeysOnBeats4To7_CompletesAndExecutesOnBeat7`: Q,W,E,R를 2.4/3.0/3.6/4.2에 Press → 마지막 Completed. `Tick(4.19,false)` 후 CommandExecuted 없음, `Tick(4.2,false)` 후 1회, Kind == Melee, execBeat == 7, `Mode == Melee`, `ModeDamage == 5`.
  - `Press_AllPerfect_ToastSaysPerfectAndComboIsOne`: 정확히 박 위에 4키 → 실행 토스트 `"근접 공격 정확!"`, `Combo == 1`.
  - `Press_WrongPrefix_IsRejectedAndBufferKept`: Q(2.4) 후 R(3.0) → Rejected, `Buffer == "Q"`, KeyRejected 1회.
  - `Tick_NextBeatPassesWithoutKey_RaisesBeatMissedAndClears`: Q(2.4) 후 `Tick(3.0 + 0.26, false)` → BeatMissed 1회, `Buffer == ""`.
  - `Tick_WhileBlocked_KeepsCombo`: 명령 하나 완성(Combo 1) 후 `Tick(20.0, true)` → `Combo == 1`, ComboBroken 0회.
  - `Tick_AfterLongGap_ExpiresComboOnce`: Combo 1 후 `Tick(20.0,false)` 두 번 → ComboBroken 정확히 1회, `Combo == 0`.
  - `Reset_ClearsBufferComboModeAndQueue`: 진행 중 상태에서 Reset → Buffer "", Combo 0, Mode null, HasQueued false.
- [ ] **Step 2:** `run_tests` EditMode `BeatCommandRunnerTests` → 컴파일 실패(타입 없음) 확인.
- [ ] **Step 3:** `BeatCommandRunner.cs` 구현.
- [ ] **Step 4:** 테스트 PASS 확인.
- [ ] **Step 5:** 컨트롤러가 러너를 쓰게 바꿈. 이벤트 연결: KeyAccepted → `metronome.PlayDrum(i, perfect)` + `PulseParty()`; KeyRejected → `PlayDrum(4)`; BeatMissed → 토스트 "박 놓침"; ComboBroken(wasFever) → wasFever면 "피버 끝"; CommandExecuted → 지금 `ExecuteCommand`의 동료 스윙 박·방어 깜빡임·토스트·`swingBeat`. 그로기·종료선·승리 때 `CancelQueued`/`ClearMode`/`ClearBuffer` 호출은 지금 코드가 `hasQueued=false`/`mode=null`/`commandBuffer=""` 하던 자리 그대로. `Fever`, `Combo`, `CommandTyped`, `ModeName`, `QueuedName` 공개 속성은 러너에서 읽어 HUD가 그대로 동작.
- [ ] **Step 6:** EditMode 전체 PASS, 콘솔 오류 0.

### Task 3: BeatCapture, BeatFollowCamera

**Files:**
- Create: `Assets/_Project/Scripts/Beat/BeatCapture.cs`, `Assets/_Project/Scripts/Beat/BeatFollowCamera.cs`
- Modify: `BeatBattleController.cs` (`TryThrowBall`·`TickBall`의 비행·확률 부분, `UpdateCamera`·`CameraForward`·`LateUpdate` 흔들림·`ShakeCamera`)
- Test: `Assets/_Project/Tests/Editor/BeatCaptureTests.cs`

**Interfaces:**
- `BeatCapture(float flightSec, float cooldownSec)`; `bool Active`; `bool TryThrow(double now, Vector3 from, Vector3 to)` (Active이거나 쿨다운 중이면 false); `bool Tick(double now, out Vector3 ballPos)` — 비행 중 true와 위치(지금 공식: Lerp + `1.5 * sin(πk)` 높이), 착지한 프레임에 false를 돌려주고 `Landed`가 그 프레임만 true; `void Fail(double now)` (쿨다운 시작); `void Reset()`; `static float Chance(float min, float max, int hp, int maxHp)` (지금 `Mathf.Lerp(min,max,1-hp/maxHp)`).
- `BeatFollowCamera`; `float Yaw`, `float Height`(초기 3.2); `void Apply(Transform cam, Vector3 player, Vector3 monster, Vector2 lookDelta, float sens)` (지금 `UpdateCamera` 공식 그대로, FOV 42); `void Shake(double now, double sec)`; `void ApplyShake(Transform cam, double now)`; `void Reset()`.
- 포획 성공 처리(도감, 동료 추가, 다음 몬스터)는 컨트롤러에 남는다.

- [ ] **Step 1:** 실패하는 테스트: `TryThrow_DuringCooldown_ReturnsFalse` (Fail(1.0) 후 `TryThrow(2.0,...)` false, `TryThrow(2.6,...)` true, cooldown 1.5), `Tick_AfterFlight_LandsOnce` (flight 0.6, Throw at 0 → Tick(0.3) true, Tick(0.6) false·Landed true, Tick(0.7) false·Landed false), `Chance_AtZeroHp_IsMax` (`Chance(0.05,0.9,0,150) == 0.9`).
- [ ] **Step 2:** 실패 확인. **Step 3:** 구현. **Step 4:** PASS.
- [ ] **Step 5:** 컨트롤러가 두 클래스를 쓰게 바꿈. `ResetFight`에서 둘 다 Reset. EditMode 전체 PASS, 콘솔 오류 0.

### Task 4: Beat 액션 맵, BeatInput, 게임패드

**Files:**
- Modify: `Assets/_Project/Input/GameInputActions.inputactions` (Field·Rhythm·Common 맵 삭제, `Beat` 맵 추가, `UI` 맵 유지, 컨트롤 스킴 `KeyboardMouse` + `Gamepad`)
- Regenerate: `Assets/_Project/Scripts/Input/Generated/GameInputActions.cs` (임포터의 Generate C# Class 설정 유지 → 재임포트로 재생성)
- Create: `Assets/_Project/Scripts/Beat/BeatInput.cs`
- Modify: `BeatBattleController.cs` (`Keyboard.current`/`Mouse.current` 직접 읽기 제거)

**Interfaces:**
- 액션(전부 Button, Look만 Value Vector2): `CmdLeft`(←, 십자 왼쪽, buttonWest), `CmdUp`(↑, 십자 위, buttonNorth), `CmdRight`(→, 십자 오른쪽, buttonEast), `CmdDown`(↓, 십자 아래, buttonSouth), `Throw`(마우스 왼쪽, rightTrigger), `Look`(마우스 delta, rightStick), `Pause`(P, start), `Dex`(Esc, select), `Title`(Tab), `StartGame`(Enter, Space, buttonSouth).
- `BeatInput : IDisposable`; `void Enable()`; `int TakeCommand(out double pressInputTime)` — 이번 프레임 첫 명령 키 0..3 또는 -1, 시각은 `performed` 콜백의 `context.time`(InputState 시간); `bool Throw`, `bool Pause`, `bool Dex`, `bool Title`, `bool StartGame` (이번 프레임 눌림); `Vector2 LookDelta` — 마우스 delta는 그대로, 스틱은 `stick * 600f * Time.unscaledDeltaTime`(픽셀 환산; 감도 값은 Play에서 조정 가능); `void EndFrame()` (프레임 큐 비우기).
- 컨트롤러: 판정 시각 `t = now - Math.Clamp(InputState.currentTime - pressInputTime, 0, 0.1)` 후 `runner.Press(key, t)`. 한 프레임에 키가 여러 개면 첫 키만.
- 남쪽 버튼이 `CmdDown`과 `StartGame`에 같이 묶이지만 StartGame은 타이틀 화면에서만 읽으므로 충돌 없다.

- [ ] **Step 1:** 액션 에셋을 수정하고 재임포트. 콘솔 오류 0, 생성 클래스에 `Beat` 맵 존재 확인.
- [ ] **Step 2:** `BeatInput` 작성, 컨트롤러 연결, `OnEnable`/`OnDisable`/`OnDestroy`에서 Enable/Dispose.
- [ ] **Step 3:** EditMode 전체 PASS.
- [ ] **Step 4:** Play 키 주입(키보드): 측정 박 4–7에 ←↑→↓ → 로그에 토스트 "근접 공격"(또는 "정확!"), 콤보 0→1. ←←↑↑ → "전진", 플레이어 x 증가.
- [ ] **Step 5:** Play 주입(게임패드): `InputSystem.AddDevice<Gamepad>()` 후 `GamepadState().WithButton(GamepadButton.West/North/East/South)` 같은 박 계획 → 같은 결과. 끝나면 `RemoveDevice`.
- [ ] **Step 6:** Review Focus 3·4: 같은 박에 키보드 ←와 게임패드 West 동시 → 북 1회만, 버퍼 "Q". 게임패드 제거 상태에서 Step 4 재확인, 콘솔 오류 0.
- [ ] **Step 7:** 정지 후 `git status`: `ProjectSettings`/`*.inputsettings` 의도치 않은 변경 되돌림.

### Task 5: 최종 확인

- [ ] **Step 1:** EditMode 전체 PASS (BeatLogic + CommandRunner + Capture).
- [ ] **Step 2:** `BeatBattleController.cs` 줄 수 확인 (목표: 이전 958줄에서 크게 줄어듦; 숫자 보고).
- [ ] **Step 3:** Windows 개발 빌드 (execute_code `BuildPipeline.BuildPlayer`, 출력 `Builds/Dev/BeatChatch.exe`, `Builds/`는 git에 넣지 않음 — `.gitignore` 확인) → `BuildResult.Succeeded`.
- [ ] **Step 4:** 문서 갱신: `docs/smoke-test-beat-melee.md`에 게임패드 조작 줄 추가.
- [ ] **Step 5:** 사용자에게 보고: 지운 목록, 남긴 이유, 테스트·Play·빌드 결과, 실행 파일 직접 플레이는 사용자 확인 필요.
