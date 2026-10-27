using System;
using BeatCatch.Audio;
using BeatCatch.Input;
using BeatCatch.Rhythm;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeatCatch.EditorTools
{
    public static class DemoAudioBuilder
    {
        public const string Bootstrap = "Assets/_Project/Scenes/Bootstrap/GameplayValidation.unity";
        private const string Folder = "Assets/_Project/Audio/Demo/";
        [MenuItem("BeatCatch/Demo/Apply Audio")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before applying demo audio.");
            var scene = SceneManager.GetSceneByPath(Bootstrap);
            if (scene.IsValid() && scene.isLoaded && scene.isDirty)
                throw new InvalidOperationException("Save or discard the current bootstrap scene changes before applying demo audio.");
            foreach (string name in new[] { "BeatGarden_128BPM", "Call", "FinalReady", "CaptureSignal", "Input", "UI", "Success", "Failure", "Miss" })
            {
                string path = Folder + name + ".wav";
                AssetDatabase.ImportAsset(path);
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) throw new InvalidOperationException("Missing audio: " + path);
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                importer.loadInBackground = false; importer.SaveAndReimport();
            }
            var originalSetup = EditorSceneManager.GetSceneManagerSetup();
            bool opened = !scene.IsValid() || !scene.isLoaded;
            try
            {
                if (opened) scene = EditorSceneManager.OpenScene(Bootstrap, OpenSceneMode.Additive);
                ApplyToScene(scene);
            }
            finally
            {
                if (opened) EditorSceneManager.RestoreSceneManagerSetup(originalSetup);
            }
            Debug.Log("Demo audio applied: original 128 BPM music, DSP Call / X signals and UI / gameplay feedback.");
        }
        private static void ApplyToScene(Scene scene)
        {
            var player = Find<RhythmAudioPlayer>(scene);
            var clock = Find<RhythmClock>(scene);
            var judgement = Find<RhythmJudgementController>(scene);
            var input = Find<GameInputReader>(scene);
            var director = player.GetComponent<DemoSoundDirector>();
            if (director == null) director = Undo.AddComponent<DemoSoundDirector>(player.gameObject);
            var serialized = new SerializedObject(director);
            Reference(serialized, "clock", clock); Reference(serialized, "judgement", judgement); Reference(serialized, "input", input);
            string[] fields = { "call", "finalReady", "captureSignal", "inputSound", "ui", "success", "failure", "miss" };
            string[] clips = { "Call", "FinalReady", "CaptureSignal", "Input", "UI", "Success", "Failure", "Miss" };
            for (int i = 0; i < fields.Length; i++) Reference(serialized, fields[i], Clip(clips[i]));
            serialized.ApplyModifiedProperties();
            var music = new SerializedObject(player);
            Reference(music, "clip", Clip("BeatGarden_128BPM")); music.ApplyModifiedProperties();
            Undo.RecordObject(player.GetComponent<AudioSource>(), "Demo music balance");
            player.GetComponent<AudioSource>().volume = .65f;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }
        private static AudioClip Clip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + name + ".wav");
            if (clip == null) throw new InvalidOperationException("Missing imported clip " + name);
            return clip;
        }
        private static void Reference(SerializedObject obj, string field, UnityEngine.Object value)
        { obj.FindProperty(field).objectReferenceValue = value; }
        private static T Find<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            { var component = root.GetComponentInChildren<T>(true); if (component != null) return component; }
            throw new InvalidOperationException("Missing bootstrap component " + typeof(T).Name);
        }
    }
}
