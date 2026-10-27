# BeatCatch original demo art

`DemoArtBuilder.cs` creates these resources specifically for this project. No external model, texture, asset-store package, icon pack, or scanned/reference artwork is included in this collection.

- **Explorer**: blue-coated explorer with navy cap, gold visor, backpack and rhythm badge.
- **Crimson / 크림슨**: rose-colored cat creature, pointed ears, cream chest and curled leaf-shaped tail.
- **Melo / 멜로**: amber drum-bird, cream drum belly, crest, beak and wings.
- **Mint / 민트**: mint sprout creature, two contrasting leaves, cream face and leaf arms.
- **Field**: faceted meadow trees, gold fruit, meadow accents, wood borders and stone obstacle material.
- **Battle**: dark stage, mint/gold equalizer decorations, stage rings.
- **Portraits**: rendered from the same species prefabs, so collection illustrations match their field appearance.
- **Icons**: original collection, settings, rhythm-note and capture-X symbols rasterized by code.

Generated geometry, material colors, icon shapes, characters and composition are project-original procedural content authored in the checked-in builder. They contain no third-party artwork requiring attribution. The project owner may use, modify and distribute these generated resources with the game. This provenance statement does not grant rights over Unity software or other project resources; font and audio provenance must be checked separately.

## Build and verification

Unity Editor menu: **BeatCatch → 6주차 → 그래픽 리소스 생성 및 적용** (`BeatCatch.EditorTools.DemoArtBuilder.Build()`). Stop Play Mode and save open scenes first. No automatic startup execution is installed.

The builder creates saved meshes/materials and three species prefabs inside this folder, renders PNG portraits, imports Sprite assets, assigns each existing Definition its matching prefab and portrait, and applies player/environment graphics through Editor APIs. Definition IDs, difficulty/pattern values, existing movement/collision components, motion callbacks and scene bindings remain intact. Environment decorations have no colliders. Existing template prefab is preserved.

Rerunning updates only the named generated art, generated detail children, specified scene renderer materials and existing Definition art fields. Save a source-control snapshot before intentionally editing generated art: rerunning replaces those generated values.

The menu's successful log is not proof of visual correctness. Verify C# compilation, Console, reference integrity, three species appearances/portraits, existing jump/Call/result animation, field traversal, camera framing and multiple resolutions in Play Mode after applying.
