# 버그 리포트: 레인 입력이 판정 창 안의 같은 레인 큐를 놓침

- 날짜: 2026-11-02
- 브랜치: NewGameDev (기준 커밋 7be0cee)
- 상태: 수정 완료, 회귀 검사 추가 (Unity Play Mode 확인 전)
- 영역: `RhythmJudgementSession.PressInternal` (3레인 리듬 판정)

## 증상

16분음표 간격(0.117초)으로 인접한 두 노트가 서로 다른 레인에 있을 때, 올바른 레인 키를 눌러도 판정이 빗나간다.

- 큐 A: lane 2, t = 1.000
- 큐 B: lane 0, t = 1.117
- lane 0 키를 t = 1.055에 누르면 B는 판정 창(±0.120초) 안에 있다.
- 수정 전: 가장 가까운 A(lane 2)가 선택되어 레인이 맞지 않고, 결과는 `EmptyGrace`다. B는 소비되지 않고 Pending으로 남아 Miss가 된다.
- 같은 키를 t = 1.100에 누르면 B가 가장 가까워 Perfect로 정상 판정된다.

## 원인

`PressInternal`은 판정 창 안에서 **레인과 무관하게 가장 가까운 큐**를 먼저 고른 뒤, 그 큐의 레인이 입력 레인과 같은지 확인했다. 인접 노트가 판정 창을 공유하는 3레인 채보에서는 다른 레인의 큐가 가장 가까울 수 있어, 같은 레인의 유효한 큐가 후보에서 빠졌다.

기존 검사 `RhythmRulesChecks`는 레인 없는 `Press(time)`만 확인했고, `Press(time, lane)` 경로는 검사하지 않아 이 문제가 드러나지 않았다.

## 수정

- `Assets/_Project/Scripts/Gameplay/Rhythm/RhythmJudgementSession.cs`: 후보 선택 루프에서 `lane >= 0`이면 거리 비교 전에 `cue.Lane != lane`인 큐를 건너뛴다. 이후 레인 일치를 다시 확인하던 조건은 불필요해져 제거했다. 레인 없는 `Press(time)` 동작은 바뀌지 않는다.
- `Assets/_Project/Tests/Manual/RhythmRulesChecks.cs`: `LaneTargeting()`을 추가했다. 위 재현 케이스에서 lane 0 입력이 큐 1을 Perfect로 소비하고, 큐 0은 Pending으로 남는지, lane 2 입력이 큐 0을 소비하는지 확인한다.

## 검증

- 헤드리스 빌드(Unity 번들 .NET SDK 8.0.318, 순수 리듬 소스 대상): 빌드 오류 0, 경고 0.
- `RhythmRulesChecks`: 288 → 291개 통과 (추가된 3개 포함). 후속 레인 결과 기능 추가 후 298개 통과.
- `RhythmFlowRulesChecks`: 306개 통과.
- 재현 케이스: 수정 전 `EmptyGrace` → 수정 후 `Perfect (cue 1)`.
- 미확인: Unity 에디터 콘솔 컴파일, Play Mode에서 실제 입력으로 곡 플레이, 기존 `Tests/Manual` 검사를 에디터에서 실행한 결과.

## 후속 변경 (같은 커밋)

- `RhythmJudgementResult`에 `Lane` 필드를 추가했다. Perfect/Good/Miss는 큐의 레인, 빈 탭(`EmptyGrace`/`EmptyPenalty`/`EmptyCooldown`)은 입력 레인을 담는다. 레인 없는 `Press(time)`은 -1이다.
- 검사 `ResultLanes`(판정 결과 레인), 빈 탭 입력 레인 검사를 `RhythmRulesChecks`에 추가했다.
- HUD(`RhythmGameplayHud`)는 아직 `Lane` 값을 사용하지 않는다.

## 남은 확인 사항

- Unity 에디터에서 컴파일과 콘솔 오류 없음을 확인해야 합니다.
- 실제 입력 기기에서 3레인 곡을 끝까지 플레이해 판정 체감을 확인해야 합니다.
- 채보의 레인 배치(`noteIndex % 3`)는 이번 수정 범위가 아니며 변경하지 않았습니다.
