#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using BeatCatch.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeatCatch.EditorTools
{
    // Original BeatCatch demo art. No downloaded meshes, textures or asset-store dependencies.
    public static class DemoArtBuilder
    {
        public const string Root = "Assets/_Project/Art/Demo";
        private const string Scenes = "Assets/_Project/Scenes/";
        private static readonly string[] Species = { "crimson", "melo", "mint" };
        private static readonly Color Ink = new Color(.035f, .055f, .10f);
        private static Material ink, cream, gold, grass, stone, wood, leaves, blue;
        private static Mesh round, pointed, disc;

        [MenuItem("BeatCatch/6주차/그래픽 리소스 생성 및 적용")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before applying demo art.");
            // Never discard user scene edits. The caller can save them and invoke this again.
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save open scenes before applying demo art.");
            Directory.CreateDirectory(Root + "/Meshes");
            Directory.CreateDirectory(Root + "/Materials");
            Directory.CreateDirectory(Root + "/Portraits");
            Directory.CreateDirectory(Root + "/Prefabs");
            Directory.CreateDirectory(Root + "/Icons");
            AssetDatabase.Refresh();
            round = SaveMesh("Rounded", Lathe(new[] { 0f, .45f, .85f, 1f, .85f, .45f, 0f }, 12));
            pointed = SaveMesh("Leaf", Lathe(new[] { 0f, .7f, .5f, .2f, 0f }, 8));
            disc = SaveMesh("Drum", Lathe(new[] { .92f, 1f, 1f, .92f }, 16));
            ink = Mat("Ink", Ink); cream = Mat("Cream", new Color(1, .94f, .78f));
            gold = Mat("Gold", new Color(1, .72f, .16f));
            blue = Mat("ExplorerBlue", new Color(.16f, .42f, .78f));
            grass = Mat("Meadow", new Color(.19f, .38f, .32f));
            stone = Mat("Stage", new Color(.13f, .19f, .29f));
            wood = Mat("Wood", new Color(.27f, .18f, .16f));
            leaves = Mat("Foliage", new Color(.19f, .58f, .41f));
            foreach (string id in Species) BuildMonster(id);
            BuildIcons();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                ApplyScene(Scenes + "Bootstrap/GameplayValidation.unity", BuildPlayer);
                ApplyScene(Scenes + "Field/FieldValidation.unity", BuildField);
                ApplyScene(Scenes + "Battle/BattleValidation.unity", BuildBattle);
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
            AssetDatabase.SaveAssets();
            Debug.Log("BeatCatch demo art applied: explorer, three species, matching portraits, field, stage and icons.");
        }

        private static void BuildMonster(string id)
        {
            var definition = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Project/Data/Definitions/Monsters/Validation_" + id + ".asset");
            if (definition == null) throw new InvalidOperationException("Missing Definition: " + id);
            const string template = "Assets/_Project/Prefabs/Monsters/ValidationMonster.prefab";
            string path = Root + "/Prefabs/" + id + ".prefab";
            // Keep the generated prefab's existing local file IDs on subsequent applications.
            var actor = PrefabUtility.LoadPrefabContents(File.Exists(path) ? path : template);
            try
            {
                actor.name = "Monster_" + id;
                var visual = actor.transform.Find("Visual");
                if (visual == null) throw new InvalidOperationException("Missing motion visual in monster template.");
                RemoveChild(visual, "DemoDetails");
                var details = Child("DemoDetails", visual);
                var body = Mat(id + "Body", definition.Color);
                visual.localPosition = new Vector3(0, id == "crimson" ? .43f : id == "melo" ? .40f : .47f, 0);
                visual.localScale = Vector3.one;
                visual.GetComponent<MeshFilter>().sharedMesh = round;
                visual.GetComponent<MeshRenderer>().sharedMaterial = body;
                // The referenced body Renderer remains intact for MonsterActor.Initialize.
                if (id == "crimson")
                {
                    visual.localScale = new Vector3(1.04f, .88f, .92f);
                    Part("LeftEar", details, pointed, body, new Vector3(-.36f, .38f, 0), new Vector3(.25f, .55f, .22f), -20);
                    Part("RightEar", details, pointed, body, new Vector3(.36f, .38f, 0), new Vector3(.25f, .55f, .22f), 20);
                    Part("HeartChest", details, round, cream, new Vector3(0, -.18f, .40f), new Vector3(.45f, .45f, .14f));
                    Part("Tail", details, pointed, body, new Vector3(.48f, -.2f, -.35f), new Vector3(.22f, .5f, .2f), -55);
                }
                else if (id == "melo")
                {
                    visual.localScale = new Vector3(1.12f, .82f, 1f);
                    Part("DrumBelly", details, disc, cream, new Vector3(0, -.12f, .47f), new Vector3(.62f, .12f, .62f), 0, new Vector3(90, 0, 0));
                    Part("Crest", details, pointed, gold, new Vector3(0, .56f, -.06f), new Vector3(.3f, .5f, .23f));
                    Part("LeftWing", details, pointed, body, new Vector3(-.56f, -.1f, 0), new Vector3(.3f, .48f, .28f), 65);
                    Part("RightWing", details, pointed, body, new Vector3(.56f, -.1f, 0), new Vector3(.3f, .48f, .28f), -65);
                    Part("Beak", details, pointed, gold, new Vector3(0, .05f, .60f), new Vector3(.23f, .22f, .23f), 0, new Vector3(90, 0, 0));
                }
                else
                {
                    visual.localScale = new Vector3(.94f, 1.02f, .91f);
                    Part("LeftLeaf", details, pointed, leaves, new Vector3(-.2f, .42f, 0), new Vector3(.38f, .6f, .12f), -32);
                    Part("RightLeaf", details, pointed, body, new Vector3(.22f, .45f, 0), new Vector3(.38f, .6f, .12f), 35);
                    Part("Face", details, round, cream, new Vector3(0, .08f, .43f), new Vector3(.69f, .56f, .18f));
                    Part("LeftArm", details, pointed, body, new Vector3(-.49f, -.17f, 0), new Vector3(.23f, .4f, .22f), 45);
                    Part("RightArm", details, pointed, body, new Vector3(.49f, -.17f, 0), new Vector3(.23f, .4f, .22f), -45);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    Part("Eye" + side, details, round, ink, new Vector3(side * .19f, .17f, .51f), new Vector3(.095f, .16f, .065f));
                    Part("EyeLight" + side, details, round, cream, new Vector3(side * .19f - .012f, .20f, .545f), Vector3.one * .035f);
                    Part("Foot" + side, details, round, ink, new Vector3(side * .20f, -.39f, .12f), new Vector3(.3f, .18f, .4f));
                }
                Part("Smile", details, round, ink, new Vector3(0, -.07f, .53f), new Vector3(.11f, .045f, .04f));
                var prefab = PrefabUtility.SaveAsPrefabAsset(actor, path);
                var portrait = Portrait(prefab, id);
                var serialized = new SerializedObject(definition);
                serialized.FindProperty("prefab").objectReferenceValue = prefab;
                serialized.FindProperty("portrait").objectReferenceValue = portrait;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(definition);
            }
            finally { PrefabUtility.UnloadPrefabContents(actor); }
        }

        private static Sprite Portrait(GameObject prefab, string id)
        {
            string path = Root + "/Portraits/" + id + ".png";
            var preview = new PreviewRenderUtility();
            Texture2D image = null;
            try
            {
                var instance = UnityEngine.Object.Instantiate(prefab);
                preview.AddSingleGO(instance);
                preview.camera.transform.position = new Vector3(0, 1.1f, 3.2f);
                preview.camera.transform.LookAt(new Vector3(0, .85f, 0));
                preview.camera.orthographic = true; preview.camera.orthographicSize = 1.07f;
                preview.camera.nearClipPlane = .1f; preview.camera.farClipPlane = 10;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.backgroundColor = new Color(.055f, .09f, .15f, 1);
                preview.lights[0].intensity = 1.2f;
                preview.lights[0].transform.rotation = Quaternion.Euler(35, 145, 0);
                preview.lights[1].intensity = .6f;
                preview.ambientColor = new Color(.45f, .45f, .45f);
                preview.BeginStaticPreview(new Rect(0, 0, 256, 256));
                preview.Render(true);
                image = preview.EndStaticPreview();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                preview.Cleanup();
                if (image != null) UnityEngine.Object.DestroyImmediate(image);
            }
            return ImportSprite(path);
        }

        private static void BuildPlayer(Scene scene)
        {
            var player = Find(scene, "Player");
            if (player == null) throw new InvalidOperationException("Missing Player.");
            if (player.transform.Find("AdventurerVisual") != null) return;
            RemoveChild(player.transform, "DemoExplorer");
            var oldVisual = player.transform.Find("Visual");
            if (oldVisual != null) oldVisual.GetComponent<Renderer>().enabled = false;
            var marker = player.transform.Find("FacingMarker");
            if (marker != null) marker.gameObject.SetActive(false);
            var model = Child("DemoExplorer", player.transform);
            Part("Coat", model, round, blue, new Vector3(0, .95f, 0), new Vector3(.67f, .85f, .48f));
            Part("Head", model, round, cream, new Vector3(0, 1.58f, .035f), new Vector3(.52f, .53f, .49f));
            Part("Cap", model, round, ink, new Vector3(0, 1.81f, 0), new Vector3(.58f, .21f, .54f));
            Part("Brim", model, round, gold, new Vector3(0, 1.73f, .25f), new Vector3(.5f, .06f, .42f));
            Part("Backpack", model, round, gold, new Vector3(0, 1.08f, -.29f), new Vector3(.46f, .6f, .25f));
            for (int side = -1; side <= 1; side += 2)
            {
                Part("TrouserLeg" + side, model, round, ink, new Vector3(side * .18f, .49f, 0), new Vector3(.23f, .52f, .28f));
                Part("Boot" + side, model, round, ink, new Vector3(side * .18f, .20f, .09f), new Vector3(.25f, .38f, .42f));
                Part("Arm" + side, model, round, blue, new Vector3(side * .40f, 1.03f, .02f), new Vector3(.22f, .67f, .24f), side * 10);
                Part("Eye" + side, model, round, ink, new Vector3(side * .11f, 1.60f, .27f), new Vector3(.05f, .08f, .04f));
            }
            Part("RhythmBadge", model, disc, gold, new Vector3(0, 1.10f, .25f), new Vector3(.17f, .035f, .17f), 0, new Vector3(90, 0, 0));
            // A reusable art-only prefab; the scene's movement component and controller stay on Player.
            PrefabUtility.SaveAsPrefabAsset(model.gameObject, Root + "/Prefabs/ExplorerVisual.prefab");
        }

        private static void BuildField(Scene scene)
        {
            SetMaterial(scene, "FieldFloor", grass);
            foreach (string name in new[] { "WallNorth", "WallEast", "WallSouth", "WallWest" }) SetMaterial(scene, name, wood);
            SetMaterial(scene, "FieldObstacle", stone);
            var root = DecorationRoot(scene);
            for (int i = 0; i < 20; i++)
            {
                float angle = i * Mathf.PI * 2 / 20;
                var tree = Child("RhythmTree" + i, root);
                tree.localPosition = new Vector3(Mathf.Cos(angle) * 10.2f, 0, Mathf.Sin(angle) * 10.2f);
                Part("Trunk", tree, disc, wood, new Vector3(0, .7f, 0), new Vector3(.24f, 1.4f, .24f));
                Part("Crown", tree, pointed, leaves, new Vector3(0, 2f, 0), new Vector3(1.25f, 2.2f, 1.25f));
                Part("Fruit", tree, round, gold, new Vector3(.4f, 1.9f, .35f), Vector3.one * .21f);
            }
            // Small low-profile meadow accents stay away from encounter points and collider volumes.
            for (int i = 0; i < 24; i++)
            {
                float x = -8.5f + (i % 8) * 2.4f, z = -8f + (i / 8) * 7.5f;
                Part("MeadowFlower" + i, root, pointed, i % 2 == 0 ? gold : cream,
                    new Vector3(x, .13f, z), new Vector3(.18f, .26f, .18f));
            }
        }

        private static void BuildBattle(Scene scene)
        {
            SetMaterial(scene, "BattleFloor", stone);
            var root = DecorationRoot(scene);
            for (int i = 0; i < 9; i++)
            {
                float x = 92.8f + i * 1.8f;
                Part("EqualizerBase" + i, root, disc, ink, new Vector3(x, .13f, 4.5f), new Vector3(.8f, .26f, .8f));
                Part("Equalizer" + i, root, disc, i % 2 == 0 ? gold : leaves,
                    new Vector3(x, .35f + (i % 3) * .2f, 4.5f), new Vector3(.25f, .6f + (i % 3) * .4f, .25f));
            }
            for (int side = -1; side <= 1; side += 2)
            {
                var stageRing = new GameObject("StageRing" + side, typeof(LineRenderer));
                stageRing.transform.SetParent(root, false);
                stageRing.transform.localPosition = new Vector3(100 + side * 2.5f, .025f, 0);
                var line = stageRing.GetComponent<LineRenderer>();
                line.sharedMaterial = Mat("StageRing", new Color(.4f, .85f, .85f), true);
                line.useWorldSpace = false; line.loop = true; line.widthMultiplier = .055f;
                line.positionCount = 64;
                for (int i = 0; i < 64; i++)
                { float a = i * Mathf.PI * 2 / 64; line.SetPosition(i, new Vector3(Mathf.Cos(a) * 1.35f, 0, Mathf.Sin(a) * 1.35f)); }
            }
        }

        private static void ApplyScene(string path, Action<Scene> apply)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            apply(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + path);
        }
        private static Transform DecorationRoot(Scene scene)
        {
            var old = Find(scene, "DemoEnvironment");
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var go = new GameObject("DemoEnvironment");
            SceneManager.MoveGameObjectToScene(go, scene);
            return go.transform;
        }
        private static GameObject Find(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var child in root.GetComponentsInChildren<Transform>(true))
                    if (child.name == name) return child.gameObject;
            return null;
        }
        private static void SetMaterial(Scene scene, string name, Material material)
        {
            var go = Find(scene, name);
            if (go == null || !go.TryGetComponent<Renderer>(out var renderer))
                throw new InvalidOperationException("Missing environment renderer " + name);
            renderer.sharedMaterial = material;
        }
        private static void RemoveChild(Transform parent, string name)
        { var old = parent.Find(name); if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject); }
        private static Transform Child(string name, Transform parent)
        { var go = new GameObject(name); go.transform.SetParent(parent, false); return go.transform; }
        private static Transform Part(string name, Transform parent, Mesh mesh, Material material,
            Vector3 position, Vector3 scale, float tilt = 0, Vector3 rotation = default)
        {
            var part = Child(name, parent);
            part.localPosition = position; part.localScale = scale;
            part.localRotation = Quaternion.Euler(rotation + new Vector3(0, 0, tilt));
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }
        private static Material Mat(string name, Color color, bool unlit = false)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
                if (shader == null) throw new InvalidOperationException("The configured URP shader is missing.");
                material = new Material(shader); AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .18f);
            EditorUtility.SetDirty(material); return material;
        }
        private static Mesh SaveMesh(string name, Mesh generated)
        {
            string path = Root + "/Meshes/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            generated.name = name;
            if (mesh == null) { AssetDatabase.CreateAsset(generated, path); return generated; }
            EditorUtility.CopySerialized(generated, mesh);
            UnityEngine.Object.DestroyImmediate(generated);
            EditorUtility.SetDirty(mesh); return mesh;
        }
        private static Mesh Lathe(float[] radius, int segments)
        {
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            // Independent face vertices produce a deliberate faceted low-poly finish.
            for (int y = 0; y < radius.Length - 1; y++) for (int s = 0; s < segments; s++)
            {
                float a = s * Mathf.PI * 2 / segments, b = (s + 1) * Mathf.PI * 2 / segments;
                float low = y / (float)(radius.Length - 1) - .5f, high = (y + 1) / (float)(radius.Length - 1) - .5f;
                int first = vertices.Count;
                vertices.Add(new Vector3(Mathf.Cos(a) * radius[y] * .5f, low, Mathf.Sin(a) * radius[y] * .5f));
                vertices.Add(new Vector3(Mathf.Cos(a) * radius[y + 1] * .5f, high, Mathf.Sin(a) * radius[y + 1] * .5f));
                vertices.Add(new Vector3(Mathf.Cos(b) * radius[y + 1] * .5f, high, Mathf.Sin(b) * radius[y + 1] * .5f));
                vertices.Add(new Vector3(Mathf.Cos(b) * radius[y] * .5f, low, Mathf.Sin(b) * radius[y] * .5f));
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            for (int end = 0; end <= 1; end++)
            {
                float edge = radius[end == 0 ? 0 : radius.Length - 1] * .5f;
                if (edge <= 0) continue;
                float height = end == 0 ? -.5f : .5f;
                for (int s = 0; s < segments; s++)
                {
                    float a = s * Mathf.PI * 2 / segments, b = (s + 1) * Mathf.PI * 2 / segments;
                    int first = vertices.Count;
                    vertices.Add(new Vector3(0, height, 0));
                    vertices.Add(new Vector3(Mathf.Cos(a) * edge, height, Mathf.Sin(a) * edge));
                    vertices.Add(new Vector3(Mathf.Cos(b) * edge, height, Mathf.Sin(b) * edge));
                    triangles.AddRange(end == 0 ? new[] { first, first + 1, first + 2 } : new[] { first, first + 2, first + 1 });
                }
            }
            var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
        private static void BuildIcons()
        {
            foreach (string name in new[] { "collection", "settings", "rhythm", "capture" })
            {
                var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                var pixels = new Color[64 * 64];
                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                {
                    float px = (x - 31.5f) / 27, py = (y - 31.5f) / 27;
                    float r = Mathf.Sqrt(px * px + py * py);
                    bool fill = name == "collection" ? (r < .65f || (Mathf.Abs(px) > .30f && Mathf.Abs(px) < .58f && py > .35f && py < .86f)) :
                        name == "settings" ? (r > .27f && r < .73f + .12f * Mathf.Cos(Mathf.Atan2(py, px) * 8)) :
                        name == "rhythm" ? ((px > .02f && px < .18f && py > -.5f && py < .78f) || ((px + .18f) * (px + .18f) / .16f + (py + .47f) * (py + .47f) / .065f < 1) || (px > .08f && px < .60f && py > .55f && py < .78f)) :
                        (Mathf.Abs(Mathf.Abs(px) - Mathf.Abs(py)) < .14f && r < .9f);
                    pixels[y * 64 + x] = fill ? new Color(1, .77f, .28f) : Color.clear;
                }
                texture.SetPixels(pixels); texture.Apply();
                string path = Root + "/Icons/" + name + ".png";
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture); ImportSprite(path);
            }
        }
        private static Sprite ImportSprite(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
#endif
