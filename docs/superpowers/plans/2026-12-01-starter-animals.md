# 기본 동물과 자동 사격 구현 계획

Spec: `docs/superpowers/specs/2026-12-01-starter-animals-design.md`
Branch: `feature/starter-animals`. 커밋은 요청받을 때만.

1. `BeatLogic`에 순수 규칙 추가 (테스트 `BeatStarterAnimalsTests` 먼저):
   `SwingDue`, `PlayerShoots`, `StanceFor`, `CompanionsAttack`, `CompanionCanShoot`, `ClampPush`
2. 튜토리얼 문구 (테스트 먼저)
3. 컨트롤러 연결: Commands(자동 사격), Party(대형·방어·시작 동물), Movement(밀림), Flow(초기화)
4. EditMode 전체 → Play에서 근접·원거리·방어를 수치로 확인
5. README, 스모크 테스트, 설계 문서 갱신
