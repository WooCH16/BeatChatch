using BeatCatch.Beat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BeatCatch.EditorTools
{
    // A plain flat field for checking the run's logic (walking, meeting monsters, the portal) without the island's rivers,
    // trees and slopes getting in the way. It is the battle scene with the island swapped for one flat slab and three
    // monster sites in a row; everything else (player, party, monsters, HUD, camera) is the same objects.
    public static class BeatTestFieldSetup
    {
        private const string FieldScene = "Assets/_Project/Scenes/Field/FieldScene.unity";
        public const string TestScene = "Assets/_Project/Scenes/Test/BeatTestField.unity";

        // Flat ground: 160 x 160 m, top at y = 0. The player starts at the origin facing +Z; monsters wait 20, 45 and 70 m
        // ahead of it (nearest first, as on the island); the portal is 30 m behind the start.
        public static readonly Vector3 Start = Vector3.zero, Portal = new(0f, 0f, -30f);
        public static readonly Vector3[] Sites = { new(0f, 0f, 20f), new(12f, 0f, 45f), new(-12f, 0f, 70f) };

        [MenuItem("BeatCatch/Beat Melee/Build Test Field")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Scenes/Test")) AssetDatabase.CreateFolder("Assets/_Project/Scenes", "Test");
            if (!AssetDatabase.CopyAsset(FieldScene, TestScene)) throw new System.Exception("Could not copy " + FieldScene + " to " + TestScene);
            var scene = EditorSceneManager.OpenScene(TestScene, OpenSceneMode.Single);

            foreach (var n in new[] { "Island", "Road", "TestGround" })
            {
                var old = GameObject.Find(n);
                if (old != null) Object.DestroyImmediate(old);
            }
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "TestGround";
            ground.transform.SetPositionAndRotation(new Vector3(0f, -0.5f, 0f), Quaternion.identity);
            ground.transform.localScale = new Vector3(160f, 1f, 160f);
            var collider = ground.GetComponent<BoxCollider>();

            var ctrl = Object.FindAnyObjectByType<BeatBattleController>();
            if (ctrl == null) throw new System.Exception("No BeatBattleController in " + TestScene);
            var so = new SerializedObject(ctrl);
            var groundList = so.FindProperty("groundColliders");
            groundList.arraySize = 1;
            groundList.GetArrayElementAtIndex(0).objectReferenceValue = collider;
            so.FindProperty("blockerColliders").arraySize = 0;
            so.FindProperty("playerStart").vector3Value = Start;
            so.FindProperty("portal").vector3Value = Portal;
            var sites = so.FindProperty("encounterSites");
            sites.arraySize = Sites.Length;
            for (int i = 0; i < Sites.Length; i++) sites.GetArrayElementAtIndex(i).vector3Value = Sites[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"BeatTestFieldSetup: flat test field built at {TestScene}.");
        }
    }
}
