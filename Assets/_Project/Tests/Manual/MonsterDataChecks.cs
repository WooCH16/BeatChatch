using System;
using System.Reflection;
using BeatCatch.Data;
using BeatCatch.Field;
using UnityEngine;

namespace BeatCatch.Tests.Manual
{
    public static class MonsterDataChecks
    {
        private static int checks;

        public static string RunAll()
        {
            checks = 0;
            var randomState = UnityEngine.Random.state;
            var definitions = new MonsterDefinition[3];
            var prefab = new GameObject("MonsterDataChecks_OwnedPrefab");
            try
            {
                for (int i = 0; i < definitions.Length; i++)
                {
                    definitions[i] = ScriptableObject.CreateInstance<MonsterDefinition>();
                    Set(definitions[i], "definitionId", "validation-" + i);
                    Set(definitions[i], "displayName", "Validation " + i);
                    Set(definitions[i], "prefab", prefab);
                }
                DefinitionValidation(definitions, prefab);
                Selection(definitions, randomState);
                Instances(definitions[0]);
                return checks + " monster data checks passed (definitions, selection, independent instances, capture identity).";
            }
            finally
            {
                UnityEngine.Random.state = randomState;
                foreach (var definition in definitions)
                    if (definition != null) UnityEngine.Object.DestroyImmediate(definition);
                UnityEngine.Object.DestroyImmediate(prefab);
            }
        }

        private static void DefinitionValidation(MonsterDefinition[] definitions, GameObject prefab)
        {
            var definition = definitions[0];
            definition.Validate();
            Check(definition.DifficultyId == "validation-shared", "difficulty remains deferred shared validation profile");
            Check(definition.RhythmPatternId == "default-128", "default validation pattern");
            foreach (string field in new[] { "definitionId", "displayName", "difficultyId", "rhythmPatternId" })
            {
                object previous = Get(definition, field);
                Set(definition, field, " ");
                Reject(delegate { definition.Validate(); }, "missing " + field);
                Set(definition, field, previous);
            }
            Set(definition, "prefab", null);
            Reject(delegate { definition.Validate(); }, "missing prefab");
            Set(definition, "prefab", prefab);
            foreach (string field in new[] { "difficultyId", "rhythmPatternId" })
            {
                object previous = Get(definition, field);
                Set(definition, field, "not-supported");
                bool rejected = false;
                try { definition.Validate(); }
                catch (InvalidOperationException) { rejected = true; }
                Check(rejected, "unsupported profile " + field);
                Set(definition, field, previous);
            }
            Reject(delegate { MonsterSelection.Validate(null); }, "null candidate array");
            Reject(delegate { MonsterSelection.Validate(new MonsterDefinition[0]); }, "empty candidate array");
            Reject(delegate { MonsterSelection.Validate(new[] { definition, (MonsterDefinition)null }); }, "null candidate");
            Reject(delegate { MonsterSelection.Validate(new[] { definition, definition }); }, "duplicate object candidate");
            string secondId = definitions[1].DefinitionId;
            Set(definitions[1], "definitionId", definition.DefinitionId);
            Reject(delegate { MonsterSelection.Validate(definitions); }, "distinct objects with duplicate IDs");
            Set(definitions[1], "definitionId", secondId);
            MonsterSelection.Validate(definitions);
        }

        private static void Selection(MonsterDefinition[] definitions, UnityEngine.Random.State randomState)
        {
            int calls = 0;
            var first = MonsterSelection.Select(definitions, delegate(int count)
            {
                calls++;
                Check(count == 3, "chooser receives candidate count");
                return 0;
            });
            Check(ReferenceEquals(first, definitions[0]), "first candidate selectable");
            Check(calls == 1, "chooser called once");
            Check(ReferenceEquals(MonsterSelection.Select(definitions, count => count - 1), definitions[2]), "last candidate selectable");
            Reject(delegate { MonsterSelection.Select(definitions, null); }, "null chooser");
            Reject(delegate { MonsterSelection.Select(definitions, count => -1); }, "negative chooser index");
            Reject(delegate { MonsterSelection.Select(definitions, count => count); }, "upper-bound chooser index");
            var counts = new int[3];
            for (int i = 0; i < 300; i++)
            {
                int selectedIndex = i % 3;
                var selected = MonsterSelection.Select(definitions, count => selectedIndex);
                for (int n = 0; n < definitions.Length; n++) if (ReferenceEquals(selected, definitions[n])) counts[n]++;
            }
            for (int i = 0; i < counts.Length; i++) Check(counts[i] == 100, "uniform indices map without weighting " + i);
            UnityEngine.Random.state = randomState;
            float expected = UnityEngine.Random.value;
            UnityEngine.Random.state = randomState;
            MonsterSelection.Select(definitions, count => 1);
            Check(UnityEngine.Random.value == expected, "selection only uses supplied chooser");
        }

        private static void Instances(MonsterDefinition definition)
        {
            var first = new MonsterInstance(definition, new Vector3(1, 0, 2));
            var second = new MonsterInstance(definition, new Vector3(4, 0, 5));
            Guid id;
            Check(Guid.TryParse(first.InstanceId, out id), "instance ID is Guid");
            Check(first.InstanceId != second.InstanceId, "same species has unique individual IDs");
            Check(ReferenceEquals(first.Definition, second.Definition), "individuals share immutable definition reference");
            Check(first.DefinitionId == definition.DefinitionId, "definition ID retained");
            Check(first.SpawnPosition == new Vector3(1, 0, 2), "individual spawn position retained");
            Check(first.State == MonsterState.Field && second.State == MonsterState.Field, "initial field state");
            Check(!first.TryCapture(30, 30), "field state cannot be captured");
            Check(!first.ReturnToField(), "field return no duplicate transition");
            Check(first.TryEnterEncounter(), "field enters encounter");
            Check(!first.TryEnterEncounter(), "no duplicate encounter transition");
            Check(second.State == MonsterState.Field, "other individual unaffected by encounter");
            Check(first.ReturnToField(), "failed encounter returns field");
            Check(first.TryEnterEncounter(), "returned individual can re-encounter");
            Reject(delegate { first.TryCapture(double.NaN, 30); }, "invalid capture gauge");
            Reject(delegate { first.TryCapture(30, 101); }, "invalid capture chance");
            string originalId = first.InstanceId;
            string originalName = definition.DisplayName;
            Check(first.TryCapture(34.8, 34.8), "encounter captures");
            DateTime timestamp = first.CaptureTimestampUtc;
            Check(first.State == MonsterState.Captured, "captured state");
            Check(first.InstanceId == originalId && first.DefinitionId == definition.DefinitionId, "capture preserves individual and definition IDs");
            Check(first.CaptureGauge == 34.8 && first.CaptureChancePercent == 34.8, "capture records gauge and probability");
            Check(timestamp != default(DateTime) && timestamp.Kind == DateTimeKind.Utc, "capture timestamp UTC");
            Check(first.Rank == "B", "capture rank from gauge");
            Check(!first.TryCapture(130, 100), "captured instance cannot record second capture");
            Check(first.CaptureTimestampUtc == timestamp && first.CaptureGauge == 34.8, "repeated capture preserves original record");
            Check(!first.ReturnToField() && !first.TryEnterEncounter(), "captured individual cannot return or re-encounter");
            Check(second.State == MonsterState.Field, "same-species instance state remains independent");
            Check(definition.DisplayName == originalName && definition.DifficultyId == "validation-shared", "capture never mutates definition");
            Reject(delegate { new MonsterInstance(null, Vector3.zero); }, "null instance definition");
            Reject(delegate { new MonsterInstance(definition, new Vector3(float.NaN, 0, 0)); }, "invalid spawn position");
        }

        private static object Get(MonsterDefinition definition, string name) => typeof(MonsterDefinition).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(definition);
        private static void Set(MonsterDefinition definition, string name, object value) => typeof(MonsterDefinition).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(definition, value);
        private static void Reject(Action action, string name)
        {
            bool rejected = false;
            try { action(); }
            catch (ArgumentException) { rejected = true; }
            Check(rejected, name);
        }
        private static void Check(bool passed, string name)
        {
            if (!passed) throw new InvalidOperationException("Monster data check failed: " + name);
            checks++;
        }
    }
}
