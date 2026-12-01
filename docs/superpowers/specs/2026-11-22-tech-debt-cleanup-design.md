# 기술 부채 정리 설계 (데모 준비 1단계)

- 날짜: 2026-11-22
- 브랜치: NewGameDev
- 상태: 사용자 승인 대기

## 목적

데모 준비 6가지(판정, 튜토리얼, 음악, UI, 동료, 기술 부채) 중 첫 단계다. 뒤의 작업이 `BeatBattleController` 한 파일(958줄)을 계속 고치지 않도록 역할을 나누고, 새 박자 전투가 쓰지 않는 옛 코드를 지우고, 게임패드로도 할 수 있게 한다.

## 목표

1. 옛 시스템 삭제 (사용자 결정: 지우기).
2. 전투 입력을 Input System 액션 맵으로 옮겨 키보드·마우스와 게임패드를 모두 지원.
3. `BeatBattleController`를 역할별로 나눔 (사용자 결정: 방식 B).
4. Build Settings에 FieldScene만 남김.

## 하지 않는 것

- 게임 규칙, 수치, 판정 창 변경 (판정 단계에서 한다).
- HUD 교체 (UI 단계). `BeatHud`(IMGUI)는 새 구조에서 읽는 값만 맞춘다.
- 키 바꾸기(리바인딩), 저장 기능.
- 아트와 소리 에셋 삭제. 멧돼지·사슴·늑대 모델(`Art/Monsters`), `Audio/Demo` 등은 씬에서 쓰지 않지만 직접 만든 에셋이라 남긴다. 뒤의 분량 작업에서 새 몬스터로 쓸 수 있다. (내 판단)

## 실패로 보는 것

- 정리 후 전투가 이전과 다르게 동작함 (명령, 콤보, 피버, 포획, 동료, 종료선).
- 씬이나 에셋의 참조가 깨짐 (Missing Script, 빈 참조).

## 지울 것

삭제 전에 남는 파일(FieldScene, Beat 스크립트, 남기는 에디터 도구)이 GUID나 타입으로 참조하지 않는지 확인한다. 참조가 남아 있으면 지우지 않고 보고한다.

- 스크립트: `Scripts/Data`, `Scripts/Gameplay`(Field·Flow·Inventory·Rhythm), `Scripts/Persistence`, `Scripts/Presentation`, `Scripts/Input`의 `GameInputReader`·`InputModeController`·`InputRebindingController`·`RhythmInputBridge`
- 에디터 도구: `DemoArtBuilder`, `DemoAudioBuilder`, `DemoUiBuilder`
- 씬: `Battle/BattleValidation`, `Bootstrap/GameplayValidation`, `Bootstrap/InputValidation`, `Field/FieldValidation`, `Assets/Scenes/SampleScene`
- 테스트: `Tests/Manual` 전체. 어제 만든 `FieldSceneWiringTests`도 지운다(검사 대상인 `InputModeController`가 없어짐).
- 데이터: `Validation_crimson/melo/mint` 몬스터 정의, `Data/Spawning`, `Data/Settings` (참조 확인 후), `Prefabs/Monsters/ValidationMonster`
- FieldScene: `Input` 오브젝트(두 컴포넌트). `EventSystem`은 UI 단계에서 쓰므로 남긴다.
- `Resources/Demo` 폰트: 옛 `DemoTypography`만 쓴다. UI 단계에서 한글 폰트가 필요하므로 남긴다.

남기는 것: Beat 스크립트 전부, `BeatMeleeSetup`, `PlayerModelBuilder`, `OakTreeBuilder`, Ogre·Skeleton 몬스터 정의, 모든 아트·소리 에셋.

`BeatMeleeSetup`이 옛 `FieldCameraRig`를 찾는 부분과 `BeatBattleController`의 `fieldCameraRig` 참조는 지운다. 지금도 항상 꺼진 채로만 쓰이는 죽은 코드다.

## 입력

`GameInputActions.inputactions`의 옛 맵(Field, Rhythm, Common)을 `Beat` 맵 하나로 바꾼다. `UI` 맵은 UI 단계를 위해 남긴다. C# 클래스는 Unity가 다시 생성한다.

| 액션 | 키보드·마우스 | 게임패드 |
|---|---|---|
| CmdLeft / CmdUp / CmdRight / CmdDown | 화살표 키 | 십자키 + 오른쪽 버튼(서쪽/북쪽/동쪽/남쪽) |
| Throw (포획 공) | 마우스 왼쪽 | 오른쪽 트리거 |
| Look (카메라) | 마우스 이동 | 오른쪽 스틱 |
| Pause | P | Start |
| Dex (도감) | Esc | Select |
| Title | Tab | (없음) |
| StartGame (타이틀에서 시작) | Enter, Space | 남쪽 버튼 |

- 명령 키를 누른 시각은 액션 콜백의 이벤트 시각(`context.time`)으로 잰다. 지금의 `InputState.currentTime - kb.lastUpdateTime` 보정보다 정확하다. 판정 결과가 이전과 같은지 Play 키 주입으로 확인한다.
- 오른쪽 스틱은 프레임 시간을 곱해 마우스와 비슷한 속도로 맞춘다. 정확한 값은 구현할 때 정한다.

## 나누는 구조

`BeatBattleController`(MonoBehaviour)는 흐름(타이틀, 시작, 일시정지, 승패), 몬스터와 동료 연결, 피해 처리만 맡는다. 나머지는 아래로 옮긴다.

| 새 단위 | 형태 | 맡는 일 |
|---|---|---|
| `BeatInput` | 일반 클래스 (액션 맵 소유) | 이번 프레임 명령 키와 누른 시각, 던지기·일시정지 등 버튼, 카메라 입력값 |
| `BeatCommandRunner` | 일반 클래스 (Unity 의존 없음) | 명령 버퍼, 박 판정, 정확 판정, 콤보·피버, 명령 예약과 실행 박, 현재 모드 |
| `BeatCapture` | 일반 클래스 | 공 비행, 포획 확률, 재시도 대기 |
| `BeatFollowCamera` | 일반 클래스 | 3인칭 추적, 화면 흔들림 |

`BeatCommandRunner`는 이벤트로 결과를 알린다: 키 성공(키, 정확 여부), 키 거부, 박 놓침, 명령 완성, 명령 실행, 콤보 끊김, 피버 시작·끝. 컨트롤러가 이 이벤트에 소리·토스트·파티 맥동을 연결한다. 뒤의 튜토리얼과 UI도 이 이벤트를 받는다.

동료 처리(`TickCompanions` 등)는 이번에 옮기지 않는다. 동료 단계에서 능력을 바꿀 때 함께 나눈다. (내 판단: 지금 옮기면 같은 코드를 두 번 고친다.)

## 검증

- 컴파일 오류·새 경고 없음. Missing Script 없음.
- EditMode 테스트 전부 통과. `BeatCommandRunner`는 새 테스트를 먼저 쓴다(박 맞춤, 박 놓침, 콤보 끊김, 명령 완성 후 실행 박). 기존 `BeatLogicTests`는 그대로 통과.
- Play 키 주입 (unity-play-input-injection): 키보드로 전진·근접 명령, 게임패드 상태 이벤트로 같은 명령. 각각 토스트와 콤보 변화가 이전과 같은지 로그로 확인.
- Build Settings에 FieldScene 하나. Windows 개발 빌드가 오류 없이 끝나는지 확인(실행 파일 직접 플레이는 사용자 확인).
- `git status`로 의도하지 않은 ProjectSettings 변경 확인.

## 남은 결정 (구현자 몫)

- 스틱 카메라 감도 값.
- 새 클래스의 파일 위치는 `Scripts/Beat/` 안.
