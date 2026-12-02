# 섬 맵으로 교체 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 직선 길 맵을 `map_final.glb` 섬으로 바꾸고, 걸을 수 있는 칸 격자로 이동을 막고, 몬스터는 `Spawn_*` 지점에서 만나고, `Spawn_Portal`이 결승이 되게 한다.

**Architecture:** 순수 클래스 `BeatWalkGrid`(칸마다 "막힌 곳까지의 여유")가 길 직사각형과 원판 장애물을 대신한다. `BeatIslandGrid.Bake`가 지형·충돌 메시에서 격자를 굽는다. 컨트롤러는 `Walk`/`Clear`/`Settle`만 격자로 바꾸고, 조우 위치와 결승 판정을 지점 목록으로 바꾼다. 막힌 돌진은 `BeatMonster`가 길이를 한 번 재서 움직임·피해·예고에 같이 쓴다.

**Tech Stack:** Unity 6000.6, C#, NUnit EditMode 시험, glTFast(`GltfImporter`), Unity MCP(`run_tests`, `execute_code`, 씬 도구).

**Spec:** `docs/superpowers/specs/2026-12-02-island-map-design.md` (승인 2026-12-02: "승인, 순환으로 진행해줘")

## Global Constraints
- 칸 0.5 m, 경사 한도 40°, 충돌 메시는 땅 위 0.4~1.5 m 판만 막음, 다리 `_col`은 막지 않음(상판은 땅).
- 섬 밖은 높이가 아니라 `Spawn_Player`와의 연결로 정한다. 강바닥은 땅이 있고 경사 ≤ 40°면 걸을 수 있다.
- `PushOut`은 반경 5 m 안, 같은 연결 영역만. 없으면 옮기지 않는다.
- 스폰 지점은 로스터 최대 몸 반지름(2.4 m)이 서 있을 수 있어야 한다.
- 한 판 2마리(`monstersBeforeFinish = 2`), 종은 `fightCount % roster.Length` 순환(지점 이름은 표시용). 지점은 시작점에서 가까운 순.
- 결승: `Spawn_Portal`까지 수평 3 m 안. HUD "포털까지 N m".
- 막힌 돌진: 길이를 한 번 재서 움직임·피해·예고에 같이 쓰고, 속도는 줄여 박에 맞춘다(`ChargeDashSec` 그대로).
- 보이는 투명 벽 없음. glb는 복사본 `Assets/_Project/Art/Map/map_final.glb`(SHA-256 `D21122378A5820D9B6227C40ABD1558FDF38CF78D8F1DA32282F0913538F028E`) 기준. 가져올 때 uv2를 지우지 않는다.
- 커밋: 제목+본문, 끝에 `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`. 푸시·병합은 사용자가 말할 때만. `Assets/_Recovery`는 커밋하지 않는다. 보고는 한국어.
- 시험 규칙: 실패하는 것을 먼저 본다. 씬 도구(`BuildIsland`)는 씬 시험으로 확인한다. Unity 도구 순서: 새 파일은 `refresh_unity(scope all, mode force, compile request)` 뒤 `run_tests`; 컴파일 직후 Play 금지.

## Review Focus
1. 연결되지 않은 작은 땅(섬 안의 외딴 칸)이 걸을 수 있는 곳으로 남아 몬스터가 닿을 수 없는 곳에 놓임 → Task 1 `KeepsOnlyCellsConnectedToTheSeed`, Task 6 `EverySiteAndThePortalAreReachableFromTheStart`.
2. 큰 몸이 좁은 곳에서 밀려나 벽·강 건너로 순간이동 → Task 1 `PushOut_DoesNotJumpAcrossAWall`, Task 6 `SitesFitTheBiggestBody`.
3. 포획 횟수가 지점 수보다 많을 때(지점 목록 끝) → Task 3 `SiteIndex_WrapsAroundTheList`.
4. 판을 다시 시작(Tab → 시작)하면 지점 번호·플레이어 자리가 처음으로 → Task 7 Play 하네스 Step 2(두 번째 판의 첫 몬스터가 첫 지점에 있는지).
5. 돌진이 벽을 정면으로 보는 경우(열린 길이 0) → Task 4 `ChargeLength_ZeroWhenBlockedAtTheStart`(0으로 나누기 없음, 움직이지 않고 피해 구역이 비어 있음).

---

### Task 1: `BeatWalkGrid` (순수 로직)

**Files:**
- Create: `Assets/_Project/Scripts/Beat/BeatWalkGrid.cs`
- Test: `Assets/_Project/Tests/Editor/BeatWalkGridTests.cs`

**Interfaces:**
- Produces (namespace `BeatCatch.Beat`):
  - `public sealed class BeatWalkGrid`
  - `public static BeatWalkGrid Create(Vector2 min, Vector2 max, float cellM, System.Func<float, float, bool> blockedAt, Vector3 connectedTo)` — `blockedAt(x, z)`는 칸 중심에서 불린다. 격자 밖은 막힌 곳. `connectedTo`와 이어지지 않은 열린 칸은 막힌 칸으로 바꾼 뒤 여유를 계산한다. `connectedTo` 칸이 막혀 있으면 `ArgumentException`.
  - `public float Clearance(float x, float z)` — 가장 가까운 막힌 칸의 가장자리까지의 거리(m), 막힌 칸·격자 밖은 0. 시험 허용 오차 0.25 m.
  - `public bool CanStand(Vector3 p, float radius)` — `Clearance >= radius`.
  - `public Vector3 Step(Vector3 from, Vector3 to, float radius)` — 도착점에 설 수 있으면 `to`, 아니면 x만·z만 움직인 점을 차례로 시도, 그래도 안 되면 `from`. 높이는 `from.y`. `from`이 설 수 없는 곳이면 `PushOut(from)`에서 시작.
  - `public Vector3 PushOut(Vector3 p, float radius, float maxSearchM = 5f)` — 설 수 있으면 `p`. 아니면 반경 `maxSearchM` 안, `p`가 있는 칸과 같은 연결 영역(여유 ≥ radius)에서 가장 가까운 설 수 있는 칸 중심. 없으면 `p`.
  - `public float OpenLength(Vector3 origin, Vector3 dir, float maxLength, float radius)` — `dir`(수평)로 0.25 m씩 가서 처음 설 수 없게 되는 곳 직전까지의 거리, 최대 `maxLength`. `origin`에 설 수 없으면 0.
  - `public bool Reachable(Vector3 from, Vector3 to, float radius)` — 여유 ≥ radius인 칸만 지나 이어지는지(8방향 칸 이동).

- [ ] **Step 1: 실패하는 시험 작성** (`BeatWalkGridTests`, 격자는 `Create(new(0,0), new(20,20), 0.5f, (x,z) => <수식>, new Vector3(2,0,2))`로 만든다)
  - `Clearance_GrowsAwayFromAWall`: x ≥ 10이 막힘 → `Clearance(9.75, 5)` ≈ 0.25, `Clearance(5, 5)` ≈ 5 (±0.25), `Clearance(12, 5)` == 0.
  - `CanStand_DependsOnTheBodyRadius`: 위 격자에서 `CanStand((8.5,0,5), 1.0)` true, `CanStand((9.5,0,5), 1.0)` false, 반지름 0.3은 true.
  - `Step_HeadOnIntoAWall_Stops` / `Step_AtAnAngleIntoAWall_SlidesAlongIt`: 벽 x ≥ 10, 반지름 0.5, `from=(8,0,5)`에서 `to=(10.5,0,5)`는 x가 9.5 이하에서 멈추고 z 불변; `to=(10.5,0,7)`은 z가 7까지 간다(x는 9.5 이하).
  - `Step_NeverEndsWhereTheBodyCannotStand`: 무작위 걸음 500번(고정 시드) 뒤 모든 점에서 `CanStand` true.
  - `PushOut_MovesToTheNearestStandableSpot` (벽 안쪽 `(10.4,0,5)` → x ≈ 9.5 이하 근처), `PushOut_DoesNotJumpAcrossAWall`: 폭 1 m 벽(x 9~10)이 있고 반대편이 열린 격자에서 벽 한가운데의 점은 maxSearch 2 m면 같은 쪽으로만 나온다(결과 x ≤ 9 − radius 또는 결과 == 입력).
  - `KeepsOnlyCellsConnectedToTheSeed`: 가운데 세로 벽(x 10)으로 갈린 격자, 시드는 왼쪽 → 오른쪽 `Clearance` == 0, `Reachable((2,0,2),(15,0,5),0.3)` false.
  - `OpenLength_StopsInFrontOfAnObstacle`: x ≥ 10이 막힘, 반지름 0.5 → `OpenLength((5,0,5), Vector3.right, 20, 0.5f)` ≈ 4.5 (±0.5), 막히지 않은 쪽은 `maxLength` 그대로, 시작점이 막혔으면 0.

- [ ] **Step 2: 시험 실행해 실패 확인** — 새 파일이라 `refresh_unity(all, force, compile request)` 뒤 `run_tests EditMode` 필터 `BeatWalkGridTests`. 기대: 컴파일 오류(`BeatWalkGrid` 없음)를 스텁(빈 메서드)으로 막은 뒤 위 시험이 *assert 실패*로 실패.
- [ ] **Step 3: `BeatWalkGrid` 구현** — `bool[] blocked` + `float[] clearance`. 연결 영역은 시드에서 8방향 flood fill. 여유는 막힌 칸까지의 유클리드 거리 변환(정확도 ±0.25 m면 충분). `PushOut`은 같은 연결 영역 조건을 `Reachable` 방식(여유 ≥ radius 칸의 flood)으로 확인한다.
- [ ] **Step 4: 시험 통과 확인** — 같은 필터가 모두 통과.
- [ ] **Step 5: 커밋** — `feat: 걸을 수 있는 칸 격자(BeatWalkGrid) 추가`

### Task 2: `BeatIslandGrid.Bake` (지형·충돌 메시에서 격자 굽기)

**Files:**
- Create: `Assets/_Project/Scripts/Beat/BeatIslandGrid.cs`
- Test: `Assets/_Project/Tests/Editor/BeatIslandGridTests.cs`

**Interfaces:**
- Consumes: `BeatWalkGrid.Create(...)`, `BeatTerrain.Height(Vector3 p, IReadOnlyList<Collider> ground, float fallback)`.
- Produces: `public static class BeatIslandGrid` — `public const float SlopeLimitDeg = 40f, BlockBottomM = 0.4f, BlockTopM = 1.5f;` `public static BeatWalkGrid Bake(IReadOnlyList<Collider> ground, IReadOnlyList<Collider> blockers, Vector3 connectedTo, float cellM = 0.5f)`.
  - 영역 = `ground` 콜라이더 bounds의 XZ 합집합 + 1 m. 칸 (x,z)는 막힘: 땅 없음(`Height`가 `float.NaN`), 이웃(±cellM) 중 땅 없음, 경사 > `SlopeLimitDeg`(이웃 높이 차 중 최대 기준), 또는 `blockers`의 콜라이더가 `(x, h+BlockBottomM .. h+BlockTopM, z)` 칸 크기 상자와 겹침(`Physics.OverlapBox`로 받은 콜라이더 중 `blockers`에 있는 것만 센다. 비볼록 `MeshCollider`가 안 잡히면 삼각형을 칸에 직접 찍는 방식으로 바꾼다).

- [ ] **Step 1: 실패하는 시험 작성** (시험 안에서 `GameObject` + `BoxCollider`/`MeshCollider`로 만든 지형, `[TearDown]`에서 `DestroyImmediate`, 만들고 `Physics.SyncTransforms()`)
  - `FlatGround_IsWalkableUpToItsEdge_NotBeyond`: 20×20 m 평평한 `BoxCollider` 위(윗면 y=0) → 중앙 `Clearance` > 5, 영역 밖은 0.
  - `SteepBank_IsBlocked_GentleSlopeIsNot`: 같은 땅에 45° 경사 판과 20° 경사 판을 둠 → 45° 위 칸은 `Clearance` 0, 20° 위는 > 0.
  - `ATrunkInTheSlab_Blocks_ACrownAboveDoesNot`: 줄기 상자(높이 0~3)가 있는 자리는 막힘, 높이 2 m 위에 떠 있는 판(2.0~2.5)은 막지 않음.
  - `TheBridgeDeck_IsGroundNotABlocker`: 상판을 `ground`에만 넣으면 그 위 칸이 걸을 수 있다(높이 0.8 m 위).
  - `AnIsolatedPocket_IsDroppedByConnectivity`: 벽으로 둘러싼 외딴 칸은 `Clearance` 0.
- [ ] **Step 2: 시험이 실패하는지 확인** (스텁은 빈 격자 반환).
- [ ] **Step 3: `Bake` 구현** — `Task 1`의 `Create`에 `blockedAt` 람다를 넘긴다. 높이 읽기는 칸마다 `BeatTerrain.Height` 한 번 + 이웃 4번(캐시로 중복 줄이기).
- [ ] **Step 4: 시험 통과 확인**
- [ ] **Step 5: 섬에 굽는 시간 측정** — Task 5 이후 `execute_code`로 `Bake` 시간을 재서 기록(목표 1초 안. 넘으면 이 시점에 바꾼다: 에디터에서 굽고 에셋으로 저장해 `Awake`는 읽기만).
- [ ] **Step 6: 커밋** — `feat: 지형·충돌 메시에서 걸을 수 있는 격자를 굽는 BeatIslandGrid`

### Task 3: 조우 지점과 결승 판정 (순수 로직)

**Files:**
- Create: `Assets/_Project/Scripts/Beat/BeatCourse.cs`
- Modify: `Assets/_Project/Scripts/Beat/BeatLogic.cs:89` (`HasCrossedFinish` 옆에 추가; 옛 것은 Task 6에서 지움)
- Test: `Assets/_Project/Tests/Editor/BeatCourseTests.cs`, `Assets/_Project/Tests/Editor/BeatLogicTests.cs`

**Interfaces:**
- Produces: `public static class BeatCourse` — `public static System.Collections.Generic.List<Vector3> ByDistanceFrom(Vector3 start, System.Collections.Generic.IReadOnlyList<Vector3> sites)` (수평 거리 오름차순, 같으면 입력 순서), `public static int SiteIndex(int encounter, int siteCount)` (= `encounter % siteCount`, `siteCount <= 0`이면 `ArgumentException`). `BeatLogic.HasReached(Vector3 p, Vector3 target, float radiusM)` — 수평 거리 ≤ radiusM.
- 상수: `public const float PortalReachM = 3f;` (`BeatCourse`)

- [ ] **Step 1: 실패하는 시험 작성**
  - `ByDistanceFrom_SortsByFlatDistance`: 시작 (0,0,0), 지점 (30,5,0),(10,0,0),(20,9,0) → 순서 10, 20, 30(높이는 무시).
  - `SiteIndex_WrapsAroundTheList`: `SiteIndex(0,3)==0`, `(2,3)==2`, `(3,3)==0`, `(7,3)==1`; `SiteIndex(0,0)`은 예외.
  - `HasReached_IsFlatDistance`: (0,0,0)에서 (2.9,50,0)은 반지름 3에 true, (3.1,0,0)은 false.
- [ ] **Step 2: 실패 확인** (스텁 → assert 실패)
- [ ] **Step 3: 구현**
- [ ] **Step 4: 통과 확인**
- [ ] **Step 5: 커밋** — `feat: 조우 지점 순서와 포털 도착 판정(BeatCourse)`

### Task 4: 막힌 돌진 (`BeatMonster`)

**Files:**
- Modify: `Assets/_Project/Scripts/Beat/BeatMonster.cs` (`Tick`의 텔레그래프 호출 117-119, `PointFor` 187-192, `TickCharge` 229-236, `InArea` 266-270)
- Test: `Assets/_Project/Tests/Editor/BeatChargeTests.cs`

**Interfaces:**
- Produces: `public void SetLaneProbe(System.Func<Vector3, Vector3, float, float> openLength)` — `(origin, dir, maxLength) → 열린 길이`. 없으면(null) 전체 길이. `public float ChargeLengthM { get; }` — 지금 쓰는 돌진 길이(방향이 잠기기 전에는 매 틱 `Mathf.Min(def.ChargeLengthM, probe(chargeOrigin, fanDir, def.ChargeLengthM))`, 잠긴 뒤·돌진 중에는 고정). `public static float LaneLength(float open, float full) => Mathf.Clamp(open, 0f, full)`.
- 이 길이를 `UpdateTelegraph`의 길이, `PointFor`의 중간점, `TickCharge`의 이동(`def.ChargeLengthM`을 대체), `InArea`에 똑같이 쓴다. `ChargeDashSec`는 그대로라 속도가 줄어 박에 맞는다.

- [ ] **Step 1: 실패하는 시험 작성** (`BeatChargeTests`에 추가)
  - `LaneLength_ClampsToTheOpenPart`: `LaneLength(6,10)==6`, `(12,10)==10`, `(-1,10)==0`.
  - `ChargeLength_ZeroWhenBlockedAtTheStart`: 프로브가 0을 돌려주는 몬스터(시험에서 `new GameObject().AddComponent<BeatMonster>()` + `BeatMonsterDef` ScriptableObject를 `SerializedObject`로 `canCharge`, `chargeLengthM=10`, `chargeWidthM=3` 설정 + `Init`) → `ChargeLengthM == 0`, `InArea(어디든)` false, 돌진 틱 후에도 위치 불변, `NaN` 없음.
  - `Charge_BlockedAtSix_HitsOnlyTheOpenPart`: 프로브 6 → 돌진선 안 7 m 지점은 `InArea` false, 5 m 지점은 true(`AttackKind.Charge`로 `BeginAttack`을 부른 뒤).
  - 두 시험이 쓰는 몬스터 준비 코드는 시험 안 도우미 하나로 둔다. `BeatEffects`가 필요하면 `Init`에 `null`을 넘기지 말고 시험용 최소 객체를 만든다(기존 `BeatChargeTests`의 방식을 따른다).
- [ ] **Step 2: 실패 확인** (스텁 → assert 실패)
- [ ] **Step 3: 구현** — 위 인터페이스대로.
- [ ] **Step 4: 통과 확인 + 전체 `BeatChargeTests` 통과**
- [ ] **Step 5: 커밋** — `feat: 막힌 곳에서 끝나는 돌진(피해·예고·움직임 같은 길이)`

### Task 5: 컨트롤러와 씬을 섬으로 (`BuildIsland`)

**Files:**
- Modify: `Assets/_Project/Scripts/Beat/BeatBattleController.cs`(필드: 지우기 `encounterSpacingM`, `finishX`, `DefaultFinishX`, `roadMinX/roadMaxX/roadHalfWidthM`, `ClampToRoad`; 더하기 아래), `.Terrain.cs`, `.Flow.cs:87-88,115`, `.Capture.cs:79`, `.Party.cs:119`, `BeatHud.cs:87`
- Modify: `Assets/_Project/Editor/BeatMeleeSetup.cs` (`BuildRoad` → `BuildIsland`, `ApplyColliders`, `BuildFinishLine` 지우기)
- Modify: `Assets/_Project/Scenes/Field/FieldScene.unity` (도구가 저장)
- Test: Task 6

**Interfaces:**
- Consumes: Task 1~4.
- Produces (컨트롤러, 직렬화): `[SerializeField] Collider[] groundColliders`(기존), `[SerializeField] Collider[] blockerColliders`(새; `CapsuleCollider[] obstacleColliders`는 지움), `[SerializeField] Vector3 playerStart, portal`, `[SerializeField] Vector3[] encounterSites`(시작점에서 가까운 순으로 저장), `public BeatWalkGrid WalkGrid { get; }`(Awake에서 `BeatIslandGrid.Bake(groundColliders, blockerColliders, playerStart)`), `private int encounterIndex`. `public float DistanceToFinish => flat distance to portal`.
- 동작:
  - `Walk(from,to,r) => WalkGrid.Step(from,to,r)`, `Clear(p,r) => WalkGrid.PushOut(p,r)`. `Settle`은 몬스터 포함 모두 `Clear` 뒤 높이 맞춤(옛 "몬스터는 길 밖 허용" 예외 삭제). 파티 목표(`Party.cs:119`)는 `Clear(target, r)`만.
  - `monster.SetLaneProbe((o,d,max) => WalkGrid.OpenLength(o,d,max, monsterBody.BodyRadiusM))`을 `SelectMonster`/Awake에서 로스터 모든 `Ai`에 건다. `TickMonster`의 `Detour` 호출과 그 `after.y` 특수 처리는 지우되, 돌진 중 높이는 `BeatTerrain.Height`로 둔다(기존 주석의 이유 유지).
  - `ResetFight`: 플레이어를 `playerStart`에 놓고 첫 지점을 보게 한다. `encounterIndex = 0`; 첫 몬스터는 `encounterSites[BeatCourse.SiteIndex(0, n)]`, 시작점 쪽을 본다. `NextWildMonster`: `encounterIndex++`, 다음 지점(`SiteIndex`)에 놓는다. `BeginFinishRun`: 숨은 몬스터 몸을 `portal`에 둔다. `Update`의 결승은 `BeatLogic.HasReached(playerT.position, portal, BeatCourse.PortalReachM)`.
  - 높이 격자 데우기(`InitTerrain`)는 길 직사각형 대신, 전투 지점이 정해질 때(`ResetFight`/`NextWildMonster`) 그 지점 둘레 반경 15 m를 데운다(`BeatHeightField.Warm(minX,maxX,minZ,maxZ)`). `BeatHeightField` 자체는 그대로.
  - HUD(`BeatHud.cs:87`): `$"포털까지 {c.DistanceToFinish:0} m  (W로 걸어가세요)"`. 튜토리얼 문구에 "종료선"이 있으면 "포털"로 바꾼다(`Grep 종료선`으로 찾기).
- 에디터(`BuildIsland`, 메뉴 `BeatCatch/Beat Melee/Build Island`, 다시 실행해도 같은 결과):
  - 씬의 `Road`와 `Island`를 지우고 `Island` 루트 아래에 `Assets/_Project/Art/Map/map_final.glb`를 인스턴스(회전·이동 없음).
  - `map_terrain`, `prop_bridge_col`에 `MeshCollider` → `groundColliders`. `prop_*_col`(다리 제외) 렌더러 끄고 `MeshCollider` → `blockerColliders`. `map_water`는 충돌 없음.
  - `Spawn_Player` → `playerStart`, `Spawn_Portal` → `portal`, 나머지 `Spawn_*`(Bear, Boar, Wolf, Deer, Forest, Ore) → `BeatCourse.ByDistanceFrom(playerStart, …)` 결과를 `encounterSites`로 저장.
  - `Rebuild Monsters`·`Set Up Colliders`가 부르는 `ApplyColliders`는 위 배열을 쓰도록 고친다. 캐릭터 몸 캡슐(`Capsule(...)`)은 그대로 둔다.
  - 가져오기 설정: `GltfImporter`의 라이트맵 UV 생성이 꺼져 있는지 확인(`map_water`의 `mesh.uv2.Length > 0`이 참이어야 함).
- 조명: 씬을 연 채 야영지·다리·숲·포털 화면(임시 카메라 `Render`)을 보고, 어색하면 방향광·주변광·하늘만 조정. 안개·후처리는 추가하지 않는다.

- [ ] **Step 1: 시험을 먼저 옮긴다** — Task 6의 `BeatIslandSceneTests`를 쓰고(스텁 `BuildIsland` 전) 실패 확인: 씬에 `Island`가 없어 실패.
- [ ] **Step 2: 컨트롤러·에디터 도구 구현**, `refresh_unity(all, force, compile request)`, 콘솔 오류 0 확인.
- [ ] **Step 3: `BeatCatch/Beat Melee/Build Island` 실행**(`execute_menu_item`), 콘솔의 `BeatMeleeSetup:` 줄 확인.
- [ ] **Step 4: Task 6 시험이 통과하는지 확인**
- [ ] **Step 5: 조명 확인과 조정**(위), 필요하면 `Rebuild Monsters`.
- [ ] **Step 6: 커밋** — `feat: 직선 길 대신 Blender 섬 맵과 걸을 수 있는 칸 격자 사용`(glb·씬·`Art/Map` 메타 포함, `_Recovery` 제외)

### Task 6: 시험 정리와 섬 씬 시험

**Files:**
- Modify/Delete: `Assets/_Project/Tests/Editor/BeatTerrainTests.cs`(원판 시험 삭제, `Height`·`Drape`·`BeatHeightField` 시험은 남김), `BeatMoveTests.cs:105-110`(`ClampToRoad` 시험 삭제), `BeatLogicTests.cs:134-139`(`HasCrossedFinish` 시험 삭제)
- Replace: `Assets/_Project/Tests/Editor/BeatTerrainSceneTests.cs` → `BeatIslandSceneTests.cs`
- Modify (코드 삭제): `BeatTerrain.cs`(`Disc`, `Step`, `PushOut`, `Detour`, `Merge`, `PassSide`, `RoadSide`, `HeadOnLean`), `BeatMove.cs`(`ClampToRoad`), `BeatLogic.cs`(`HasCrossedFinish`), `BeatBattleController.Terrain.cs`(`obstacles`, `PassageM`)

**Interfaces:**
- Consumes: Task 5의 `WalkGrid`, `encounterSites`, `playerStart`, `portal`(시험은 `FieldScene`을 additive로 열고 `SerializedObject`로 읽는다. 기존 `BeatTerrainSceneTests`의 방식을 따른다).

- [ ] **Step 1: `BeatIslandSceneTests` 작성**(실패 확인은 Task 5 Step 1)
  - `TheIslandIsInTheScene_AndTheRoadIsGone`: `Island` 있음, `Road` 없음, 땅 콜라이더 ≥ 2, `blockerColliders` ≥ 1, `map_water`에 콜라이더 없음, `map_water` 메시 uv2 있음.
  - `SpawnsAreReadFromTheMap`: `encounterSites` 6개, 시작점에서 가까운 순(오름차순), `portal`·`playerStart`가 맵의 `Spawn_Portal`·`Spawn_Player`와 같음.
  - `SitesFitTheBiggestBody`: `Bake`한 격자에서 각 지점·`playerStart`·`portal`이 로스터 최대 `BodyRadiusM`(2.4)으로 `CanStand`. 실패하는 지점이 있으면 그 지점과 가장 가까운 설 수 있는 자리(5 m 이내)를 메시지로 출력하고, 도구가 그 자리로 옮겨 저장하게 하거나(5 m 이내) 사용자에게 보고.
  - `EverySiteAndThePortalAreReachableFromTheStart`: `Reachable(playerStart, 지점/portal, 플레이어 반지름)`이 모두 true(몸 크기 1.0 m로도 시도해 보고 값은 메시지로).
  - `GroundHeightIsReadAtEverySpawn`: 각 지점에서 `BeatTerrain.Height(...)`가 `NaN`이 아니고, `Spawn_*` 높이와 1.5 m 안.
- [ ] **Step 2: 시험 삭제·코드 삭제**(위 목록; 지워진 API를 쓰는 곳이 없는지 `Grep`으로 확인)
- [ ] **Step 3: 전체 EditMode 실행** — 기대: 모두 통과(개수는 이전 161에서 삭제·추가 반영해 보고). 실패한 시험은 이름을 보고에 적는다.
- [ ] **Step 4: 커밋** — `refactor: 길 전용 코드와 시험 정리, 섬 씬 시험 추가`

### Task 7: Play 하네스와 화면 확인

**Files:** (코드 변경 없음, 수정이 필요하면 해당 Task 파일)

- [ ] **Step 1: 하네스(입력 주입, `unity-play-input-injection` 방식)**: 시작 → `playerStart`에서 시작 확인 → 1번 지점까지 W로 걷기(`TryStep`으로 격자 밖·벽을 못 넘는지 위치 기록) → 전투 시작(`monster.BattleStarted`) → 몬스터 HP를 0으로 만들고 볼 던지기(포획 확률은 반복 시도) → 2번 지점 → 포털 → `Phase.Win`. 로그 줄 접두어 `ISLE`.
- [ ] **Step 2: 같은 하네스에서 확인할 값**: 땅과의 간격(플레이어·몬스터·동료 최대), 막힌 곳에서의 정지(걷기 입력을 벽 쪽으로 3초 주고 위치 변화), 오류 로그 0, 두 번째 판(Tab → Enter)의 첫 몬스터가 첫 지점에 있음(Review Focus 4).
- [ ] **Step 3: 돌진 확인**: `boar`(돌진) 슬롯을 지점 앞에 벽·나무가 있는 방향으로 놓고 `ChargeLengthM`이 줄고 `InArea`와 텔레그래프가 같은 길이를 쓰는지 로그.
- [ ] **Step 4: 화면**: 야영지(시작), 다리, 숲 가장자리, 포털에서 임시 카메라로 찍어 캐릭터 크기·질감·물 색을 눈으로 본다. 이 하네스가 못 보는 것(조작감, 카메라가 나무·언덕에 묻히는 체감, 프레임)은 보고에 적는다.
- [ ] **Step 5: 격자 굽는 시간(Task 2 Step 5)과 `Awake`가 걸린 시간 기록**

### Task 8: 문서와 마무리

**Files:**
- Modify: `README.md`(게임 흐름·개발 표에서 길 설명, 크레딧에 맵), `docs/CREDITS.md`(맵: 사용자가 만든 것, 텍스처는 `final_pass\textures\SOURCES.md`를 따라 Poly Haven CC0, Kenney NatureKit 항목은 더 쓰지 않으면 정리), `docs/smoke-test-beat-melee.md`(길·결승선 행을 섬·포털로)

- [ ] **Step 1: 문서 고치기**(위). `Grep`으로 "종료선", "결승선", "Build Road", "길"을 찾아 남은 곳 확인.
- [ ] **Step 2: 전체 EditMode 한 번 더, 콘솔 오류 0 확인, `git status`에서 `_Recovery`·`ProjectSettings` 변경 없음 확인**
- [ ] **Step 3: 커밋** — `docs: 섬 맵과 포털 결승에 맞춰 문서 갱신`
- [ ] **Step 4: 한국어 보고**(바뀐 것, 잰 값, 확인 못 한 것, 관찰 기록 목록). 푸시·병합은 하지 않는다.
