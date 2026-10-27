#if UNITY_EDITOR
using BeatCatch.Flow;
using BeatCatch.Presentation;
using BeatCatch.Rhythm;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BeatCatch.EditorTools
{
    public static class DemoUiBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Bootstrap/GameplayValidation.unity";
        [MenuItem("BeatCatch/Demo/Apply typography and responsive UI")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Exit Play Mode first.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                FieldBattleFlow flow = null;
                RhythmJudgementController judgement = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (flow == null) flow = root.GetComponentInChildren<FieldBattleFlow>(true);
                    if (judgement == null) judgement = root.GetComponentInChildren<RhythmJudgementController>(true);
                    foreach (var scaler in root.GetComponentsInChildren<CanvasScaler>(true))
                    {
                        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                        scaler.referenceResolution = new Vector2(1280, 800);
                        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                    }
                    foreach (var label in root.GetComponentsInChildren<Text>(true))
                        label.font = Resources.Load<Font>("Demo/NotoSansCJKkr-Regular");
                    foreach (var menus in root.GetComponentsInChildren<GameMenus>(true))
                    {
                        Set(menus, "collectionIcon", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Demo/Icons/collection.png"));
                        Set(menus, "settingsIcon", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Demo/Icons/settings.png"));
                        Set(menus, "rhythmIcon", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Demo/Icons/rhythm.png"));
                        Set(menus, "captureIcon", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Demo/Icons/capture.png"));
                    }
                }
                if (flow == null || judgement == null) throw new System.InvalidOperationException("Missing flow/judgement.");
                var names = flow.GetComponent<MonsterNameplates>() ?? flow.gameObject.AddComponent<MonsterNameplates>();
                Set(names, "flow", flow);
                const string matPath = "Assets/_Project/Art/Demo/CaptureStars.mat";
                System.IO.Directory.CreateDirectory("Assets/_Project/Art/Demo");
                AssetDatabase.Refresh();
                var material = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (material == null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                    if (shader == null) throw new System.InvalidOperationException("URP particle shader missing.");
                    material = new Material(shader); AssetDatabase.CreateAsset(material, matPath);
                }
                var effect = flow.GetComponent<CaptureCelebration>() ?? flow.gameObject.AddComponent<CaptureCelebration>();
                Set(effect, "flow", flow); Set(effect, "judgement", judgement); Set(effect, "material", material);
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
        }
        private static void Set(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
