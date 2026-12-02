# 크레딧 / 출처 (Credits and Attribution)

이 문서는 박자 근접전(Beat Melee) 빌드에 포함된 제3자 에셋의 출처와 라이선스를 정리합니다.
아래 문구는 각 에셋 제공처가 준 크레딧 문구를 그대로 옮긴 것입니다. 수정하지 마세요.

모든 에셋은 CC0 1.0 Universal (퍼블릭 도메인 헌정)입니다. 라이선스 원문: `docs/LICENSES/CC0-1.0.txt`

---

## 1-0. 플레이어 모델 (궁수)

- 파일: `Assets/_Project/Art/Player/Archer/archer.glb`
- 출처: 사용자가 제공한 캐릭터 시트를 보고 Blender 5.3에서 스크립트로 직접 만든 모델(뼈대와 동작 6개 포함). 제3자 에셋이 아니며 CC0 라이선스 대상이 아닙니다.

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
- 사용: Bull = 황소, Deer = 사슴, Stag = 수사슴, Alpaca = 알파카, Horse = 말 (야생 몬스터이자 포획 뒤 동료). 팩의 나머지 동물(젖소, 당나귀, 여우, 늑대, 허스키, 시바견, 흰 말)은 쓰지 않는다.
- 라이선스: CC0-1.0

> LowPoly Models by @Quaternius. License: CC0 1.0 Universal (CC0 1.0) Public Domain Dedication, https://creativecommons.org/publicdomain/zero/1.0/

## 1-2. 몬스터 모델 (Blender 직접 제작)

- 파일: `Assets/_Project/Art/Animals/` 의 `wolf.glb`(방랑 늑대), `boar.glb`(가시 멧돼지), `deer.glb`(숲의 정령 사슴), `bear.glb`(철갑 곰), `rabbit.glb`(탐험가 토끼)
- 출처: 사용자가 Blender로 직접 만든 모델(뼈대와 동작 포함). 제3자 에셋이 아니며 CC0 라이선스 대상이 아닙니다. 원본 `.blend`와 제작 스크립트는 저장소 밖 `Documents\BeatChatch-art`에 있습니다(이슈 #10).
- 사용: 야생 몬스터이자 포획 뒤 동료. 동물마다 공격 동작이 달라 공용 컨트롤러의 근접 공격·사격은 `swing`, 내려치기는 `slam` 동작으로 덮어쓰고(wolf bite/bite, boar gore/gore, deer gore/stomp, bear swipe/slam, rabbit punch/punch), 타격 시점은 각 동작의 타격 프레임에 맞춘다(`BeatMonsterDef.SlamHitSec`).

## 1-2. 메인 화면 그림

- 파일: `Assets/_Project/Resources/UI/TitleScreen.jpg` (1376×768)
- 출처: 사용자가 Antigravity(Gemini)로 생성해 제공한 이미지 `beatchatch_titlescreen_3d_1795615005563.jpg`. 제3자 에셋이 아니며 CC0 라이선스 대상이 아닙니다.
- 사용: 메인 화면 배경. 그림 가운데의 빈 버튼 판 위에 코드가 "게임 시작" 글자를 그립니다.

## 2. 명중 이펙트 스프라이트

- `Assets/ThirdParty/Kenney/slash01.png`
- `Assets/ThirdParty/Kenney/spark01.png`

> "Slash 01" by Kenney (Kenney, https://kenney.nl/assets/particle-pack), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: credit added to the PNG text.

> "Spark 01" by Kenney (Kenney, https://kenney.nl/assets/particle-pack), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: credit added to the PNG text.

## 3-1. 전진 맵 소품·벽 (Kenney Nature Kit)

- 폴더: `Assets/ThirdParty/Kenney/NatureKit/`
- 제공: Patch (https://patch.gg)에서 받은 `web` 버전

> "Ground path straight" by Kenney (Kenney, https://kenney.nl/assets/nature-kit), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, scaled ×2.5 to real-world size (calibrated on the camp bed (0.75 units; about 1.9 m)).

> "Ground grass" by Kenney (Kenney, https://kenney.nl/assets/nature-kit), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, scaled ×2.5 to real-world size (calibrated on the camp bed (0.75 units; about 1.9 m)).

> "Tree default" by Kenney (Kenney, https://kenney.nl/assets/nature-kit), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, scaled ×2.5 to real-world size (calibrated on the camp bed (0.75 units; about 1.9 m)).

> "Tree cone" by Kenney (Kenney, https://kenney.nl/assets/nature-kit), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, scaled ×2.5 to real-world size (calibrated on the camp bed (0.75 units; about 1.9 m)).

> "Rock large a" by Kenney (Kenney, https://kenney.nl/assets/nature-kit), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, scaled ×2.5 to real-world size (calibrated on the camp bed (0.75 units; about 1.9 m)).

> "Grass large" by Kenney (Kenney, https://kenney.nl/assets/nature-kit), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, scaled ×2.5 to real-world size (calibrated on the camp bed (0.75 units; about 1.9 m)), duplicate faces removed.

> "Fence planks" by Kenney (Kenney, https://kenney.nl/assets/nature-kit), licensed CC0 1.0 Universal (https://creativecommons.org/publicdomain/zero/1.0/). Changed by Patch: re-packed GLB, pivot moved to the bottom centre, credit added to the file, scaled ×2.5 to real-world size (calibrated on the camp bed (0.75 units; about 1.9 m)).

---

## 4. 참고

- 이전에 쓰던 KayKit 바바리안·스켈레톤과 Patch 오우거는 Kenney 캐릭터로 교체되어 더 이상 쓰지 않습니다. 해당 파일은 프로젝트에서 삭제했습니다.
- 몬스터는 Kenney 캐릭터(해골·오우거)에서 Quaternius 동물로 다시 교체되었습니다.
- 코드와 설정은 저작권 표시 대상이 아닙니다.
