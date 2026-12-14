# BeatChatch

박자에 맞춰 방향키 명령을 입력해 싸우고, 몬스터를 포획해 동료로 만드는 3D 액션 게임입니다.

![메인 화면 그림](Assets/_Project/Resources/UI/TitleScreen.jpg)

## 게임 흐름

1. 메인 화면에서 **게임 시작**을 누릅니다. 섬의 야영지에서 토끼 한 마리를 데리고 시작합니다.
2. 섬을 자유롭게 걸어 다니며 곳곳에 서 있는 야생 몬스터(토끼, 멧돼지, 숲의 정령 사슴, 늑대, 곰 5종)를 만납니다. 몬스터마다 맵에 정해 둔 자리에서 기다립니다. 시작하면 야영지의 길잡이가 "서로 다른 스피릿 5종을 모아 오라"는 퀘스트를 주고(우상단에 퀘스트 목록이 뜹니다), 5종을 모으면 길잡이에게 돌아가 F로 보고합니다. 그러면 카메라가 포털을 비추며 포털 안쪽이 파랗게 켜지고, 열린 포털의 3 m 안에 들어서면 클리어입니다.
3. 주인공은 사거리 안에서 자동으로 사격하고, 북소리에 맞춘 명령으로 동물을 움직입니다.
4. 몬스터 체력을 0으로 만들면 **그로기**가 됩니다. 이때 포획 볼을 던집니다.
5. 잡은 새 종은 동료가 되어 함께 싸우고, 도감에 기록됩니다.

게임을 새로 시작할 때마다 튜토리얼이 순서대로 안내합니다. Enter로 건너뛸 수 있습니다.

## 박자와 명령

- 120 BPM이며 한 마디는 8박입니다.
- 앞 4박은 북이 울리는 신호이고, 뒤 4박이 **입력 차례**입니다.
- 입력 차례의 첫 박부터 **한 박에 한 키씩** 누릅니다.
- 전투 중에는 화면 오른쪽 가운데의 박자 칸(4칸 두 줄)이 박마다 빛납니다. 위 줄(초록)은 내가 입력할 박, 아래 줄(빨강)은 적의 박입니다. 북소리와 함께 맞추도록 **소리를 켜고** 플레이하세요.

| 명령 | 입력 | 효과 |
|---|---|---|
| 근접 공격 | `← ↑ → ↓` | 동물이 몬스터에게 붙어 공격, 주인공은 계속 사격 |
| 원거리 공격 | `↑ ↑ → →` | 동물이 주인공 옆으로 돌아와 함께 사격 |
| 방어 | `→ → ↓ ↓` | 동물은 서 있던 자리에서 방어, 주인공은 사격을 멈춤 |

명령은 다음 명령을 입력할 때까지 유지됩니다. 주인공은 명령 없이도 9 m 안이면 4박마다 사격합니다.

- **정확 판정:** 박에서 ±80 ms 안에 누르면 정확, ±210 ms 안이면 보통입니다. 정확할수록 대미지가 커집니다.
- **콤보와 피버:** 마디마다 쉬지 않고 명령을 이어 가면 콤보가 쌓이고, 6이 되면 피버가 되어 대미지가 2배가 됩니다.

## 조작법

| 동작 | 키보드·마우스 | 게임패드 |
|---|---|---|
| 명령 입력 | 방향키 | 십자키 또는 ABXY 버튼(같은 방향) |
| 이동 / 달리기 | WASD / Shift | 왼쪽 스틱 / 스틱 누르기 |
| 카메라 | 마우스 | 오른쪽 스틱 |
| 사격 (몬스터 가까이에서 전투 시작) | 좌클릭 | RT |
| 포획 볼 던지기 | E | RB |
| 길잡이와 대화 · 보고 | F | 오른쪽 스틱 누르기 |
| 보유 몬스터 · 도감 창 | Tab (위쪽 탭으로 전환) | 없음 |
| 창 닫기 / 게임 종료 | ESC | Select |
| 일시 정지 | P | Start |
| 게임 시작 | Enter / Space | A |
| 메인 화면으로 (클리어·패배 화면에서) | Tab | 없음 |
| 튜토리얼 건너뛰기 | Enter | LB |

## 실행 방법

필요한 것: **Unity 6000.6.0f1**, **Git**, **Git LFS**

```bash
git lfs install
git clone https://github.com/WooCH16/BeatChatch.git
```

1. Unity Hub에서 `BeatChatch` 폴더를 엽니다.
2. `Assets/_Project/Scenes/Field/FieldScene.unity`를 엽니다.
3. Play를 누릅니다.

이미지·모델 등은 Git LFS로 저장되므로, Git LFS 없이 받으면 파일이 제대로 열리지 않습니다.

주요 패키지: URP 17.6.0, Input System 1.20.0, Test Framework 1.8.0

## 개발

| 경로 | 내용 |
|---|---|
| `Assets/_Project/Scripts/Beat/` | 전투, 박자, 포획, 튜토리얼, HUD |
| `Assets/_Project/Data/` | 게임 설정(`BeatGameConfig`)과 몬스터 데이터 |
| `Assets/_Project/Input/` | 입력 액션 맵 |
| `Assets/_Project/Editor/` | 씬을 만드는 에디터 메뉴 |
| `Assets/_Project/Tests/Editor/` | EditMode 테스트 |
| `docs/` | 설계 문서, 스모크 테스트, 크레딧 |

- **테스트:** Window → General → Test Runner → EditMode
- **직접 확인:** [스모크 테스트 시나리오](docs/smoke-test-beat-melee.md)
- **섬 맵 다시 만들기:** 맵 파일(`Assets/_Project/Art/Map/map_final.glb`)을 바꿨다면 메뉴 BeatCatch → Beat Melee → Build Island. 걸을 수 있는 칸 격자는 Play를 시작할 때 코드가 굽습니다(약 0.1초).
- **콜라이더 다시 설정:** 캐릭터를 직접 바꿨다면 메뉴 BeatCatch → Beat Melee → Set Up Colliders
- **로직 확인용 평지:** 이동·조우·포획·포털 확인은 메뉴 BeatCatch → Beat Melee → Build Test Field가 만드는 평지 장면(`BeatTestField`)에서 합니다.

## 크레딧

- 플레이어(궁수): 캐릭터 시트를 바탕으로 Blender에서 직접 제작
- 섬 맵(`Assets/_Project/Art/Map/map_final.glb`): Blender에서 직접 제작, 텍스처는 [Poly Haven](https://polyhaven.com) (CC0)
- 이펙트: [Kenney](https://kenney.nl) (CC0)
- 몬스터·동료 5종(토끼, 멧돼지, 숲의 정령 사슴, 늑대, 곰): Blender에서 직접 제작 (`Assets/_Project/Art/Animals/`)
- 메인 화면 그림: Antigravity(Gemini)로 생성
- 글꼴: Noto Sans CJK KR ([고지](Assets/_Project/Resources/Demo/FONT-NOTICE.txt), [라이선스](Assets/_Project/Resources/Demo/FONT-LICENSE.txt))

자세한 출처는 [docs/CREDITS.md](docs/CREDITS.md)에 있습니다.
