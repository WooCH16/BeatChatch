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
    // effects and the controller, and removes the old Field map (the road comes from Build Road).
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
            (ChargeClip, "idle"),
            ("fall", "hit"),
            ("die", "die"),
        };

        // Kenney Mini Characters: the shared Animator controller is built from maleA's clips (the animals and the archer
        // override them), so the file stays although the player no longer uses its body.
        private const string KenneyChars = "Assets/ThirdParty/Kenney/MiniCharacters/";
        private const string PlayerGlb = KenneyChars + "maleA.glb";
        private const string PlayerAttackClip = "attack-melee-right";
        private const string MonsterSlamClip = "attack-melee-left";

        // Wild monsters: Quaternius "Ultimate Animated Animals" (CC0). Each animal has its own clip set, so it gets an
        // Animator override of the shared character controller (same states and parameters, its own clips).
        private const string AnimalFolder = "Assets/ThirdParty/Ultimate Animated Animals - July 2021/glTF/";
        private const string AnimalCtrlFolder = "Assets/_Project/Animations/Controllers/Animals";
        // The rest are made in Blender (BeatChatch-art): one GLB each, with its own clips and attacks.
        private const string BlenderFolder = "Assets/_Project/Art/Animals/";

        // The clips of one animal model, by the role they play. The companion's swing and shot use `Swing`, the wild
        // monster's slam uses `Slam`, and its blow lands `Blow` seconds into that clip. A charge uses `Run` (neither
        // pack has a charge clip).
        private readonly struct AnimalModel
        {
            public readonly string Path, Idle, Walk, Run, Hit, Die, Swing, Slam;
            public readonly float Blow;

            public AnimalModel(string path, string idle, string walk, string run, string hit, string die, string swing, string slam, float blow)
            {
                Path = path; Idle = idle; Walk = walk; Run = run; Hit = hit; Die = die; Swing = swing; Slam = slam; Blow = blow;
            }

            // Strike times are read from each Blender animation's strike frame.
            public static AnimalModel Blender(string file, string swing, string slam, float blow) =>
                new(BlenderFolder + file + ".glb", "idle", "walk", "run", "hit", "die", swing, slam, blow);

            // Attack 1 (headbutt) is the companion's swing and shot, attack 2 (kick) the wild monster's slam; both clips
            // are timed for BeatMonster.SlamLeadSec.
            public static AnimalModel Quaternius(string animal) =>
                new(AnimalFolder + animal + ".gltf", "Idle", "Walk", "Gallop", "Idle_HitReact1", "Death",
                    "Attack_Headbutt", "Attack_Kick", BeatMonster.SlamLeadSec);
        }

        private static AnimalModel ModelOf(string animal) => animal switch
        {
            "Wolf" => AnimalModel.Blender("wolf", "bite", "bite", 0.38f),
            "Boar" => AnimalModel.Blender("boar", "gore", "gore", 0.50f),
            "SpiritDeer" => AnimalModel.Blender("deer", "gore", "stomp", 0.36f),
            "Bear" => AnimalModel.Blender("bear", "swipe", "slam", 0.93f),
            "Rabbit" => AnimalModel.Blender("rabbit", "punch", "punch", 0.34f),
            _ => AnimalModel.Quaternius(animal),
        };

        // Shared-controller clip -> animal clip.
        private static (string from, string to)[] AnimalClips(AnimalModel m) => new[]
        {
            ("idle", m.Idle),
            ("walk", m.Walk),
            (PlayerAttackClip, m.Swing),
            ("holding-right-shoot", m.Swing),
            (MonsterSlamClip, m.Slam),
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
        // The player spawns at the road start (world origin); the first monster waits 18 m ahead on +X.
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
                new { animal = "Bull", file = "SkeletonWarrior", id = "bull", name = "성난 황소", len = 5.0f, charge = true,
                    desc = "들판을 지키는 커다란 황소. 고개를 숙이고 돌진해 뿔로 들이받는다.",
                    habitat = "바람이 센 고원의 목초지",
                    traits = "원형 공격 다음에 일자로 돌진하고, 그다음 부채꼴로 공격한다\n돌진은 아주 빨라서 방어하거나 미리 옆으로 피해야 한다",
                    hp = 150, reach = 7.8f, fan = 9.6f, chp = 90, creach = 3.2f, cswing = 4, cdmg = 5, crr = 8f, crd = 3 },
                new { animal = "Deer", file = "SkeletonMinion", id = "deer", name = "날쌘 사슴", len = 4.2f, charge = false,
                    desc = "숲 가장자리를 무리 지어 다니는 사슴. 몸이 가볍고 뒷발차기가 매섭다.",
                    habitat = "안개 낀 숲 가장자리",
                    traits = "몸이 가장 가볍다\n공격 사거리가 짧다",
                    hp = 150, reach = 5.5f, fan = 7f, chp = 80, creach = 2.6f, cswing = 2, cdmg = 5, crr = 7f, crd = 3 },
                new { animal = "Stag", file = "SkeletonMage", id = "stag", name = "숲의 수사슴", len = 4.8f, charge = false,
                    desc = "커다란 뿔을 가진 숲의 우두머리 수사슴. 뿔을 휘둘러 넓게 쓸어낸다.",
                    habitat = "고목이 늘어선 깊은 숲",
                    traits = "뿔이 커서 부채꼴 사거리가 가장 길다\n동료가 되면 멀리서도 공격한다",
                    hp = 150, reach = 6.5f, fan = 11f, chp = 80, creach = 4.5f, cswing = 4, cdmg = 5, crr = 10f, crd = 5 },
                new { animal = "Alpaca", file = "SkeletonRogue", id = "alpaca", name = "고집쟁이 알파카", len = 4.0f, charge = false,
                    desc = "털이 복슬복슬한 알파카. 얌전해 보이지만 화나면 박치기와 발차기를 가리지 않는다.",
                    habitat = "높은 산의 돌밭",
                    traits = "몸집이 작고 재빠르다\n원형 공격 반경이 좁다",
                    hp = 150, reach = 6f, fan = 8f, chp = 80, creach = 2.8f, cswing = 2, cdmg = 5, crr = 8f, crd = 3 },
                new { animal = "Horse", file = "Ogre", id = "horse", name = "야생마", len = 5.2f, charge = false,
                    desc = "길들여지지 않은 야생마. 앞발을 들어 땅을 내리찍으면 주변이 흔들린다.",
                    habitat = "강을 따라 펼쳐진 넓은 초원",
                    traits = "몸이 가장 길다\n충격파 반경이 넓다",
                    hp = 150, reach = 7f, fan = 9f, chp = 90, creach = 3.8f, cswing = 4, cdmg = 5, crr = 7f, crd = 3 },
                // Made in Blender. A fight takes the next animal in this order, so new ones go last.
                new { animal = "Wolf", file = "", id = "wolf", name = "방랑 늑대", len = 3.6f, charge = false,
                    desc = "가죽 갑옷과 안장 가방을 두른 푸른 늑대. 등의 가시를 곤두세우고 매섭게 물어뜯는다.",
                    habitat = "달빛이 비치는 숲길",
                    traits = "몸이 날렵하고 물어뜯는 속도가 빠르다\n동료가 되면 자주 공격한다",
                    hp = 150, reach = 6.2f, fan = 8.4f, chp = 80, creach = 3f, cswing = 3, cdmg = 5, crr = 8f, crd = 3 },
                new { animal = "Boar", file = "", id = "boar", name = "가시 멧돼지", len = 3.4f, charge = true,
                    desc = "등에 가시가 돋고 머리에 투구를 쓴 멧돼지. 엄니를 낮추고 곧장 들이받는다.",
                    habitat = "가시덤불이 우거진 골짜기",
                    traits = "원형 공격 다음에 일자로 돌진하고, 그다음 부채꼴로 공격한다\n돌진이 빨라서 방어하거나 옆으로 피해야 한다",
                    hp = 150, reach = 6f, fan = 8f, chp = 90, creach = 2.8f, cswing = 3, cdmg = 5, crr = 7f, crd = 3 },
                new { animal = "SpiritDeer", file = "", id = "spiritdeer", name = "숲의 정령 사슴", len = 2.6f, charge = false,
                    desc = "수정이 박힌 가지뿔과 덩굴 목걸이를 가진 정령 사슴. 땅을 구르면 숲이 함께 흔들린다.",
                    habitat = "이끼 낀 고목의 숲",
                    traits = "가지뿔이 커서 부채꼴 사거리가 길다\n동료가 되면 멀리서도 공격한다",
                    hp = 150, reach = 5.8f, fan = 10.5f, chp = 80, creach = 3.6f, cswing = 4, cdmg = 5, crr = 10f, crd = 4 },
                new { animal = "Bear", file = "", id = "bear", name = "철갑 곰", len = 2.6f, charge = false,
                    desc = "어깨와 가슴에 철갑을 두른 곰. 두 앞발을 높이 들어 내리찍는다.",
                    habitat = "폐허가 된 산길",
                    traits = "몸이 단단하고 공격 반경이 넓다\n내리찍기가 느려서 타이밍이 잘 보인다\n동료가 되면 체력이 가장 든든하다",
                    hp = 150, reach = 7.4f, fan = 8.8f, chp = 120, creach = 3.2f, cswing = 4, cdmg = 5, crr = 7f, crd = 3 },
                new { animal = "Rabbit", file = "", id = "rabbit", name = "탐험가 토끼", len = 1.3f, charge = false,
                    desc = "고글을 쓰고 배낭을 멘 토끼. 작아도 주먹 한 방이 매섭다.",
                    habitat = "캠프 가까운 풀밭",
                    traits = "몸집이 가장 작고 재빠르다\n공격 범위가 가장 좁다",
                    hp = 150, reach = 4.4f, fan = 6.2f, chp = 60, creach = 2.2f, cswing = 2, cdmg = 5, crr = 9f, crd = 3 },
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
                so.FindProperty("slamClip").stringValue = model.Slam;
                so.FindProperty("slamHitSec").floatValue = model.Blow;
                so.FindProperty("canCharge").boolValue = r.charge;
                so.FindProperty("companionHp").intValue = r.chp;
                so.FindProperty("companionReachM").floatValue = r.creach;
                so.FindProperty("companionSwingBeats").intValue = r.cswing;
                so.FindProperty("companionDamage").intValue = r.cdmg;
                so.FindProperty("companionRangedReachM").floatValue = r.crr;
                so.FindProperty("companionRangedDamage").intValue = r.crd;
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

        // Adds the Charge state (trigger "Charge", back to Idle when done) to the existing shared controller, keeping
        // everything else in it (Build All makes it from scratch with the state already in).
        private static void EnsureChargeState()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharCtrl);
            var sm = ctrl.layers[0].stateMachine;
            if (sm.states.Any(st => st.state.name == "Charge")) return;
            var clip = AssetDatabase.LoadAllAssetsAtPath(PlayerGlb).OfType<AnimationClip>().First(c => c.name == ChargeClip);
            if (!ctrl.parameters.Any(pr => pr.name == "Charge")) ctrl.AddParameter("Charge", AnimatorControllerParameterType.Trigger);
            var state = sm.AddState("Charge");
            state.motion = clip;
            state.writeDefaultValues = true;
            var any = sm.AddAnyStateTransition(state);
            any.hasExitTime = false; any.duration = 0.1f; any.canTransitionToSelf = false;
            any.AddCondition(AnimatorConditionMode.If, 0, "Charge");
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

        // Swaps only the wild monsters in the scene (bodies, defs, Animator overrides); the player, road, controller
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

        // Swaps only the player's body in the scene; monsters, road and controller settings stay as they are.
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

        private const string NatureKit = "Assets/ThirdParty/Kenney/NatureKit/";
        private const float RoadStartX = -20f;    // some road behind the player spawn at x = 0
        private const float PastFinishM = 12f;    // a little road after the finish line
        private static readonly float RoadLengthM = BeatBattleController.DefaultFinishX - RoadStartX + PastFinishM;   // runs along +X
        private const float FloorTopY = 0.02f;    // top of the tiles (the dirt strip itself is sunk below it)
        private const float ClearLaneHalfWidthM = 2.0f;   // no props this close to the road centre
        private const int FloorTilesAcross = 3;            // path tile in the middle, grass tiles beside it
        private const float PropEdgeMarginM = 1.0f;       // keep props this far inside the tile edge (clear of the wall)
        private const float PropSpacingM = 4f;            // one prop per side about every 4 m

        // Long road toward +X from the battle start, built from Kenney Nature Kit pieces.
        // Re-runnable: replaces the previous "Road" root. Only scene objects are added.
        [MenuItem("BeatCatch/Beat Melee/Build Road")]
        public static void BuildRoad()
        {
            var scene = EditorSceneManager.OpenScene(FieldScene, OpenSceneMode.Single);
            var old = GameObject.Find("Road");
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject("Road");

            // The floor is ground_pathStraight tiles only, scaled up with the monsters (their average scale; the player is 1x),
            // so far fewer tiles cover the road.
            // The floor is FloorTilesAcross tiles wide: the path tile in the middle and plain grass tiles on both sides,
            // so the dirt strip keeps its width while the player has room to step sideways (WASD).
            float pathScale = AverageMonsterScale();
            float tileLen = 0f, tileWidth = 0f;
            float placed = 0f;
            int tiles = 0;
            while (placed < RoadLengthM)
            {
                var path = Spawn("ground_pathStraight", root.transform, new Vector3(RoadStartX + placed, 0f, 0f), 90f);
                path.transform.localScale *= pathScale;
                Bounds pb = RendererBounds(path);
                if (tileLen == 0f) { tileLen = pb.size.x; tileWidth = pb.size.z; }   // measured once (yaw 90 puts the length on X)
                // Centre on its slot with its top at floor level, whatever the scaled thickness is.
                path.transform.position += new Vector3(RoadStartX + placed + tileLen / 2f - pb.center.x, FloorTopY - pb.max.y, -pb.center.z);
                tiles++;
                for (int lane = 1; lane <= FloorTilesAcross / 2; lane++)
                    foreach (int side in new[] { -1, 1 })
                    {
                        var grass = Spawn("ground_grass", root.transform, Vector3.zero, 90f);
                        grass.transform.localScale *= pathScale;
                        Bounds gb = RendererBounds(grass);
                        // Stretch to exactly one path tile in case the grass tile is a different size.
                        Vector3 k = new(tileLen / gb.size.x, 1f, tileWidth / gb.size.z);
                        grass.transform.localScale = Vector3.Scale(grass.transform.localScale, new Vector3(k.z, 1f, k.x));
                        gb = RendererBounds(grass);
                        float zc = side * lane * tileWidth;
                        grass.transform.position += new Vector3(RoadStartX + placed + tileLen / 2f - gb.center.x, FloorTopY - gb.max.y, zc - gb.center.z);
                        tiles++;
                    }
                placed += tileLen;
            }
            float floorWidth = tileWidth * FloorTilesAcross;
            Debug.Log($"BeatMeleeSetup: {tiles} floor tiles x{pathScale:0.0} ({tileLen:0.0} m x {tileWidth:0.0} m each, floor {floorWidth:0.0} m wide).");

            // Walls along both edges so nobody walks off the floor. Same scale as the tiles: a segment is one tile long,
            // and the wall stands ~1.6x the player's height, about half a monster and clearly lower than the trees.
            float wallLen = 0f, wallThick = 0f;
            int walls = 0;
            foreach (int side in new[] { -1, 1 })
                for (float wx = 0f; wx < RoadLengthM; wx += wallLen > 0f ? wallLen : float.MaxValue)
                {
                    var wall = Spawn("fence_planks", root.transform, new Vector3(RoadStartX + wx, 0f, 0f), 0f);
                    wall.transform.localScale *= pathScale;
                    Bounds wb = RendererBounds(wall);
                    if (wallLen == 0f) { wallLen = wb.size.x; wallThick = wb.size.z; }
                    float zc = side * (floorWidth / 2f - wallThick / 2f);   // flush with the floor edge, inside it
                    wall.transform.position += new Vector3(RoadStartX + wx + wallLen / 2f - wb.center.x, FloorTopY - wb.min.y, zc - wb.center.z);
                    walls++;
                }
            Debug.Log($"BeatMeleeSetup: {walls} wall segments x{pathScale:0.0} ({wallLen:0.0} m long, {wallThick:0.0} m thick).");

            // Trees, rocks and grass tufts scattered at random on the tiles, from a fixed seed so rebuilds match.
            // The middle strip stays clear: the player, the monsters and the party walk there.
            var rng = new System.Random(7);
            string[] props = { "tree_default", "tree_cone", "tree_default", "rock_largeA", "grass_large" };
            float edge = floorWidth / 2f - PropEdgeMarginM;
            int placedProps = 0;
            for (float x = RoadStartX + 2f; x < RoadStartX + RoadLengthM; x += PropSpacingM)
                foreach (int side in new[] { -1, 1 })
                {
                    string name = props[rng.Next(props.Length)];
                    float z = side * Mathf.Lerp(Mathf.Max(ClearLaneHalfWidthM, tileWidth / 2f), edge, (float)rng.NextDouble());
                    float jitterX = ((float)rng.NextDouble() - 0.5f) * PropSpacingM;
                    Spawn(name, root.transform, new Vector3(x + jitterX, FloorTopY, z), (float)rng.NextDouble() * 360f);
                    placedProps++;
                }
            Debug.Log($"BeatMeleeSetup: {placedProps} props on the path tiles (clear strip +-{ClearLaneHalfWidthM:0.0} m).");

            BuildFinishLine(root.transform, BeatBattleController.DefaultFinishX, floorWidth - 2f * wallThick, pathScale);

            // The controller keeps the player on this floor (inside the walls, one body radius in).
            var ctrl = Object.FindAnyObjectByType<BeatBattleController>();
            if (ctrl != null)
            {
                var so = new SerializedObject(ctrl);
                so.FindProperty("roadMinX").floatValue = RoadStartX + 1f;
                so.FindProperty("roadMaxX").floatValue = RoadStartX + placed - 1f;
                so.FindProperty("roadHalfWidthM").floatValue = floorWidth / 2f - wallThick - 0.5f;
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log($"BeatMeleeSetup: walkable floor x {RoadStartX + 1f:0.0}..{RoadStartX + placed - 1f:0.0}, z +-{floorWidth / 2f - wallThick - 0.5f:0.0}.");
                ApplyColliders(ctrl);
            }
            else Debug.LogWarning("BeatMeleeSetup: no BeatBattleController in the scene; the walkable floor was not set.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("BeatMeleeSetup: road built.");
        }

        private const float RockRadiusM = 1.3f;   // a rock is 1.15 wide at the ground and 1.47 at its widest
        private const float TrunkRadiusM = 0.3f;  // a tree blocks with its trunk; its crown is overhead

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

        // Ground colliders on the floor tiles, obstacle capsules on rocks and trees (grass tufts stay passable), a body
        // capsule on every character, and the controller's references to the road ones. Re-runnable.
        private static void ApplyColliders(BeatBattleController ctrl)
        {
            var ground = new System.Collections.Generic.List<Object>();
            var obstacles = new System.Collections.Generic.List<Object>();
            var road = GameObject.Find("Road");
            if (road != null)
                foreach (Transform piece in road.transform)
                {
                    if (piece.name.StartsWith("ground_"))
                        foreach (var filter in piece.GetComponentsInChildren<MeshFilter>())
                        {
                            if (!filter.TryGetComponent<MeshCollider>(out var mesh)) mesh = filter.gameObject.AddComponent<MeshCollider>();
                            mesh.sharedMesh = filter.sharedMesh;
                            ground.Add(mesh);
                        }
                    else if (piece.name.StartsWith("rock_"))
                        obstacles.Add(Capsule(piece.gameObject, RockRadiusM, 2f, piece.lossyScale.x));
                    else if (piece.name.StartsWith("tree_"))
                        obstacles.Add(Capsule(piece.gameObject, TrunkRadiusM, 3f, piece.lossyScale.x));
                }

            var so = new SerializedObject(ctrl);
            SetReferenceArray(so.FindProperty("groundColliders"), ground);
            SetReferenceArray(so.FindProperty("obstacleColliders"), obstacles);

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
            Debug.Log($"BeatMeleeSetup: colliders set up ({ground.Count} ground, {obstacles.Count} obstacles).");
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

        // Finish line: a chequered strip across the road and a red gate over it, sized with the monsters
        // (the gate stands about as tall as one). Primitives with three small material assets.
        private static void BuildFinishLine(Transform parent, float x, float width, float scale)
        {
            var white = FinishMaterial("FinishWhite", Color.white);
            var dark = FinishMaterial("FinishDark", new Color(0.1f, 0.1f, 0.12f));
            var red = FinishMaterial("FinishRed", new Color(0.85f, 0.15f, 0.15f));

            var group = new GameObject("FinishLine");
            group.transform.SetParent(parent, false);

            const float cell = 0.75f;
            int cols = Mathf.Max(2, Mathf.RoundToInt(width / cell));
            const int rows = 3;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    var tile = Primitive(group.transform, "Check", PrimitiveType.Cube, (r + c) % 2 == 0 ? white : dark);
                    tile.transform.localScale = new Vector3(cell, 0.04f, cell);
                    tile.transform.position = new Vector3(x + (r - (rows - 1) / 2f) * cell, FloorTopY + 0.02f, (c - (cols - 1) / 2f) * cell);
                }

            float height = 1.9f * scale;   // roughly a monster's height
            float inner = width / 2f - 0.25f;
            foreach (int side in new[] { -1, 1 })
            {
                var post = Primitive(group.transform, "Post", PrimitiveType.Cube, red);
                post.transform.localScale = new Vector3(0.5f, height, 0.5f);
                post.transform.position = new Vector3(x, FloorTopY + height / 2f, side * inner);
            }
            var bar = Primitive(group.transform, "Bar", PrimitiveType.Cube, red);
            bar.transform.localScale = new Vector3(0.5f, 0.6f, inner * 2f + 0.5f);
            bar.transform.position = new Vector3(x, FloorTopY + height - 0.3f, 0f);
            Debug.Log($"BeatMeleeSetup: finish line at x = {x:0.0} ({cols * cell:0.0} m wide, gate {height:0.0} m tall).");
        }

        private static GameObject Primitive(Transform parent, string name, PrimitiveType type, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            Object.DestroyImmediate(go.GetComponent<Collider>());   // purely visual: nothing walks into physics here
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Material FinishMaterial(string name, Color color)
        {
            const string folder = "Assets/_Project/Art/Materials";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/_Project/Art", "Materials");
            string path = $"{folder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        // Average Scale of the monster definitions: how much bigger than the player (1x) the monsters are.
        private static float AverageMonsterScale()
        {
            var defs = AssetDatabase.FindAssets("t:BeatMonsterDef", new[] { MonsterDefFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<BeatMonsterDef>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            return defs.Length > 0 ? defs.Average(d => d.Scale) : 1f;
        }

        private static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        private static GameObject Spawn(string file, Transform parent, Vector3 pos, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NatureKit + file + ".glb");
            if (prefab == null) throw new System.Exception($"Missing {NatureKit}{file}.glb");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            return go;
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
