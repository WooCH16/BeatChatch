# 동료 움직임 1단계 구현 계획

Spec: `docs/superpowers/specs/2026-12-01-companion-freedom-design.md`
Branch: `feature/starter-animals`. 커밋은 요청받을 때만.

1. 테스트 먼저 (`BeatCompanionMotionTests`): 짧은 이동에 무반응, 출발 지연, 걷는 주인공을 끊김 없이 추적,
   가장 느린 동물의 달리기 추적, 돌아오는 중 not settled, 방랑 범위, 물러남 타이밍, 옆걸음 한도, 타겟 유지
2. `BeatCompanionMotion` 구현, `BeatCompanion.ShiftEngage`, `BeatMonster.PreyIndex`
3. 컨트롤러 연결, `retreatStep`·`playerWalking` 제거, 사격 조건을 settled로 교체
4. EditMode 전체 → Play에서 걷기·좌우 이동·타겟 전환·명중 횟수·방어를 수치로 확인
5. 스모크 테스트 8, 12-1, 12-2, 23 갱신
