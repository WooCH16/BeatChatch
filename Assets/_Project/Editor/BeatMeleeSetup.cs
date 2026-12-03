using System.Linq;
using BeatCatch.Beat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BeatCatch.EditorTools
{
    // One-shot, re-runnable setup for the beat melee port (menu: BeatCatch/Beat Melee/Build All).
    // Builds: Sprite import for the two Kenney sprites, Animator controllers from the GLB clips,
    // monster definition assets, and a BeatMelee root in FieldScene that holds the characters,
    // effects and the controller, and removes the old Field map (the island comes from Build Island).
    public static class BeatMeleeSetup
    {
        // The player: the archer (built in Blender from the user's character sheet), with its own override of the shared
        // character controller. The ball throw plays the Attack state; Slam and Charge are never used by the player.
        private const string ArcherGlb = "Assets/_Project/Art/Player/Archer/archer.glb";
        private const string ArcherCtrl = "Assets/_Project/Animations/Controllers/Archer.overrideController";
        private static readonly (string from, string to)[] ArcherClipMap =
        {
            ("idle", "idle"),
            ("walk", "walk"),
            (PlayerAttackClip, "throw"),
            ("holding-right-shoot", "shoot"),
            (MonsterSlamClip, "idle"),
            (CircleBaseClip, "idle"),
            (ChargeClip, "idle"),
            ("fall", "hit"),
            ("die", "die"),
        };

        // Kenney Mini Characters: the shared Animator controller is built from maleA's clips (the animals and the archer
        // override them), so the file stays although the player no longer uses its body.
        private const string KenneyChars = "Assets/ThirdParty/Kenney/MiniCharacters/";
        private const string PlayerGlb = KenneyChars + "maleA.glb";
        private const string PlayerAttackClip = "attack-melee-right";
        private const string MonsterSlamClip = "attack-melee-left";   // the Slam state: a monster's fan attack
        private const string CircleBaseClip = "attack-kick-right";    // the Circle state: a monster's wide circle attack

        // The animals (wild monsters and, once captured, companions) are made in Blender (BeatChatch-art): one GLB each,
        // with its own clips and attacks. Each gets an Animator override of the shared character controller (same states
        // and parameters, its own clips).
        private const string AnimalCtrlFolder = "Assets/_Project/Animations/Controllers/Animals";
        private const string BlenderFolder = "Assets/_Project/Art/Animals/";

        // The clips of one animal model, by the role they play. A captured animal swings with `Melee` and shoots with
        // `Shot`; the wild monster's fan attack plays `Fan` and its wide circle attack `Circle` (null when it has none),
        // each landing its blow `FanBlow` / `CircleBlow` seconds into the clip. A charge uses `Run` (the models have no
        // charge clip).
        private readonly struct AnimalModel
        {
            public readonly string Path, Idle, Walk, Run, Hit, Die, Melee, Shot, Fan, Circle;
            public readonly float FanBlow, CircleBlow, ShotRelease;

            public AnimalModel(string path, string idle, string walk, string run, string hit, string die, string melee, string shot,
                float shotRelease, string fan, float fanBlow, string circle, float circleBlow)
            {
                Path = path; Idle = idle; Walk = walk; Run = run; Hit = hit; Die = die; Melee = melee; Shot = shot;
                ShotRelease = shotRelease; Fan = fan; FanBlow = fanBlow; Circle = circle; CircleBlow = circleBlow;
            }

            // The release and blow frames are the ones the Blender scripts write on each clip (release_frame / hit_frame,
            // 30 fps). Only the wolf's howl has none: its blow is a time (1.50 s, the head's highest point). The deer's stomp
            // also strikes a second time at frame 30, which the game does not use.
            public static AnimalModel Blender(string file, string melee, string shot, float shotReleaseFrame, string fan, float fanBlowFrame,
                string circle, float circleBlowSec) =>
                new(BlenderFolder + file + ".glb", "idle", "walk", "run", "hit", "die", melee, shot, shotReleaseFrame / 30f, fan,
                    fanBlowFrame / 30f, circle, circleBlowSec);
        }

        private static AnimalModel ModelOf(string animal) => animal switch
        {
            "Wolf" => AnimalModel.Blender("wolf", "bite", "howl_blast", 15, "bite", 13, "howl", 1.50f),
            "Boar" => AnimalModel.Blender("boar", "gore", "dirt_fling", 17, "gore", 14, null, 0f),
            "SpiritDeer" => AnimalModel.Blender("deer", "gore", "antler_bolt", 16, null, 0, "stomp", 16 / 30f),
            "Bear" => AnimalModel.Blender("bear", "swipe", "boulder_throw", 32, "swipe", 17, "slam", 27 / 30f),
            "Rabbit" => AnimalModel.Blender("rabbit", "stomp", "throw", 10, "stomp", 15, null, 0f),
            _ => throw new System.ArgumentException("No Blender model for " + animal, nameof(animal)),
        };

        // Shared-controller clip -> animal clip. A state the animal never plays (an animal without a fan attack has no use
        // for the Slam state) still needs a clip, so it borrows another of its attacks.
        private static (string from, string to)[] AnimalClips(AnimalModel m) => new[]
        {
            ("idle", m.Idle),
            ("walk", m.Walk),
            (PlayerAttackClip, m.Melee),
            ("holding-right-shoot", m.Shot),
            (MonsterSlamClip, m.Fan ?? m.Circle),
            (CircleBaseClip, m.Circle ?? m.Fan),
            (ChargeClip, m.Run),
            ("fall", m.Hit),
            ("die", m.Die),
        };
        // The shared controller's Charge state (a charging monster); Kenney's sprint fills it for the base controller.
        private const string ChargeClip = "sprint";
        private const string SlashPng = "Assets/ThirdParty/Kenney/slash01.png";
        private const string SparkPng = "Assets/ThirdParty/Kenney/spark01.png";
        private const string FieldScene = "Assets/_Project/Scenes/Field/FieldScene.unity";
        private const string ConfigAsset = "Assets/_Project/Data/Definitions/BeatGameConfig.asset";
        private const string CharCtrl = "Assets/_Project/Animations/Controllers/BeatCharacter.controller";
        private const string MonsterDefFolder = "Assets/_Project/Data/Definitions/Monsters";
        // The battle root sits at the world origin: the island's spawn points are world positions.
        private static readonly Vector3 ArenaPosition = Vector3.zero;

        [MenuItem("BeatCatch/Beat Melee/Build All")]
        public static void BuildAll()
        {
            ImportSprites();
            SetGlbAnimationMethod(PlayerGlb);
            BuildControllers();
            PlaceInFieldScene();
            Debug.Log("BeatMeleeSetup: done.");
        }

        private static void ImportSprites()
        {
            foreach (var path in new[] { SlashPng, SparkPng })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                if (imp == null) { Debug.LogError($"Missing texture {path}"); continue; }
                imp.textureType = TextureImporterType.Sprite;
                imp.spritePixelsPerUnit = 100;
                imp.filterMode = FilterMode.Bilinear;
                imp.sRGBTexture = true;
                imp.SaveAndReimport();
            }
        }

        // glTFast defaults clips to Legacy; Animator controllers need Mecanim (generic) clips.
        private static void SetGlbAnimationMethod(string path)
        {
            var importer = AssetImporter.GetAtPath(path);
            if (importer == null) { Debug.LogError($"Missing GLB {path}"); return; }
            var so = new SerializedObject(importer);
            var method = so.FindProperty("importSettings.animationMethod");
            if (method == null) throw new System.Exception("glTFast importSettings.animationMethod not found");
            int mecanim = System.Array.FindIndex(method.enumDisplayNames, n => n == "Mecanim");
            if (mecanim < 0) throw new System.Exception("Mecanim option missing: " + string.Join(",", method.enumDisplayNames));
            if (method.enumValueIndex == mecanim) return;
            method.enumValueIndex = mecanim;
            so.ApplyModifiedProperties();
            importer.SaveAndReimport();
        }

        private static void BuildControllers()
        {
            // The monster plays Slam shortly before its hit beat (BeatMonster.SlamLeadSec), at normal speed.
            // Kenney has no hit-reaction clip: "fall" is the short stagger.
            BuildController(CharCtrl, PlayerGlb, new[]
            {
                new Motion("Idle", "idle", loop: true, moving: false),
                new Motion("Walk", "walk", loop: true, moving: true),
                new Motion("Attack", PlayerAttackClip, trigger: "Attack"),
                new Motion("Slam", MonsterSlamClip, trigger: "Slam"),
                new Motion("Circle", CircleBaseClip, trigger: "Circle"),
                new Motion("Charge", ChargeClip, trigger: "Charge"),
                new Motion("Shoot", "holding-right-shoot", trigger: "Shoot"),
                new Motion("Hit", "fall", trigger: "Hit"),
                new Motion("Death", "die", trigger: "Death", hold: true),
            });
        }

        private readonly struct Motion
        {
            public Motion(string state, string clip, bool loop = false, bool moving = false, string trigger = null, bool hold = false)
            {
                State = state; Clip = clip; Loop = loop; Moving = moving; Trigger = trigger; Hold = hold;
            }
            public string State { get; }
            public string Clip { get; }
            public bool Loop { get; }
            public bool Moving { get; }
            public string Trigger { get; }
            public bool Hold { get; }
        }

        private static void BuildController(string ctrlPath, string glbPath, Motion[] motions)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(glbPath).OfType<AnimationClip>().ToArray();
            AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Moving", AnimatorControllerParameterType.Bool);
            // Walk speed x WalkDir: -1 plays the walk clip backwards for the push-back, >1 is the run.
            ctrl.AddParameter(new AnimatorControllerParameter { name = "WalkDir", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            foreach (var m in motions)
                if (m.Trigger != null && !ctrl.parameters.Any(p => p.name == m.Trigger))
                    ctrl.AddParameter(m.Trigger, AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            var states = new System.Collections.Generic.Dictionary<string, AnimatorState>();
            foreach (var m in motions)
            {
                var clip = clips.FirstOrDefault(c => c.name == m.Clip);
                if (clip == null) throw new System.Exception($"Clip '{m.Clip}' not found in {glbPath}");
                var st = sm.AddState(m.State);
                st.motion = clip;
                st.writeDefaultValues = true;
                states[m.State] = st;
            }
            sm.defaultState = states["Idle"];
            states["Walk"].speedParameter = "WalkDir";
            states["Walk"].speedParameterActive = true;

            // Locomotion by bool
            var idle = states["Idle"];
            var walk = states["Walk"];
            var toWalk = idle.AddTransition(walk);
            toWalk.hasExitTime = false; toWalk.duration = 0.15f;
            toWalk.AddCondition(AnimatorConditionMode.If, 0, "Moving");
            var toIdle = walk.AddTransition(idle);
            toIdle.hasExitTime = false; toIdle.duration = 0.15f;
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "Moving");

            // One-shots: Any State -> state on trigger, then back to Idle when done (or hold for death).
            foreach (var m in motions)
            {
                if (m.Trigger == null) continue;
                var st = states[m.State];
                var any = sm.AddAnyStateTransition(st);
                any.hasExitTime = false; any.duration = 0.1f; any.canTransitionToSelf = false;
                any.AddCondition(AnimatorConditionMode.If, 0, m.Trigger);
                if (!m.Hold)
                {
                    var back = st.AddTransition(idle);
                    back.hasExitTime = true; back.exitTime = 0.95f; back.duration = 0.1f;
                }
            }

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
        }

        private struct MonsterAsset
        {
            public string glb;    // model file (an animal glTF for the wild monsters)
            public string ctrl;
            public BeatMonsterDef def;
        }

        // Dex entries and per-monster stats. Assets are created once and then updated in place.
        private static MonsterAsset[] BuildMonsterDefs()
        {
            if (!AssetDatabase.IsValidFolder(MonsterDefFolder))
                AssetDatabase.CreateFolder("Assets/_Project/Data/Definitions", "Monsters");
            // `len` is the body length in metres the animal is scaled to (they are long, so length, not height, decides
            // how close the player can stand); the body radius follows from it.
            var rows = new[]
            {
                // All made in Blender. The roster order is the order of their HP: a weaker animal comes before a stronger one.
                new { animal = "Rabbit", file = "", id = "rabbit", name = "탐험가 토끼", len = 1.3f,
                    attacks = new[] { BeatMonster.AttackKind.Fan },
                    desc = "고글을 쓰고 배낭을 멘 토끼. 작아도 주먹 한 방이 매섭다.",
                    habitat = "캠프 가까운 풀밭",
                    traits = "몸집이 가장 작고 재빠르다\n부채꼴 주먹 공격만 한다",
                    hp = 30, reach = 4.4f, fan = 6.2f, chp = 60, creach = 2.2f, cswing = 2, cdmg = 5, crr = 9f, crd = 3 },
                new { animal = "Boar", file = "", id = "boar", name = "가시 멧돼지", len = 3.4f,
                    attacks = new[] { BeatMonster.AttackKind.Fan, BeatMonster.AttackKind.Charge },
                    desc = "등에 가시가 돋고 머리에 투구를 쓴 멧돼지. 엄니를 낮추고 곧장 들이받는다.",
                    habitat = "가시덤불이 우거진 골짜기",
                    traits = "부채꼴로 들이받고, 이어서 일자로 돌진한다\n돌진이 빨라서 방어하거나 옆으로 피해야 한다",
                    hp = 50, reach = 6f, fan = 8f, chp = 90, creach = 2.8f, cswing = 3, cdmg = 5, crr = 7f, crd = 3 },
                new { animal = "SpiritDeer", file = "", id = "spiritdeer", name = "숲의 정령 사슴", len = 2.6f,
                    attacks = new[] { BeatMonster.AttackKind.Circle, BeatMonster.AttackKind.Charge },
                    desc = "수정이 박힌 가지뿔과 덩굴 목걸이를 가진 정령 사슴. 땅을 구르면 숲이 함께 흔들린다.",
                    habitat = "이끼 낀 고목의 숲",
                    traits = "땅을 구르며 주변을 넓게 흔들고, 이어서 일자로 돌진한다\n동료가 되면 멀리서도 공격한다",
                    hp = 80, reach = 5.8f, fan = 10.5f, chp = 80, creach = 3.6f, cswing = 4, cdmg = 5, crr = 10f, crd = 4 },
                new { animal = "Wolf", file = "", id = "wolf", name = "방랑 늑대", len = 3.6f,
                    attacks = new[] { BeatMonster.AttackKind.Fan, BeatMonster.AttackKind.Charge, BeatMonster.AttackKind.Circle },
                    desc = "가죽 갑옷과 안장 가방을 두른 푸른 늑대. 등의 가시를 곤두세우고 매섭게 물어뜯는다.",
                    habitat = "달빛이 비치는 숲길",
                    traits = "부채꼴로 물어뜯고, 돌진한 뒤, 울부짖어 주변을 넓게 휩쓴다\n동료가 되면 자주 공격한다",
                    hp = 120, reach = 6.2f, fan = 8.4f, chp = 80, creach = 3f, cswing = 3, cdmg = 5, crr = 8f, crd = 3 },
                new { animal = "Bear", file = "", id = "bear", name = "철갑 곰", len = 2.6f,
                    attacks = new[] { BeatMonster.AttackKind.Fan, BeatMonster.AttackKind.Circle },
                    desc = "어깨와 가슴에 철갑을 두른 곰. 두 앞발을 높이 들어 내리찍는다.",
                    habitat = "폐허가 된 산길",
                    traits = "부채꼴로 후려치고, 이어서 내리찍어 주변을 넓게 덮친다\n내리찍기가 느려서 타이밍이 잘 보인다\n동료가 되면 체력이 가장 든든하다",
                    hp = 180, reach = 7.4f, fan = 8.8f, chp = 120, creach = 3.2f, cswing = 4, cdmg = 5, crr = 7f, crd = 3 },
            };
            var result = new MonsterAsset[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i];
                var model = ModelOf(r.animal);
                string gltf = model.Path;
                SetGlbAnimationMethod(gltf);
                string ctrlPath = BuildAnimalOverride(r.animal, gltf, model);
                // The def asset keeps its GUID (scene and save data point at it); an old skeleton file is renamed.
                string path = $"{MonsterDefFolder}/{r.animal}.asset";
                string oldPath = $"{MonsterDefFolder}/{r.file}.asset";
                if (AssetDatabase.LoadAssetAtPath<BeatMonsterDef>(path) == null && AssetDatabase.LoadAssetAtPath<BeatMonsterDef>(oldPath) != null)
                {
                    string err = AssetDatabase.RenameAsset(oldPath, r.animal);
                    if (!string.IsNullOrEmpty(err)) throw new System.Exception(err);
                }
                var def = AssetDatabase.LoadAssetAtPath<BeatMonsterDef>(path);
                if (def == null)
                {
                    def = ScriptableObject.CreateInstance<BeatMonsterDef>();
                    AssetDatabase.CreateAsset(def, path);
                }
                // Scale so the body is `len` long; the body radius is a little under half of it.
                Bounds b = PrefabBounds(gltf);
                float scale = r.len / Mathf.Max(b.size.x, b.size.z);
                float body = Mathf.Min(r.len * 0.45f, 2.4f);
                var so = new SerializedObject(def);
                so.FindProperty("id").stringValue = r.id;
                so.FindProperty("displayName").stringValue = r.name;
                so.FindProperty("description").stringValue = r.desc;
                so.FindProperty("habitat").stringValue = r.habitat;
                so.FindProperty("traits").stringValue = r.traits;
                so.FindProperty("maxHp").intValue = r.hp;
                so.FindProperty("scale").floatValue = scale;
                so.FindProperty("reachM").floatValue = r.reach;
                so.FindProperty("fanRangeM").floatValue = r.fan;
                so.FindProperty("bodyRadiusM").floatValue = body;
                var attacks = so.FindProperty("attacks");
                attacks.arraySize = r.attacks.Length;
                for (int a = 0; a < r.attacks.Length; a++) attacks.GetArrayElementAtIndex(a).enumValueIndex = (int)r.attacks[a];
                so.FindProperty("fanClip").stringValue = model.Fan ?? "";
                so.FindProperty("fanHitSec").floatValue = model.Fan != null ? model.FanBlow : BeatMonster.SlamLeadSec;
                so.FindProperty("circleClip").stringValue = model.Circle ?? "";
                so.FindProperty("circleHitSec").floatValue = model.Circle != null ? model.CircleBlow : BeatMonster.SlamLeadSec;
                so.FindProperty("companionHp").intValue = r.chp;
                so.FindProperty("companionReachM").floatValue = r.creach;
                so.FindProperty("companionSwingBeats").intValue = r.cswing;
                so.FindProperty("companionDamage").intValue = r.cdmg;
                so.FindProperty("companionRangedReachM").floatValue = r.crr;
                so.FindProperty("companionRangedDamage").intValue = r.crd;
                so.FindProperty("companionShotHitSec").floatValue = model.ShotRelease;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(def);
                result[i] = new MonsterAsset { glb = gltf, ctrl = ctrlPath, def = def };
                Debug.Log($"BeatMeleeSetup: {r.animal} -> {def.name} scale {scale:0.00} body {body:0.0} m (model {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m).");
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        private static string BuildAnimalOverride(string animal, string gltf, AnimalModel model)
        {
            if (!AssetDatabase.IsValidFolder(AnimalCtrlFolder))
                AssetDatabase.CreateFolder("Assets/_Project/Animations/Controllers", "Animals");
            return BuildOverride($"{AnimalCtrlFolder}/{animal}.overrideController", gltf, AnimalClips(model));
        }

        // An override of the shared character controller with a model's own clips (states, triggers and WalkDir stay shared).
        private static string BuildOverride(string path, string gltf, (string from, string to)[] clipMap)
        {
            var baseCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CharCtrl);
            var clips = AssetDatabase.LoadAllAssetsAtPath(gltf).OfType<AnimationClip>().ToDictionary(c => c.name);
            var ovr = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (ovr == null)
            {
                ovr = new AnimatorOverrideController(baseCtrl);
                AssetDatabase.CreateAsset(ovr, path);
            }
            ovr.runtimeAnimatorController = baseCtrl;
            var pairs = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<AnimationClip, AnimationClip>>();
            ovr.GetOverrides(pairs);
            for (int i = 0; i < pairs.Count; i++)
            {
                var (_, to) = clipMap.FirstOrDefault(m => m.from == pairs[i].Key.name);
                if (to == null) throw new System.Exception($"No clip mapped for '{pairs[i].Key.name}' in {path}");
                if (!clips.TryGetValue(to, out var clip)) throw new System.Exception($"Clip '{to}' not found in {gltf}");
                pairs[i] = new System.Collections.Generic.KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, clip);
            }
            ovr.ApplyOverrides(pairs);
            EditorUtility.SetDirty(ovr);
            AssetDatabase.SaveAssets();
            return path;
        }

        // Adds the Charge and Circle states (a trigger each, back to Idle when done) to the existing shared controller,
        // keeping everything else in it (Build All makes it from scratch with the states already in).
        private static void EnsureChargeState() => EnsureOneShotState("Charge", ChargeClip);
        private static void EnsureCircleState() => EnsureOneShotState("Circle", CircleBaseClip);

        private static void EnsureOneShotState(string stateName, string clipName)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharCtrl);
            var sm = ctrl.layers[0].stateMachine;
            if (sm.states.Any(st => st.state.name == stateName)) return;
            var clip = AssetDatabase.LoadAllAssetsAtPath(PlayerGlb).OfType<AnimationClip>().First(c => c.name == clipName);
            if (!ctrl.parameters.Any(pr => pr.name == stateName)) ctrl.AddParameter(stateName, AnimatorControllerParameterType.Trigger);
            var state = sm.AddState(stateName);
            state.motion = clip;
            state.writeDefaultValues = true;
            var any = sm.AddAnyStateTransition(state);
            any.hasExitTime = false; any.duration = 0.1f; any.canTransitionToSelf = false;
            any.AddCondition(AnimatorConditionMode.If, 0, stateName);
            var idle = sm.states.First(st => st.state.name == "Idle").state;
            var back = state.AddTransition(idle);
            back.hasExitTime = true; back.exitTime = 0.95f; back.duration = 0.1f;
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
        }

        private static Bounds PrefabBounds(string path)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            try { return RendererBounds(go); }
            finally { Object.DestroyImmediate(go); }
        }

        // Swaps only the wild monsters in the scene (bodies, defs, Animator overrides); the player, island, controller
        // settings and the shared character controller stay as they are.
        // The tutorial is shown once per machine (PlayerPrefs); this brings it back for the next Play.
        [MenuItem("BeatCatch/Beat Melee/Show Tutorial Again")]
        public static void ResetTutorial()
        {
            PlayerPrefs.DeleteKey(BeatBattleController.TutorialSeenKey);
            PlayerPrefs.Save();
            Debug.Log("Tutorial will show on the next fight.");
        }

        [MenuItem("BeatCatch/Beat Melee/Rebuild Monsters")]
        public static void RebuildMonsters()
        {
            var scene = EditorSceneManager.OpenScene(FieldScene, OpenSceneMode.Single);
            var ctrl = Object.FindAnyObjectByType<BeatBattleController>();
            if (ctrl == null) throw new System.Exception("No BeatBattleController in " + FieldScene);
            var so = new SerializedObject(ctrl);
            var roster = so.FindProperty("roster");
            for (int i = 0; i < roster.arraySize; i++)
            {
                var old = roster.GetArrayElementAtIndex(i).FindPropertyRelative("body").objectReferenceValue as Component;
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            EnsureChargeState();
            EnsureCircleState();
            BuildOverride(ArcherCtrl, ArcherGlb, ArcherClipMap);   // picks up the new Circle state
            var defs = BuildMonsterDefs();
            roster.arraySize = defs.Length;
            for (int i = 0; i < defs.Length; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(defs[i].glb), ctrl.transform);
                go.name = "Monster_" + defs[i].def.Id;
                go.transform.localPosition = new Vector3(18f, 0f, 0f);
                EnsureAnimator(go, defs[i].ctrl);
                var e = roster.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("def").objectReferenceValue = defs[i].def;
                e.FindPropertyRelative("body").objectReferenceValue = go.AddComponent<BeatCharacter>();
                e.FindPropertyRelative("ai").objectReferenceValue = go.AddComponent<BeatMonster>();
            }
            // The run starts with the rabbit as its one companion (the tutorial needs an animal to command) and ends once
            // every animal has been captured.
            var starters = so.FindProperty("starterIds");
            starters.arraySize = 1;
            starters.GetArrayElementAtIndex(0).stringValue = "rabbit";
            so.FindProperty("monstersBeforeFinish").intValue = defs.Length;
            so.FindProperty("companionScale").floatValue = 0.6f;   // a captured animal is drawn at 60% of its wild size
            so.ApplyModifiedPropertiesWithoutUndo();
            ApplyColliders(ctrl);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"BeatMeleeSetup: {defs.Length} monsters rebuilt.");
        }

        // The player's body under the battle root: the archer GLB, its Animator and BeatCharacter.
        private static BeatCharacter CreatePlayer(Transform root)
        {
            SetGlbAnimationMethod(ArcherGlb);
            BuildOverride(ArcherCtrl, ArcherGlb, ArcherClipMap);
            var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ArcherGlb), root);
            player.name = "BeatPlayer";
            player.transform.localPosition = Vector3.zero;
            EnsureAnimator(player, ArcherCtrl);
            return player.AddComponent<BeatCharacter>();
        }

        // Swaps only the player's body in the scene; monsters, island and controller settings stay as they are.
        [MenuItem("BeatCatch/Beat Melee/Replace Player")]
        public static void ReplacePlayer()
        {
            var scene = EditorSceneManager.OpenScene(FieldScene, OpenSceneMode.Single);
            var ctrl = Object.FindAnyObjectByType<BeatBattleController>();
            if (ctrl == null) throw new System.Exception("No BeatBattleController in " + FieldScene);
            var so = new SerializedObject(ctrl);
            var playerBody = so.FindProperty("playerBody");
            var old = playerBody.objectReferenceValue as BeatCharacter;
            int order = old != null ? old.transform.GetSiblingIndex() : 0;
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var body = CreatePlayer(ctrl.transform);
            body.transform.SetSiblingIndex(order);
            playerBody.objectReferenceValue = body;
            so.ApplyModifiedPropertiesWithoutUndo();
            ApplyColliders(ctrl);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("BeatMeleeSetup: player replaced.");
        }

        private static void PlaceInFieldScene()
        {
            var scene = EditorSceneManager.OpenScene(FieldScene, OpenSceneMode.Single);
            var old = GameObject.Find("BeatMelee");
            if (old != null) Object.DestroyImmediate(old);

            // Uses the existing Field map as-is; only the battle characters and controller are added.
            var root = new GameObject("BeatMelee");
            root.transform.position = ArenaPosition;

            var pBody = CreatePlayer(root.transform);

            // One GameObject per monster; the controller activates only the chosen one.
            var defs = BuildMonsterDefs();
            var slots = new BeatBattleController.MonsterSlot[defs.Length];
            for (int i = 0; i < defs.Length; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(defs[i].glb), root.transform);
                go.name = "Monster_" + defs[i].def.Id;
                go.transform.localPosition = new Vector3(18f, 0f, 0f);
                EnsureAnimator(go, defs[i].ctrl);
                var body = go.AddComponent<BeatCharacter>();
                var ai = go.AddComponent<BeatMonster>();
                slots[i] = new BeatBattleController.MonsterSlot(defs[i].def, body, ai);
            }

            // The old Field map, its idle field monsters and the field avatar are gone from the battle scene.
            // The Player avatar is only deactivated (the field camera rig still references it).
            foreach (var n in new[] { "Field", "FieldMonsters" })
            {
                var g = GameObject.Find(n);
                if (g != null) Object.DestroyImmediate(g);
            }
            var avatar = GameObject.Find("Player");
            if (avatar != null) avatar.SetActive(false);

            var fxGo = new GameObject("Effects");
            fxGo.transform.SetParent(root.transform, false);
            var fx = fxGo.AddComponent<BeatEffects>();
            fx.SetSprites(AssetDatabase.LoadAssetAtPath<Sprite>(SlashPng), AssetDatabase.LoadAssetAtPath<Sprite>(SparkPng));

            var metroGo = new GameObject("Metronome");
            metroGo.transform.SetParent(root.transform, false);
            var src = metroGo.AddComponent<AudioSource>();
            src.spatialBlend = 0f;
            var metro = metroGo.AddComponent<BeatMetronome>();

            var ctrl = root.AddComponent<BeatBattleController>();
            var mainCam = GameObject.FindWithTag("MainCamera").GetComponent<Camera>();
            ctrl.SetReferences(
                AssetDatabase.LoadAssetAtPath<BeatGameConfig>(ConfigAsset),
                pBody, slots, fx, metro, mainCam);
            ApplyColliders(ctrl);

            EditorUtility.SetDirty(root);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private const string IslandGlb = "Assets/_Project/Art/Map/map_final.glb";
        private const string TerrainNode = "map_terrain";
        private const string BridgeDeckNode = "prop_bridge_col";   // the bridge's collision mesh is its deck: ground, not a blocker
        private const string CollisionSuffix = "_col";
        private const float FitSearchM = 5f;                       // how far a spawn marker may move to give its monster room

        // The island: the map built in Blender (a glTF with the terrain, the water, the props, their collision meshes and
        // the Spawn_* markers). Re-runnable: replaces the previous "Island" and the old "Road".
        [MenuItem("BeatCatch/Beat Melee/Build Island")]
        public static void BuildIsland()
        {
            var scene = EditorSceneManager.OpenScene(FieldScene, OpenSceneMode.Single);
            var ctrl = Object.FindAnyObjectByType<BeatBattleController>();
            if (ctrl == null) throw new System.Exception("No BeatBattleController in " + FieldScene);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(IslandGlb);
            if (prefab == null) throw new System.Exception("Missing " + IslandGlb);

            foreach (var n in new[] { "Road", "Island" })
            {
                var old = GameObject.Find(n);
                if (old != null) Object.DestroyImmediate(old);
            }
            var island = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            island.name = "Island";
            island.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            ApplyColliders(ctrl);
            ApplySpawns(ctrl, island);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("BeatMeleeSetup: island built.");
        }

        // Where the player starts, where the monsters wait (nearest to the start first) and the portal, from the map's
        // Spawn_* markers. A monster waiting where it does not fit moves to the nearest place it does (reported).
        private static void ApplySpawns(BeatBattleController ctrl, GameObject island)
        {
            Vector3? start = null, portal = null;
            var sites = new System.Collections.Generic.List<Vector3>();
            var siteNames = new System.Collections.Generic.Dictionary<Vector3, string>();
            foreach (var t in island.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Spawn_")) continue;
                if (t.name == "Spawn_Player") start = t.position;
                else if (t.name == "Spawn_Portal") portal = t.position;
                else { sites.Add(t.position); siteNames[t.position] = t.name.Substring("Spawn_".Length); }
            }
            if (start == null || portal == null || sites.Count == 0)
                throw new System.Exception("The island needs Spawn_Player, Spawn_Portal and at least one more Spawn_* marker.");

            var so = new SerializedObject(ctrl);
            float biggest = 0f;
            var roster = so.FindProperty("roster");
            for (int i = 0; i < roster.arraySize; i++)
            {
                var def = roster.GetArrayElementAtIndex(i).FindPropertyRelative("def").objectReferenceValue as BeatMonsterDef;
                if (def != null) biggest = Mathf.Max(biggest, def.BodyRadiusM);
            }

            var ground = ReadColliders(so.FindProperty("groundColliders"));
            var blockers = ReadColliders(so.FindProperty("blockerColliders"));
            Physics.SyncTransforms();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var grid = BeatIslandGrid.Bake(ground, blockers, start.Value);
            Debug.Log($"BeatMeleeSetup: walkable grid baked in {timer.ElapsedMilliseconds} ms.");

            var ordered = BeatCourse.ByDistanceFrom(start.Value, sites);
            var report = new System.Text.StringBuilder();
            var orderedNames = new string[ordered.Count];
            for (int i = 0; i < ordered.Count; i++)
            {
                string name = siteNames[ordered[i]];
                orderedNames[i] = name;
                float away = BeatMonster.DistFlat(start.Value, ordered[i]);
                if (!grid.CanStand(ordered[i], biggest))
                {
                    Vector3 fit = grid.PushOut(ordered[i], biggest, FitSearchM);
                    if (!grid.CanStand(fit, biggest))
                        throw new System.Exception($"Spawn_{name} {ordered[i]} has no room for the largest body ({biggest:0.0} m) within {FitSearchM:0} m.");
                    report.Append($"\n  {name}: moved {BeatMonster.DistFlat(ordered[i], fit):0.0} m to fit a {biggest:0.0} m body");
                    ordered[i] = fit;
                }
                report.Append($"\n  {i + 1}. {name} at {away:0} m");
            }

            so.FindProperty("playerStart").vector3Value = start.Value;
            so.FindProperty("portal").vector3Value = portal.Value;
            var array = so.FindProperty("encounterSites");
            array.arraySize = ordered.Count;
            for (int i = 0; i < ordered.Count; i++) array.GetArrayElementAtIndex(i).vector3Value = ordered[i];
            var nameArray = so.FindProperty("encounterSiteNames");
            nameArray.arraySize = orderedNames.Length;
            for (int i = 0; i < orderedNames.Length; i++) nameArray.GetArrayElementAtIndex(i).stringValue = orderedNames[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"BeatMeleeSetup: start {start.Value}, portal {portal.Value} ({BeatMonster.DistFlat(start.Value, portal.Value):0} m), monster sites:{report}");
        }

        private static System.Collections.Generic.List<Collider> ReadColliders(SerializedProperty array)
        {
            var list = new System.Collections.Generic.List<Collider>();
            for (int i = 0; i < array.arraySize; i++)
                if (array.GetArrayElementAtIndex(i).objectReferenceValue is Collider c) list.Add(c);
            return list;
        }

        [MenuItem("BeatCatch/Beat Melee/Set Up Colliders")]
        public static void SetUpColliders()
        {
            var scene = EditorSceneManager.OpenScene(FieldScene, OpenSceneMode.Single);
            var ctrl = Object.FindAnyObjectByType<BeatBattleController>();
            if (ctrl == null) throw new System.Exception("No BeatBattleController in " + FieldScene);
            ApplyColliders(ctrl);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // Mesh colliders on the island (the terrain and the bridge deck are ground; every other *_col collision mesh blocks
        // the way and is hidden), a body capsule on every character, and the controller's references to them. Re-runnable.
        private static void ApplyColliders(BeatBattleController ctrl)
        {
            var ground = new System.Collections.Generic.List<Object>();
            var blockers = new System.Collections.Generic.List<Object>();
            var island = GameObject.Find("Island");
            if (island != null)
                foreach (var filter in island.GetComponentsInChildren<MeshFilter>(true))
                {
                    bool isGround = filter.name == TerrainNode || filter.name == BridgeDeckNode;
                    bool isCollision = filter.name.EndsWith(CollisionSuffix);
                    if (!isGround && !isCollision) continue;
                    if (!filter.TryGetComponent<MeshCollider>(out var mesh)) mesh = filter.gameObject.AddComponent<MeshCollider>();
                    mesh.sharedMesh = filter.sharedMesh;
                    if (isCollision && filter.TryGetComponent<MeshRenderer>(out var shown)) shown.enabled = false;
                    (isGround ? ground : blockers).Add(mesh);
                }

            var so = new SerializedObject(ctrl);
            SetReferenceArray(so.FindProperty("groundColliders"), ground);
            SetReferenceArray(so.FindProperty("blockerColliders"), blockers);

            var config = (BeatGameConfig)so.FindProperty("config").objectReferenceValue;
            var player = so.FindProperty("playerBody").objectReferenceValue as BeatCharacter;
            if (player != null) Capsule(player.gameObject, config.PlayerBodyRadiusM, 1.8f, 1f);
            var roster = so.FindProperty("roster");
            for (int i = 0; i < roster.arraySize; i++)
            {
                var slot = roster.GetArrayElementAtIndex(i);
                var def = slot.FindPropertyRelative("def").objectReferenceValue as BeatMonsterDef;
                var body = slot.FindPropertyRelative("body").objectReferenceValue as BeatCharacter;
                // The body is scaled to the monster's size when the fight starts.
                if (def != null && body != null) Capsule(body.gameObject, def.BodyRadiusM, def.BodyRadiusM * 2f, def.Scale);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"BeatMeleeSetup: colliders set up ({ground.Count} ground, {blockers.Count} blockers).");
        }

        // A standing capsule `radius` x `height` metres on an object drawn at `scale`, foot at its pivot. A trigger: the
        // movement code reads it, physics does not push anything.
        private static CapsuleCollider Capsule(GameObject go, float radius, float height, float scale)
        {
            if (!go.TryGetComponent<CapsuleCollider>(out var capsule)) capsule = go.AddComponent<CapsuleCollider>();
            capsule.isTrigger = true;
            capsule.direction = 1;
            capsule.radius = radius / scale;
            capsule.height = height / scale;
            capsule.center = new Vector3(0f, height / 2f / scale, 0f);
            return capsule;
        }

        private static void SetReferenceArray(SerializedProperty array, System.Collections.Generic.List<Object> items)
        {
            array.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        private static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        private static Animator EnsureAnimator(GameObject go, string ctrlPath)
        {
            var anim = go.GetComponent<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ctrlPath);
            anim.applyRootMotion = false;
            return anim;
        }
    }
}
