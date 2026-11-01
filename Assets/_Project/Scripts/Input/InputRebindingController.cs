using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BeatCatch.Input
{
    public readonly struct RebindTarget
    {
        public string Id { get; }
        public string Label { get; }
        public string ActionPath { get; }
        public int BindingIndex { get; }
        public RebindTarget(string id, string label, string actionPath, int bindingIndex)
        { Id = id; Label = label; ActionPath = actionPath; BindingIndex = bindingIndex; }
    }

    public sealed class InputRebindingController : MonoBehaviour
    {
        [SerializeField] private GameInputReader reader;
        [SerializeField] private InputModeController modes;
        private static readonly IReadOnlyList<RebindTarget> targets = Array.AsReadOnly(new[] {
            new RebindTarget("field.move.up", "위로 이동", "Field/Move", 1),
            new RebindTarget("field.move.down", "아래로 이동", "Field/Move", 2),
            new RebindTarget("field.move.left", "왼쪽 이동", "Field/Move", 3),
            new RebindTarget("field.move.right", "오른쪽 이동", "Field/Move", 4),
            new RebindTarget("field.interact", "상호작용", "Field/Interact", 0),
            new RebindTarget("rhythm.beat", "왼쪽 레인", "Rhythm/Beat", 0),
            new RebindTarget("rhythm.laneJ", "가운데 레인", "Rhythm/LaneJ", 0),
            new RebindTarget("rhythm.capture", "오른쪽 레인 / 포획", "Rhythm/Capture", 0)
        });
        private InputActionRebindingExtensions.RebindingOperation operation;
        private InputMode previousMode;
        private bool accepted;
        private bool restoreOnEnable;
        private string completionStatus;
        public IReadOnlyList<RebindTarget> Targets => targets;
        public string Status { get; private set; } = "변경할 키를 선택하세요. Enter와 Esc는 메뉴 전용입니다.";
        public bool IsRebinding => operation != null;
        public event Action BindingsChanged;
        public event Action<string> StatusChanged;

        private void OnEnable()
        {
            if (!restoreOnEnable || reader == null || !reader.isActiveAndEnabled) return;
            restoreOnEnable = false;
            RestoreInput();
        }

        public string GetBindingDisplayString(string id)
        {
            if (!FindTarget(id, out var target) || reader == null) return "?";
            return Action(target).GetBindingDisplayString(target.BindingIndex);
        }

        public bool Begin(string id)
        {
            if (IsRebinding || !isActiveAndEnabled || reader == null || modes == null ||
                !FindTarget(id, out var target)) return false;
            if (reader.Mode != InputMode.UI) return Fail("일시정지 또는 설정 메뉴에서 키를 변경하세요.");
            previousMode = reader.Mode;
            reader.ApplyMode(InputMode.Disabled);
            modes.RequestMode(InputMode.Disabled);
            accepted = false;
            completionStatus = "키 변경을 취소했습니다.";
            try
            {
                operation = Action(target).PerformInteractiveRebinding(target.BindingIndex)
                    .WithExpectedControlType("Key")
                    .WithControlsHavingToMatchPath("<Keyboard>/*")
                    .WithCancelingThrough("<Keyboard>/escape")
                    .OnApplyBinding((_, path) => {
                        accepted = Apply(target, path, out completionStatus);
                    })
                    .OnComplete(_ => Finish(true))
                    .OnCancel(_ => Finish(false));
                SetStatus(target.Label + ": 새 키를 누르세요. Esc로 취소합니다.");
                operation.Start();
                return true;
            }
            catch (Exception)
            {
                completionStatus = "키 변경을 시작하지 못했습니다.";
                Finish(false);
                return false;
            }
        }

        public void Cancel()
        { if (operation != null) operation.Cancel(); }

        private void Finish(bool completed)
        {
            var finished = operation;
            operation = null;
            finished?.Dispose();
            if (reader != null && reader.isActiveAndEnabled) RestoreInput();
            else restoreOnEnable = true;
            SetStatus(completed ? completionStatus : "키 변경을 취소했습니다.");
            if (completed && accepted) BindingsChanged?.Invoke();
        }

        private void RestoreInput()
        {
            reader.ApplyMode(previousMode);
            if (modes != null && modes.isActiveAndEnabled) modes.RequestMode(previousMode);
        }

        private void OnDisable() { Cancel(); }
        private void OnDestroy() { Cancel(); }

        public bool TryApply(string id, string path)
        {
            if (IsRebinding || reader == null || !FindTarget(id, out var target)) return false;
            bool changed = Apply(target, path, out var message);
            SetStatus(message);
            if (changed) BindingsChanged?.Invoke();
            return changed;
        }

        private bool Apply(RebindTarget target, string path, out string message)
        {
            if (!CanonicalKey(path, out string canonical, out message)) return false;
            foreach (var other in targets)
            {
                if (other.Id == target.Id || MapName(other) != MapName(target)) continue;
                if (string.Equals(Action(other).bindings[other.BindingIndex].effectivePath, canonical,
                    StringComparison.OrdinalIgnoreCase))
                { message = other.Label + "에서 이미 사용 중인 키입니다."; return false; }
            }
            Action(target).ApplyBindingOverride(target.BindingIndex, canonical);
            message = target.Label + ": " + GetBindingDisplayString(target.Id) + "로 변경했습니다.";
            return true;
        }

        public void ResetDefaults()
        {
            if (IsRebinding || reader == null) return;
            ClearTargets();
            SetStatus("기본 키로 복원했습니다.");
            BindingsChanged?.Invoke();
        }

        public string ExportOverrides()
        {
            if (reader == null) return "{\"bindings\":[]}";
            string json = reader.Actions.asset.SaveBindingOverridesAsJson();
            return string.IsNullOrWhiteSpace(json) ? "{\"bindings\":[]}" : json;
        }

        // Validate the complete candidate before touching live bindings. Loading never requests a save.
        public bool ImportOverrides(string json)
        {
            if (IsRebinding || reader == null) return false;
            try
            {
                if (json != null && json.Length > 32768) return Fail("저장된 키 설정이 너무 큽니다.");
                var paths = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var target in targets) paths.Add(target.Id, Action(target).bindings[target.BindingIndex].path);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    JObject root;
                    using (var text = new StringReader(json))
                    using (var parser = new JsonTextReader(text) { MaxDepth = 6, DateParseHandling = DateParseHandling.None })
                    {
                        root = JObject.Load(parser, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                        if (parser.Read()) return Fail("키 설정 JSON 뒤에 불필요한 데이터가 있습니다.");
                    }
                    if (!PropertiesAllowed(root, "bindings") || !(root["bindings"] is JArray entries) || entries.Count > targets.Count)
                        return Fail("키 설정 JSON 형식이 올바르지 않습니다.");
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var token in entries)
                    {
                        if (!(token is JObject entry) || !PropertiesAllowed(entry, "action", "id", "path", "interactions", "processors") ||
                            entry["id"]?.Type != JTokenType.String || !Guid.TryParse((string)entry["id"], out Guid bindingId))
                            return Fail("알 수 없는 키 설정 항목입니다.");
                        // Pre-three-lane rhythm bindings are deliberately retired; keep other saved settings.
                        if ((bindingId == new Guid("29f39c30-8eff-498f-b3fe-011da9b2b909") && (string)entry["action"] == "Rhythm/Beat") ||
                            (bindingId == new Guid("c57a26d9-148c-4a12-adfc-1625ae06cfce") && (string)entry["action"] == "Rhythm/Capture"))
                            continue;
                        bool found = false;
                        foreach (var target in targets)
                        {
                            if (Action(target).bindings[target.BindingIndex].id != bindingId) continue;
                            if (!seen.Add(target.Id) || entry["action"]?.Type != JTokenType.String ||
                                (string)entry["action"] != target.ActionPath || !Unset(entry["processors"]) || !Unset(entry["interactions"]) ||
                                entry["path"]?.Type != JTokenType.String)
                                return Fail("허용되지 않은 키 설정 또는 중복 항목입니다.");
                            if (!CanonicalKey((string)entry["path"], out var canonical, out var message)) return Fail(message);
                            paths[target.Id] = canonical;
                            found = true;
                            break;
                        }
                        if (!found) return Fail("현재 입력 에셋에 없는 키 설정입니다.");
                    }
                }
                for (int i = 0; i < targets.Count; i++)
                    for (int j = i + 1; j < targets.Count; j++)
                        if (MapName(targets[i]) == MapName(targets[j]) &&
                            string.Equals(paths[targets[i].Id], paths[targets[j].Id], StringComparison.OrdinalIgnoreCase))
                            return Fail("같은 입력 맵에 중복된 키가 저장되어 있습니다.");

                string backup = ExportOverrides();
                try
                {
                    ClearTargets();
                    foreach (var target in targets)
                        if (paths[target.Id] != Action(target).bindings[target.BindingIndex].path)
                            Action(target).ApplyBindingOverride(target.BindingIndex, paths[target.Id]);
                }
                catch
                {
                    reader.Actions.asset.LoadBindingOverridesFromJson(backup);
                    throw;
                }
                SetStatus("저장된 키 설정을 불러왔습니다.");
                return true;
            }
            catch (Exception) { return Fail("저장된 키 설정을 읽을 수 없습니다. 기존 설정을 유지합니다."); }
        }

        private InputAction Action(RebindTarget target) => reader.Actions.asset.FindAction(target.ActionPath, true);
        private static string MapName(RebindTarget target) => target.ActionPath.Split('/')[0];
        private static bool FindTarget(string id, out RebindTarget result)
        {
            foreach (var target in targets) if (target.Id == id) { result = target; return true; }
            result = default;
            return false;
        }
        private void ClearTargets()
        { foreach (var target in targets) Action(target).RemoveBindingOverride(target.BindingIndex); }
        private static bool PropertiesAllowed(JObject value, params string[] names)
        {
            foreach (var property in value.Properties())
                if (Array.IndexOf(names, property.Name) < 0) return false;
            return true;
        }
        private static bool Unset(JToken value) => value == null || value.Type == JTokenType.Null ||
            (value.Type == JTokenType.String && ((string)value == "null" || (string)value == ""));
        private static bool CanonicalKey(string path, out string canonical, out string message)
        {
            canonical = null;
            message = "키보드의 단일 키만 지정할 수 있습니다.";
            const string prefix = "<Keyboard>/";
            if (string.IsNullOrWhiteSpace(path) || !path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
            string name = path.Substring(prefix.Length);
            var layout = InputSystem.LoadLayout("Keyboard");
            foreach (var control in layout.controls)
            {
                if (control.layout.ToString() != "Key" || !string.Equals(control.name.ToString(), name, StringComparison.OrdinalIgnoreCase)) continue;
                string key = control.name.ToString();
                if (key == "enter" || key == "numpadEnter" || key == "escape")
                { message = "Enter와 Esc는 메뉴 전용 키이므로 변경할 수 없습니다."; return false; }
                canonical = prefix + key;
                message = null;
                return true;
            }
            return false;
        }
        private bool Fail(string message) { SetStatus(message); return false; }
        private void SetStatus(string message) { Status = message; StatusChanged?.Invoke(message); }
    }
}
