using System;
using System.IO;
using System.Linq;
using BeatCatch.Field;
using BeatCatch.Flow;
using BeatCatch.Presentation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BeatCatch.EditorTools
{
    public static class PlayerModelBuilder
    {
        private const string Root = "Assets/_Project/Art/Player/RedHairedAdventurer";
        private const string Model = Root + "/RedHairedAdventurer.fbx";
        private const string Prefab = Root + "/AdventurerVisual.prefab";
        private const string Controller = Root + "/Adventurer.controller";
        private const string Bootstrap = "Assets/_Project/Scenes/Bootstrap/GameplayValidation.unity";
        [Serializable] private class MaterialSet { public MaterialInfo[] materials; }
        [Serializable] private class MaterialInfo
        {
            public string name, normalTexture, baseTexture, metallicSmoothnessTexture;
            public float[] color;
            public float metallic, roughness, normalScale;
        }

        [MenuItem("BeatCatch/Player/Apply final adventurer model")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save open scene changes first.");
            AssetDatabase.ImportAsset(Model, ImportAssetOptions.ForceSynchronousImport);
            Directory.CreateDirectory(Root + "/Materials");
            var data = JsonUtility.FromJson<MaterialSet>(File.ReadAllText(Root + "/SourceMaterials.json"));
            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importCameras = false; importer.importLights = false;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach (var info in data.materials)
            {
                string path = Root + "/Materials/" + info.name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, path); }
                material.SetColor("_BaseColor", new Color(info.color[0], info.color[1], info.color[2], info.color[3]).gamma);
                material.SetFloat("_Metallic", info.metallic); material.SetFloat("_Smoothness", 1 - info.roughness);
                if (!string.IsNullOrEmpty(info.baseTexture))
                {
                    string texturePath = Root + "/Textures/" + info.baseTexture;
                    AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceSynchronousImport);
                    var textureImporter = (TextureImporter)AssetImporter.GetAtPath(texturePath);
                    textureImporter.sRGBTexture = true;
                    textureImporter.maxTextureSize = 4096;
                    textureImporter.SaveAndReimport();
                    material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
                }
                if (!string.IsNullOrEmpty(info.metallicSmoothnessTexture))
                {
                    string texturePath = Root + "/Textures/" + info.metallicSmoothnessTexture;
                    AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceSynchronousImport);
                    var textureImporter = (TextureImporter)AssetImporter.GetAtPath(texturePath);
                    textureImporter.sRGBTexture = false;
                    textureImporter.alphaSource = TextureImporterAlphaSource.FromInput;
                    textureImporter.SaveAndReimport();
                    material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
                    material.SetFloat("_Smoothness", 1);
                    material.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                if (!string.IsNullOrEmpty(info.normalTexture))
                {
                    string texturePath = Root + "/Textures/" + info.normalTexture;
                    AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceSynchronousImport);
                    var textureImporter = (TextureImporter)AssetImporter.GetAtPath(texturePath);
                    textureImporter.textureType = TextureImporterType.NormalMap;
                    textureImporter.SaveAndReimport();
                    material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
                    material.SetFloat("_BumpScale", info.normalScale); material.EnableKeyword("_NORMALMAP");
                }
                EditorUtility.SetDirty(material);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), info.name), material);
            }
            var clips = importer.defaultClipAnimations.Where(c => c.name.Contains("Idle") || c.name.Contains("Walk_InPlace")).ToArray();
            if (clips.Length != 2) throw new InvalidOperationException("Expected exactly two animation takes: " + string.Join(", ", importer.defaultClipAnimations.Select(c => c.name)));
            foreach (var clip in clips)
            {
                clip.name = clip.name.Contains("Walk_InPlace") ? "Walk_InPlace" : "Idle";
                clip.loopTime = true; clip.lockRootRotation = true; clip.lockRootPositionXZ = true;
            }
            importer.clipAnimations = clips; importer.SaveAndReimport();
            var importedClips = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().ToArray();
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(Controller);
            foreach (var child in controller.layers[0].stateMachine.states) controller.layers[0].stateMachine.RemoveState(child.state);
            controller.parameters = new[] { new AnimatorControllerParameter { name = "Walking", type = AnimatorControllerParameterType.Bool } };
            var machine = controller.layers[0].stateMachine;
            var idle = machine.AddState("Idle"); idle.motion = importedClips.Single(c => c.name == "Idle"); machine.defaultState = idle;
            var walk = machine.AddState("Walk_InPlace"); walk.motion = importedClips.Single(c => c.name == "Walk_InPlace");
            var toWalk = idle.AddTransition(walk); toWalk.hasExitTime = false; toWalk.duration = .12f; toWalk.AddCondition(AnimatorConditionMode.If, 0, "Walking");
            var toIdle = walk.AddTransition(idle); toIdle.hasExitTime = false; toIdle.duration = .12f; toIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "Walking");
            EditorUtility.SetDirty(controller);

            var holder = new GameObject("AdventurerVisual");
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model), holder.transform);
                var bounds = BoundsOf(model);
                model.transform.localScale *= 1.9f / bounds.size.y;
                bounds = BoundsOf(model);
                model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                var animator = model.GetComponent<Animator>();
                if (animator == null) animator = model.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller; animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.SaveAsPrefabAsset(holder, Prefab);
            }
            finally { UnityEngine.Object.DestroyImmediate(holder); }

            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(Bootstrap);
                if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(Bootstrap, OpenSceneMode.Additive);
                var player = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FieldPlayerMovement>(true)).Single();
                var flow = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FieldBattleFlow>(true)).Single();
                var existing = player.transform.Find("AdventurerVisual");
                if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), player.transform);
                foreach (string name in new[] { "DemoExplorer", "Visual", "FacingMarker" })
                { var old = player.transform.Find(name); if (old != null) old.gameObject.SetActive(false); }
                var motion = visual.AddComponent<PlayerVisualMotion>();
                var serialized = new SerializedObject(motion);
                serialized.FindProperty("movement").objectReferenceValue = player;
                serialized.FindProperty("flow").objectReferenceValue = flow;
                serialized.FindProperty("animator").objectReferenceValue = visual.GetComponentInChildren<Animator>();
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
            AssetDatabase.SaveAssets();
            Debug.Log("Final adventurer model applied with Idle and Walk_InPlace. Player movement/controller preserved.");
        }

        private static Bounds BoundsOf(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) throw new InvalidOperationException("Model contains no renderers.");
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
    }
}
