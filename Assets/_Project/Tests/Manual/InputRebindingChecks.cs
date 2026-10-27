using System;
using System.Reflection;
using BeatCatch.Input;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BeatCatch.Tests.Manual
{
    public static class InputRebindingChecks
    {
        // Uses an inactive owned fixture, so production input, mode and save subscribers are untouched.
        public static string RunAll()
        {
            int count = 0;
            var fixture = new GameObject("InputRebindingChecks_OwnedFixture");
            fixture.SetActive(false);
            var reader = fixture.AddComponent<GameInputReader>();
            var controller = fixture.AddComponent<InputRebindingController>();
            typeof(InputRebindingController).GetField("reader", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(controller, reader);
            var asset = reader.Actions.asset;
            int notifications = 0;
            controller.BindingsChanged += () => notifications++;
            try
            {
                Check(controller.Targets.Count == 7, "seven rebindable gameplay targets", ref count);
                Check(controller.TryApply("rhythm.beat", "<Keyboard>/q"), "valid keyboard override", ref count);
                Check(Path(asset, "Rhythm/Beat", 0) == "<Keyboard>/q", "applied effective key", ref count);
                string saved = controller.ExportOverrides();
                Check(!controller.TryApply("rhythm.capture", "<Keyboard>/q"), "same-map conflict rejected", ref count);
                Check(!controller.TryApply("rhythm.beat", "<Keyboard>/enter"), "Enter reserved", ref count);
                Check(!controller.TryApply("rhythm.beat", "<Keyboard>/escape"), "Escape reserved", ref count);
                Check(!controller.TryApply("rhythm.beat", "<Mouse>/leftButton"), "mouse rejected", ref count);
                Check(!controller.TryApply("rhythm.beat", "<Keyboard>/anyKey"), "synthetic anyKey rejected", ref count);
                Check(!controller.TryApply("rhythm.beat", "<Keyboard>/notAKey"), "nonexistent key rejected", ref count);
                Check(notifications == 1, "rejects do not request saving", ref count);
                Check(controller.TryApply("field.interact", "<Keyboard>/q"), "exclusive maps may share key", ref count);
                controller.ResetDefaults();
                Check(Path(asset, "Rhythm/Beat", 0) == "<Keyboard>/z" && Path(asset, "Field/Interact", 0) == "<Keyboard>/e",
                    "default reset", ref count);
                int beforeLoad = notifications;
                Check(controller.ImportOverrides(saved), "round-trip import", ref count);
                Check(notifications == beforeLoad, "load does not request saving", ref count);
                Check(Path(asset, "Rhythm/Beat", 0) == "<Keyboard>/q", "round-trip restores effective key", ref count);
                Reject(controller, saved, root => ((JObject)((JArray)root["bindings"])[0])["path"] = "<Keyboard>/enter",
                    "reserved key import", ref count);
                Reject(controller, saved, root => ((JObject)((JArray)root["bindings"])[0])["path"] = "<Keyboard>/x",
                    "same-map conflict import", ref count);
                Reject(controller, saved, root => ((JObject)((JArray)root["bindings"])[0])["processors"] = "scale(factor=2)",
                    "processor override import", ref count);
                Reject(controller, saved, root => ((JObject)((JArray)root["bindings"])[0])["interactions"] = "hold",
                    "interaction override import", ref count);
                Reject(controller, saved, root => ((JObject)((JArray)root["bindings"])[0])["id"] = Guid.NewGuid().ToString(),
                    "unknown binding ID", ref count);
                Reject(controller, saved, root => ((JObject)((JArray)root["bindings"])[0])["action"] = "UI/Submit",
                    "fixed UI action import", ref count);
                Reject(controller, saved, root => root["extra"] = true, "unknown property import", ref count);
                Reject(controller, saved, root => ((JArray)root["bindings"]).Add(((JArray)root["bindings"])[0].DeepClone()),
                    "duplicate binding import", ref count);
                Check(!controller.ImportOverrides("{bad json"), "malformed JSON rejected", ref count);
                Check(controller.ExportOverrides() == saved, "rejected imports leave existing overrides intact", ref count);
                Check(asset.FindAction("UI/Submit").bindings.Count == 1 &&
                    Path(asset, "UI/Submit", 0) == "<Keyboard>/enter", "UI Enter remains fixed", ref count);
                Check(notifications == beforeLoad, "all rejected loads leave save notifications unchanged", ref count);
                return count + " input rebinding checks passed (targets, keyboard validation, conflicts, strict import, defaults).";
            }
            finally
            {
                controller.Cancel();
                asset.Disable();
                UnityEngine.Object.DestroyImmediate(fixture);
                // Never-activated MonoBehaviours may not receive OnDestroy in Edit Mode.
                if (asset != null) UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        private static string Path(InputActionAsset asset, string action, int index) =>
            asset.FindAction(action, true).bindings[index].effectivePath;
        private static void Reject(InputRebindingController controller, string valid, Action<JObject> change,
            string label, ref int count)
        {
            var json = JObject.Parse(valid);
            change(json);
            Check(!controller.ImportOverrides(json.ToString()), label, ref count);
            Check(controller.ExportOverrides() == valid, label + " preserves current bindings", ref count);
        }
        private static void Check(bool condition, string label, ref int count)
        {
            if (!condition) throw new InvalidOperationException("Input rebinding check failed: " + label);
            count++;
        }
    }
}
