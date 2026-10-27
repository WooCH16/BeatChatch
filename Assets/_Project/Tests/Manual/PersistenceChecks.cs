using System;
using System.IO;
using System.Reflection;
using BeatCatch.Data;
using BeatCatch.Persistence;
using UnityEngine;

namespace BeatCatch.Tests.Manual
{
    public static class PersistenceChecks
    {
        private static int checks;

        public static string RunAll()
        {
            checks = 0;
            string ownedRoot = Path.Combine(Path.GetTempPath(), "BeatCatchPersistenceChecks-" + Guid.NewGuid().ToString("N"));
            var prefab = new GameObject("PersistenceChecks_OwnedPrefab");
            var definition = ScriptableObject.CreateInstance<MonsterDefinition>();
            Set(definition, "definitionId", "persistence-validation");
            Set(definition, "displayName", "Persistence Validation");
            Set(definition, "prefab", prefab);
            Directory.CreateDirectory(ownedRoot);
            try
            {
                var definitions = new[] { definition };
                RoundTrip(Path.Combine(ownedRoot, "round-trip"), definitions);
                Retry(Path.Combine(ownedRoot, "retry"), definitions);
                Backup(Path.Combine(ownedRoot, "backup"), definitions);
                MissingKey(Path.Combine(ownedRoot, "missing-key"), definitions);
                WrongKey(Path.Combine(ownedRoot, "wrong-key"), definitions);
                InvalidPayloads(ownedRoot, definitions);
                return checks + " persistence checks passed (encrypted roundtrip, settings, duplicate protection, retry, backup, corrupt/version/key rejection).";
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(definition);
                UnityEngine.Object.DestroyImmediate(prefab);
                string resolved = Path.GetFullPath(ownedRoot);
                string temp = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (Path.GetDirectoryName(resolved) != temp || !Path.GetFileName(resolved).StartsWith("BeatCatchPersistenceChecks-", StringComparison.Ordinal))
                    throw new InvalidOperationException("Refusing to remove a directory outside this test's owned temporary root.");
                if (Directory.Exists(resolved)) Directory.Delete(resolved, true);
            }
        }

        private static MonsterInstance Captured(MonsterDefinition definition, double gauge = 34.8)
        {
            var instance = new MonsterInstance(definition, new Vector3(1.25f, .05f, -2.5f));
            instance.TryEnterEncounter();
            instance.TryCapture(gauge, Math.Min(gauge, 100));
            return instance;
        }

        private static void RoundTrip(string directory, MonsterDefinition[] definitions)
        {
            var store = new GameSaveStore(directory, definitions);
            Check(store.Load() && !store.IsReadOnly, "absent file starts fresh");
            Check(store.Data.monsters.Count == 0 && store.Data.masterVolume == 1 && store.Data.inputOffsetMs == 0, "fresh defaults");
            Check(!File.Exists(store.SavePath) && !File.Exists(store.KeyPath), "load fresh does not write");
            var first = Captured(definitions[0]);
            var second = Captured(definitions[0], 130);
            Check(store.TryAddCapture(first), "first capture persisted");
            Check(store.WriteCount == 1, "one capture one file write");
            Check(!store.TryAddCapture(first) && store.WriteCount == 1, "duplicate callback does not rewrite");
            Check(store.TryAddCapture(second) && store.WriteCount == 2, "same species separate instance persisted");
            Check(new FileInfo(store.KeyPath).Length == 64, "local key length");
            byte[] encrypted = File.ReadAllBytes(store.SavePath);
            string raw = System.Text.Encoding.UTF8.GetString(encrypted);
            Check(!raw.Contains(first.InstanceId) && !raw.Contains(definitions[0].DefinitionId), "save payload is encrypted");
            const string overrides = "{\"bindings\":[{\"id\":\"validation-binding\",\"path\":\"<Keyboard>/q\",\"processors\":\"null\",\"interactions\":\"null\"}]}";
            Check(store.SaveSettings(.25f, -200, overrides), "settings lower offset endpoint saved");
            int writes = store.WriteCount;
            Check(store.SaveSettings(.25f, -200, overrides) && store.WriteCount == writes, "identical settings do not rewrite");
            Check(store.SaveSettings(.75f, 200, overrides), "settings upper offset endpoint saved");
            Check(!store.SaveSettings(.5f, 200.001, overrides), "offset outside range rejected");
            Check(!store.SaveSettings(float.NaN, 0, overrides), "invalid volume rejected");
            Check(!store.SaveSettings(.5f, 0, "{}"), "invalid override shape rejected");
            Check(store.Data.masterVolume == .75f && store.Data.inputOffsetMs == 200, "invalid settings preserve prior values");
            var restored = new GameSaveStore(directory, definitions);
            Check(restored.Load() && !restored.IsReadOnly, "restart loads authenticated save");
            Check(restored.Data.monsters.Count == 2, "restart restores both same-species individuals");
            var individual = restored.Data.monsters[0].Restore(definitions[0]);
            Check(individual.InstanceId == first.InstanceId && individual.DefinitionId == first.DefinitionId, "restart preserves both IDs");
            Check(individual.SpawnPosition == first.SpawnPosition && individual.State == MonsterState.Captured, "restart restores spawn and captured state");
            Check(individual.CaptureTimestampUtc == first.CaptureTimestampUtc && individual.CaptureTimestampUtc.Kind == DateTimeKind.Utc, "restart restores exact UTC timestamp");
            Check(individual.CaptureGauge == 34.8 && individual.CaptureChancePercent == 34.8 && individual.Rank == "B", "restart restores gauge chance rank");
            Check(restored.Data.monsters[1].Restore(definitions[0]).Rank == "S", "rank S restored");
            Check(restored.Data.masterVolume == .75f && restored.Data.inputOffsetMs == 200 && restored.Data.bindingOverridesJson == overrides, "restart restores settings and literal null override fields");
            Check(!restored.TryAddCapture(first) && restored.WriteCount == 0, "restart duplicate ID does not issue or rewrite");
            Check(Directory.GetFiles(directory, "*.tmp-*").Length == 0, "no own temporary save files remain");
            store.SaveSettings(.3f, 0, "");
            Check(!restored.SaveSettings(.4f, 0, "") && restored.IsReadOnly, "external file change prevents overwrite");
        }

        private static void Retry(string directory, MonsterDefinition[] definitions)
        {
            var store = new GameSaveStore(directory, definitions);
            store.Load();
            Directory.CreateDirectory(store.SavePath); // Owned directory deliberately blocks the final file move.
            var first = Captured(definitions[0]);
            Check(!store.TryAddCapture(first), "I/O failure reported");
            Check(store.Data.monsters.Count == 1 && !store.IsReadOnly && store.WriteCount == 0, "I/O failure retains unsaved session record");
            Check(!store.TryAddCapture(first) && store.Data.monsters.Count == 1, "failed save duplicate callback does not append");
            Directory.Delete(store.SavePath);
            Check(store.RetrySave() && store.WriteCount == 1, "retry saves pending capture once");
            Check(store.RetrySave() && store.WriteCount == 1, "clean retry does not write again");
            var restored = new GameSaveStore(directory, definitions);
            Check(restored.Load() && restored.Data.monsters.Count == 1, "retried capture survives restart");
        }

        private static void Backup(string directory, MonsterDefinition[] definitions)
        {
            var store = new GameSaveStore(directory, definitions);
            var first = Captured(definitions[0]);
            store.TryAddCapture(first);
            store.SaveSettings(.5f, 0, "");
            Check(File.Exists(store.BackupPath), "atomic replace keeps previous valid backup");
            byte[] corrupt = File.ReadAllBytes(store.SavePath);
            corrupt[30] ^= 1;
            File.WriteAllBytes(store.SavePath, corrupt);
            var recovered = new GameSaveStore(directory, definitions);
            Check(recovered.Load() && recovered.IsReadOnly, "valid backup displayed read-only after corruption");
            Check(recovered.Data.monsters.Count == 1 && recovered.Data.masterVolume == 1, "backup is previous valid snapshot");
            Check(recovered.Data.monsters[0].id == first.InstanceId, "backup preserves original capture ID");
            Check(!recovered.SaveSettings(.2f, 0, "") && !recovered.RetrySave(), "backup recovery cannot overwrite corrupt original");
            Check(Equal(File.ReadAllBytes(store.SavePath), corrupt), "corrupt original preserved byte-for-byte");
        }

        private static void MissingKey(string directory, MonsterDefinition[] definitions)
        {
            var store = new GameSaveStore(directory, definitions);
            store.TryAddCapture(Captured(definitions[0]));
            byte[] original = File.ReadAllBytes(store.SavePath);
            File.Delete(store.KeyPath);
            var rejected = new GameSaveStore(directory, definitions);
            Check(!rejected.Load() && rejected.IsReadOnly, "missing key rejects existing save");
            Check(!rejected.SaveSettings(.2f, 0, "") && !File.Exists(store.KeyPath), "missing key never regenerated over existing save");
            Check(Equal(original, File.ReadAllBytes(store.SavePath)), "missing key original save preserved");
        }

        private static void WrongKey(string directory, MonsterDefinition[] definitions)
        {
            var store = new GameSaveStore(directory, definitions);
            store.TryAddCapture(Captured(definitions[0]));
            byte[] original = File.ReadAllBytes(store.SavePath);
            File.WriteAllBytes(store.KeyPath, new byte[64]);
            var rejected = new GameSaveStore(directory, definitions);
            Check(!rejected.Load() && rejected.IsReadOnly, "wrong key fails authentication");
            Check(!rejected.TryAddCapture(Captured(definitions[0])) && rejected.WriteCount == 0, "wrong key cannot overwrite original");
            Check(Equal(original, File.ReadAllBytes(store.SavePath)), "wrong key original preserved");
        }

        private static void InvalidPayloads(string ownedRoot, MonsterDefinition[] definitions)
        {
            string[] names = { "schema", "input-version", "unknown-definition", "duplicate-id", "date", "chance", "rank", "settings" };
            for (int i = 0; i < names.Length; i++)
            {
                string directory = Path.Combine(ownedRoot, "invalid-" + names[i]);
                var store = new GameSaveStore(directory, definitions);
                store.TryAddCapture(Captured(definitions[0]));
                var data = store.Data;
                if (i == 0) data.schemaVersion = 999;
                else if (i == 1) data.inputAssetVersion = "future-input";
                else if (i == 2) data.monsters[0].definitionId = "unknown-species";
                else if (i == 3) data.monsters.Add(data.monsters[0]);
                else if (i == 4) data.monsters[0].dateUtc = "not-a-date";
                else if (i == 5) data.monsters[0].chance = 12;
                else if (i == 6) data.monsters[0].rank = "S";
                else data.inputOffsetMs = 201;
                byte[] key = File.ReadAllBytes(store.KeyPath);
                byte[] invalid;
                try { invalid = GameSaveCodec.Encrypt(JsonUtility.ToJson(data), key); }
                finally { Array.Clear(key, 0, key.Length); }
                File.WriteAllBytes(store.SavePath, invalid);
                var rejected = new GameSaveStore(directory, definitions);
                Check(!rejected.Load() && rejected.IsReadOnly, "authenticated invalid " + names[i] + " rejected");
                Check(!rejected.SaveSettings(.4f, 0, "") && Equal(invalid, File.ReadAllBytes(store.SavePath)), "invalid " + names[i] + " never auto-overwritten");
            }
        }

        private static void Set(MonsterDefinition definition, string field, object value) => typeof(MonsterDefinition).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(definition, value);
        private static bool Equal(byte[] first, byte[] second)
        { if (first.Length != second.Length) return false; for (int i = 0; i < first.Length; i++) if (first[i] != second[i]) return false; return true; }
        private static void Check(bool passed, string message)
        {
            if (!passed) throw new InvalidOperationException("Persistence check failed: " + message);
            checks++;
        }
    }
}
