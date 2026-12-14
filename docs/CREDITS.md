# 크레딧 / 출처 (Credits and Attribution)

이 문서는 박자 근접전(Beat Melee) 빌드에 포함된 제3자 에셋의 출처와 라이선스를 정리합니다.
아래 문구는 각 에셋 제공처가 준 크레딧 문구를 그대로 옮긴 것입니다. 수정하지 마세요.

제3자 에셋은 글꼴(3-2번, SIL Open Font License 1.1)을 빼고 모두 CC0 1.0 Universal (퍼블릭 도메인 헌정)입니다. 라이선스 원문: `docs/LICENSES/CC0-1.0.txt`

AI로 만든 모델과 그림(Gemini, Tripo, Claude Code)은 제3자 에셋이 아니며 CC0 대상도 아닙니다. 각 항목에 만든 방법을 적었습니다.

---

## 1-0. 플레이어 모델 (궁수)

- 파일: `Assets/_Project/Art/Player/Archer/archer.glb`
- 출처: 사용자가 Gemini(Nano Banana)로 생성한 캐릭터 시트를 보고 Claude Code가 Blender 5.3에서 스크립트로 만든 모델(뼈대와 동작 6개 포함). 제3자 에셋이 아니며 CC0 라이선스 대상이 아닙니다.

## 1-0b. 길잡이 NPC 모델 (빨간 머리 모험가)

- 파일: `Assets/_Project/Art/Player/RedHairedAdventurer/RedHairedAdventurer.fbx` (프리팹 `AdventurerVisual.prefab`, 길잡이 `Assets/_Project/Resources/Npc/Guide.prefab`)
- 출처: Tripo(3D 생성 AI)로 만든 메시에 Blender에서 뼈대와 동작(Idle, Walk)을 붙인 모델. 원본 `red-haired-adventurer-tripo-80k-rigged.blend`는 저장소 밖에 있습니다. 처음에는 주인공 모델로 썼다가 1-0의 궁수로 바꾸었고, 2026-12-03 야영지 길잡이 NPC의 모습으로 다시 썼습니다. 제3자 에셋이 아니며 CC0 라이선스 대상이 아닙니다. 이용 조건은 Tripo 이용 약관을 따릅니다.
- 같은 방식(Tripo)으로 만든 `Assets/_Project/Art/Monsters/`(멧돼지, 늑대, 사슴)와 `Assets/_Project/Art/Environment/OakTree/`는 저장소에 남아 있지만 씬과 프리팹 어디에서도 참조하지 않아 빌드에 들어가지 않습니다.

## 1. 캐릭터 모델 (Kenney Mini Characters)

- 폴더: `Assets/ThirdParty/Kenney/MiniCharacters/`
- 출처: Kenney Mini Characters (https://kenney.nl/assets/mini-characters)
- 제공: Patch (https://patch.gg)에서 받은 `web` 버전. SHA-256은 아래 파일 순서대로 `c1ecc125…7003`(maleA), `d0016b8e…a434`(maleC), `8ab6e125…a9f9`(femaleA), `76287de3…6c25`(femaleD), `228f2319…f0fd`(maleE), `50be8bbb…7a95`(femaleF)
- 사용: maleA는 공용 Animator 컨트롤러(`BeatCharacter.controller`)의 기준 클립으로만 씁니다(동물과 궁수는 자기 클립으로 덮어씁니다). 플레이어 몸은 1-0의 궁수입니다. 나머지(maleC, femaleD, femaleA, femaleF, maleE)는 예전 몬스터용으로 폴더에 남아 있지만 지금 빌드에서는 쓰지 않습니다.
- 라이선스: CC0-1.0

> "Character male a" by Kenney (Kenney, https://kenney.nl/assets/mini-characters), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, textures embedded, scaled ×2.4 to real-world size (calibrated on its wall (1 unit; about 2.4 m, which makes its characters about 1.8 m)), duplicate faces removed.

> "Character male c" by Kenney (Kenney, https://kenney.nl/assets/mini-characters), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, textures embedded, scaled ×2.4 to real-world size (calibrated on its wall (1 unit; about 2.4 m, which makes its characters about 1.8 m)).

> "Character female a" by Kenney (Kenney, https://kenney.nl/assets/mini-characters), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, textures embedded, scaled ×2.4 to real-world size (calibrated on its wall (1 unit; about 2.4 m, which makes its characters about 1.8 m)).

> "Character female d" by Kenney (Kenney, https://kenney.nl/assets/mini-characters), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, textures embedded, scaled ×2.4 to real-world size (calibrated on its wall (1 unit; about 2.4 m, which makes its characters about 1.8 m)).

> "Character male e" by Kenney (Kenney, https://kenney.nl/assets/mini-characters), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, textures embedded, scaled ×2.4 to real-world size (calibrated on its wall (1 unit; about 2.4 m, which makes its characters about 1.8 m)), duplicate faces removed.

> "Character female f" by Kenney (Kenney, https://kenney.nl/assets/mini-characters), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, textures embedded, scaled ×2.4 to real-world size (calibrated on its wall (1 unit; about 2.4 m, which makes its characters about 1.8 m)).

## 1-1. 몬스터 모델 (Quaternius Ultimate Animated Animals)

- 폴더: `Assets/ThirdParty/Ultimate Animated Animals - July 2021/` (저장소에는 `glTF/`와 `License.txt`만 들어 있고, Blends·FBX·OBJ와 미리보기 파일은 git에서 제외)
- 출처: Quaternius (https://quaternius.com), 사용자가 직접 내려받음
- 사용: 현재 빌드에서는 쓰지 않습니다(4번 참고). 이전 버전에서 Bull = 황소, Deer = 사슴, Stag = 수사슴, Alpaca = 알파카, Horse = 말로 야생 몬스터이자 포획 뒤 동료로 썼습니다.
- 라이선스: CC0-1.0

> LowPoly Models by @Quaternius. License: CC0 1.0 Universal (CC0 1.0) Public Domain Dedication, https://creativecommons.org/publicdomain/zero/1.0/

## 1-2. 몬스터 모델 (Gemini 시안, Claude Code가 Blender로 제작)

- 파일: `Assets/_Project/Art/Animals/` 의 `wolf.glb`(방랑 늑대), `boar.glb`(가시 멧돼지), `deer.glb`(숲의 정령 사슴), `bear.glb`(철갑 곰), `rabbit.glb`(탐험가 토끼)
- 출처: 사용자가 Gemini(Nano Banana)로 만든 시안 이미지를 바탕으로 Claude Code가 Blender로 만든 모델(뼈대와 동작 포함). 제3자 에셋이 아니며 CC0 라이선스 대상이 아닙니다. 원본 `.blend`와 제작 스크립트는 저장소 밖 `Documents\BeatChatch-art`에 있습니다(이슈 #10).
- 사용: 야생 몬스터이자 포획 뒤 동료. 동물마다 공격 동작이 달라 공용 컨트롤러의 근접 공격·사격은 `swing`, 내려치기는 `slam` 동작으로 덮어쓰고(wolf bite/bite, boar gore/gore, deer gore/stomp, bear swipe/slam, rabbit punch/punch), 타격 시점은 각 동작의 타격 프레임에 맞춘다(`BeatMonsterDef.SlamHitSec`).

## 1-2. 메인 화면 그림

- 파일: `Assets/_Project/Resources/UI/TitleScreen.jpg` (1376×768)
- 출처: 사용자가 Antigravity(Gemini)로 생성해 제공한 이미지 `beatchatch_titlescreen_3d_1795615005563.jpg`. 제3자 에셋이 아니며 CC0 라이선스 대상이 아닙니다.
- 사용: 메인 화면 배경. 그림 가운데의 빈 버튼 판 위에 코드가 "게임 시작" 글자를 그립니다.

## 1-3. 파티 창 그림

- 파일: `Assets/_Project/Resources/UI/PartyWindow/` (패널 3장, 파티 카드 2장, 보관함 칸 2장, 번호 배지, 미리보기 틀, 검·과녁 아이콘, 장식 별 — PNG 12장)
- 출처: 사용자가 Gemini(Nano Banana)로 생성한 이미지 `inventory.png`를 겹치는 층으로 잘라내고, 그림에 박혀 있던 글자와 장면 배경을 지워 만든 것. 제3자 에셋이 아니며 CC0 라이선스 대상이 아닙니다. 위쪽 탭 줄은 그림을 쓰지 않고 코드가 그립니다.
- 사용: Tab으로 여는 "보유 몬스터" 창(`BeatPartyWindow`). 글자·HP 바·몬스터 그림은 코드가 얹습니다.
- 몬스터 초상: `Assets/_Project/Resources/UI/Monsters/` 의 PNG 5장은 메뉴 `BeatCatch → Beat Melee → Bake Monster Icons`가 몬스터 모델(1-2)을 찍어 만든 것입니다.

## 2. 명중 이펙트 스프라이트

- `Assets/ThirdParty/Kenney/slash01.png`
- `Assets/ThirdParty/Kenney/spark01.png`

> "Slash 01" by Kenney (Kenney, https://kenney.nl/assets/particle-pack), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: credit added to the PNG text.

> "Spark 01" by Kenney (Kenney, https://kenney.nl/assets/particle-pack), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: credit added to the PNG text.

## 3-0. 섬 맵

- 파일: `Assets/_Project/Art/Map/map_final.glb`
- 출처: 사용자가 Gemini(Nano Banana)로 만든 시안 이미지를 바탕으로 Claude Code가 Blender에서 만든 맵(지형, 다리, 야영지, 숲, 포털). 제3자 에셋이 아니며 CC0 라이선스 대상이 아닙니다.
- 텍스처: 모두 Poly Haven (CC0 1.0, https://polyhaven.com/license)에서 받았습니다. 목록(이름·작가·페이지)은 맵 작업 폴더의 `map_build\textures\SOURCES.md`와 `map_build\final_pass\textures\SOURCES.md`를 따릅니다: Leafy Grass, Dirt Floor, Forest Ground 04, Rock Face 03, Cliff Side, Bark Brown 02, Old Stone Wall, Weathered Brown Planks, Dark Planks, Reed Roof 04, Forest Leaves 02.

## 3-1. 이전 길 맵 소품·벽 (Kenney Nature Kit, 현재 쓰지 않음)

- 폴더: `Assets/ThirdParty/Kenney/NatureKit/`
- 섬 맵으로 바뀐 뒤로 씬·프리팹·에셋 어디에서도 참조하지 않습니다(GUID 검사). 파일만 남아 있어 출처를 그대로 둡니다.
- 제공: Patch (https://patch.gg)에서 받은 `web` 버전

> "Ground path straight" by Kenney (Kenney, https://kenney.nl/assets/nature-kit), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, scaled ×2.5 to real-world size (calibrated on the camp bed (0.75 units; about 1.9 m)).

> "Ground grass" by Kenney (Kenney, https://kenney.nl/assets/nature-kit), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, scaled ×2.5 to real-world size (calibrated on the camp bed (0.75 units; about 1.9 m)).

> "Tree default" by Kenney (Kenney, https://kenney.nl/assets/nature-kit), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, scaled ×2.5 to real-world size (calibrated on the camp bed (0.75 units; about 1.9 m)).

> "Tree cone" by Kenney (Kenney, https://kenney.nl/assets/nature-kit), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, scaled ×2.5 to real-world size (calibrated on the camp bed (0.75 units; about 1.9 m)).

> "Rock large a" by Kenney (Kenney, https://kenney.nl/assets/nature-kit), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, scaled ×2.5 to real-world size (calibrated on the camp bed (0.75 units; about 1.9 m)).

> "Grass large" by Kenney (Kenney, https://kenney.nl/assets/nature-kit), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, scaled ×2.5 to real-world size (calibrated on the camp bed (0.75 units; about 1.9 m)), duplicate faces removed.

> "Fence planks" by Kenney (Kenney, https://kenney.nl/assets/nature-kit), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, scaled ×2.5 to real-world size (calibrated on the camp bed (0.75 units; about 1.9 m)).

## 3-2. 글꼴 (Noto Sans CJK KR)

- 파일: `Assets/_Project/Resources/Demo/NotoSansCJKkr-Regular.otf`
- 사용: 화면의 한글 글자
- 라이선스: SIL Open Font License 1.1. 원문과 고지는 같은 폴더의 `FONT-LICENSE.txt`, `FONT-NOTICE.txt`

---

## 4. 참고

- 이전에 쓰던 KayKit 바바리안·스켈레톤과 Patch 오우거는 Kenney 캐릭터로 교체되어 더 이상 쓰지 않습니다. 해당 파일은 프로젝트에서 삭제했습니다.
- 몬스터는 Kenney 캐릭터(해골·오우거)에서 Quaternius 동물로, 다시 Gemini 시안을 바탕으로 Claude Code가 Blender에서 만든 동물 5종(`Assets/_Project/Art/Animals/`: 토끼, 멧돼지, 사슴, 늑대, 곰)으로 교체되었습니다. `Assets/ThirdParty/Ultimate Animated Animals - July 2021/`는 더 이상 참조하지 않지만 파일은 남아 있습니다(CC0).
- 코드와 설정은 저작권 표시 대상이 아닙니다.
