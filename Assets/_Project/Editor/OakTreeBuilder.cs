using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BeatCatch.EditorTools
{
    public static class OakTreeBuilder
    {
        private const string Root = "Assets/_Project/Art/Environment/OakTree";
        private const string Model = Root + "/OakTree.fbx";
        private const string Field = "Assets/_Project/Scenes/Field/FieldValidation.unity";
        private static readonly string[] Sizes = { "Small", "Medium", "Large" };
        private static readonly float[] Heights = { 2.7f, 3.6f, 4.5f };

        [MenuItem("BeatCatch/Environment/Apply oak trees")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save open scene changes first.");
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(Field);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(Field, OpenSceneMode.Additive);
            try
            {
                var environment = scene.GetRootGameObjects().Single(g => g.name == "DemoEnvironment");
                Populate(environment.transform);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save field scene.");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        public static void Populate(Transform environment)
        {
            PreparePrefabs();
            var random = new System.Random(281028);
            var positions = new List<Vector3>();
            var rotations = new List<float>();
            var scene = environment.gameObject.scene;
            var reserved = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name == "PlayerSpawn" || t.name.StartsWith("MonsterSpawn") && t.name != "MonsterSpawner")
                .Select(t => new Vector3(t.position.x, 0, t.position.z)).ToArray();
            for (int i = 0; i < 24; i++)
            {
                float limit = 11.25f - Heights[i % 3] * .6f;
                bool found = false;
                for (int attempt = 0; attempt < 10000; attempt++)
                {
                    var point = new Vector3((float)(random.NextDouble() * 2 - 1) * limit, 0,
                        (float)(random.NextDouble() * 2 - 1) * limit);
                    // Keep the initial exploration camera's foreground free of broad canopies.
                    if (point.z < 1 && Mathf.Abs(point.x) < 5.5f ||
                        point.sqrMagnitude < 25 || reserved.Any(p => Vector3.Distance(p, point) < 3.3f) ||
                        positions.Any(p => Vector3.Distance(p, point) < 2.4f)) continue;
                    positions.Add(point); rotations.Add((float)random.NextDouble() * 360);
                    found = true; break;
                }
                if (!found) throw new InvalidOperationException("Not enough clear space for oak trees.");
            }
            foreach (Transform child in environment.Cast<Transform>().ToArray())
                if (child.name.StartsWith("RhythmTree") || child.name == "OakTrees")
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
            var holder = new GameObject("OakTrees");
            holder.transform.SetParent(environment, false);
            for (int i = 0; i < positions.Count; i++)
            {
                int size = i % 3;
                var tree = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/OakTree_" + Sizes[size] + ".prefab"), holder.transform);
                tree.name = "OakTree_" + Sizes[size] + "_" + i.ToString("00");
                tree.transform.position = positions[i];
                tree.transform.rotation = Quaternion.Euler(0, rotations[i], 0);
            }
        }

        private static void PreparePrefabs()
        {
            AssetDatabase.ImportAsset(Model, ImportAssetOptions.ForceSynchronousImport);
            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            importer.importAnimation = false; importer.importCameras = false; importer.importLights = false;
            string materialPath = Root + "/OakTree.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, materialPath);
            }
            foreach (var map in new[] {
                new { file = "stylized_oak_tree_3d_model_basecolor.jpg", property = "_BaseMap", normal = false, linear = false },
                new { file = "stylized_oak_tree_3d_model_normal.png", property = "_BumpMap", normal = true, linear = true },
                new { file = "oak-metallic-smoothness.png", property = "_MetallicGlossMap", normal = false, linear = true } })
            {
                string path = Root + "/Textures/" + map.file;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var texture = (TextureImporter)AssetImporter.GetAtPath(path);
                texture.textureType = map.normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                texture.sRGBTexture = !map.linear; texture.maxTextureSize = 4096; texture.SaveAndReimport();
                material.SetTexture(map.property, AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            }
            material.SetColor("_BaseColor", Color.white); material.SetFloat("_Metallic", 1); material.SetFloat("_Smoothness", 1);
            material.EnableKeyword("_NORMALMAP"); material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.enableInstancing = true; EditorUtility.SetDirty(material);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "tripo_material_9c0c8be8-037c-49eb-b285-5074d0ec3496"), material);
            importer.SaveAndReimport();
            for (int i = 0; i < Sizes.Length; i++)
            {
                var holder = new GameObject("OakTree_" + Sizes[i]);
                try
                {
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model), holder.transform);
                    var renderer = model.GetComponentInChildren<MeshRenderer>();
                    model.transform.localScale *= Heights[i] / renderer.bounds.size.y;
                    var points = model.GetComponentsInChildren<MeshFilter>()
                        .SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v))).ToArray();
                    float bottom = points.Min(p => p.y);
                    var basePoints = points.Where(p => p.y < bottom + Heights[i] * .04f).ToArray();
                    var center = new Vector3((basePoints.Min(p => p.x) + basePoints.Max(p => p.x)) / 2, bottom,
                        (basePoints.Min(p => p.z) + basePoints.Max(p => p.z)) / 2);
                    model.transform.localPosition -= center;
                    var trunk = holder.AddComponent<CapsuleCollider>();
                    trunk.height = Heights[i] * .38f; trunk.radius = Heights[i] * .065f;
                    trunk.center = Vector3.up * trunk.height / 2;
                    PrefabUtility.SaveAsPrefabAsset(holder, Root + "/OakTree_" + Sizes[i] + ".prefab");
                }
                finally { UnityEngine.Object.DestroyImmediate(holder); }
            }
            AssetDatabase.SaveAssets();
        }
    }
}
