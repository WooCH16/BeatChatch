using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using BeatCatch.Data;
using BeatCatch.Field;
using UnityEngine;

namespace BeatCatch.Persistence
{
    public sealed class GameSaveStore
    {
        public GameSaveData Data { get; private set; } = new GameSaveData();
        public string Error { get; private set; } = "";
        public bool IsReadOnly { get; private set; }
        public int WriteCount { get; private set; }
        public string SavePath { get; }
        public string BackupPath { get; }
        public string KeyPath { get; }
        private readonly string directory;
        private readonly Dictionary<string, MonsterDefinition> definitions = new Dictionary<string, MonsterDefinition>(StringComparer.Ordinal);
        private bool loaded, dirty;
        private byte[] expectedMainHash, expectedKeyHash;

        [Serializable] private sealed class Overrides { public Binding[] bindings = null; }
        [Serializable] private sealed class Binding
        { public string action = null; public string id = null; public string path = null; public string interactions = null; public string processors = null; }

        public GameSaveStore(string directory, MonsterDefinition[] definitions)
        {
            if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentException("Save directory required.", nameof(directory));
            this.directory = Path.GetFullPath(directory);
            SavePath = Path.Combine(this.directory, "game-save.dat");
            BackupPath = SavePath + ".bak";
            KeyPath = Path.Combine(this.directory, "game-save.key");
            MonsterSelection.Validate(definitions);
            foreach (var definition in definitions) this.definitions.Add(definition.DefinitionId, definition);
        }

        // A validated backup may be displayed, but never silently replaces a damaged original.
        public bool Load()
        {
            if (loaded) return !IsReadOnly;
            loaded = true;
            byte[] key = null;
            try
            {
                bool mainExists = File.Exists(SavePath), backupExists = File.Exists(BackupPath);
                if (!mainExists && !backupExists)
                {
                    if (File.Exists(KeyPath))
                    { key = ReadKey(); expectedKeyHash = Hash(key); }
                    return true;
                }
                key = ReadKey();
                expectedKeyHash = Hash(key);
                if (mainExists)
                {
                    try
                    {
                        byte[] bytes = ReadBytes(SavePath);
                        Data = Decode(bytes, key);
                        expectedMainHash = Hash(bytes);
                        return true;
                    }
                    catch (Exception error) when (Recoverable(error)) { }
                }
                if (backupExists)
                {
                    try
                    {
                        Data = Decode(ReadBytes(BackupPath), key);
                        MarkReadOnly("Original save unavailable or invalid. Valid backup loaded read-only; original files preserved.");
                        return true;
                    }
                    catch (Exception error) when (Recoverable(error)) { }
                }
                MarkReadOnly("Save could not be validated. Original files preserved; saving disabled.");
                return false;
            }
            catch (Exception error) when (Recoverable(error))
            {
                MarkReadOnly("Save or local key could not be read. Original files preserved; saving disabled.");
                return false;
            }
            finally { if (key != null) Array.Clear(key, 0, key.Length); }
        }

        public void MarkReadOnly(string error)
        { IsReadOnly = true; Error = string.IsNullOrWhiteSpace(error) ? "Saving disabled to preserve existing data." : error; }

        public bool TryAddCapture(MonsterInstance instance)
        {
            if (!loaded) Load();
            CapturedMonsterRecord record;
            try
            {
                record = CapturedMonsterRecord.FromInstance(instance);
                MonsterDefinition definition;
                if (!definitions.TryGetValue(record.definitionId, out definition) || definition != instance.Definition)
                    throw new ArgumentException("Capture definition is not registered.");
            }
            catch (Exception error) when (Recoverable(error)) { Error = "Capture record is invalid; it was not saved."; return false; }
            Guid candidateId = Guid.Parse(record.id);
            foreach (var existing in Data.monsters) if (Guid.Parse(existing.id) == candidateId) return false;
            Data.monsters.Add(record);
            dirty = true;
            return Persist();
        }

        public bool SaveSettings(float volume, double offsetMs, string overrideJson)
        {
            if (!loaded) Load();
            try { ValidateSettings(volume, offsetMs, overrideJson); }
            catch (Exception error) when (Recoverable(error)) { Error = "Settings are invalid; previous settings preserved."; return false; }
            if (Data.masterVolume == volume && Data.inputOffsetMs == offsetMs && Data.bindingOverridesJson == overrideJson)
                return dirty ? Persist() : !IsReadOnly;
            Data.masterVolume = volume; Data.inputOffsetMs = offsetMs; Data.bindingOverridesJson = overrideJson;
            dirty = true;
            return Persist();
        }

        public bool RetrySave()
        {
            if (!loaded) Load();
            return dirty ? Persist() : !IsReadOnly;
        }

        private bool Persist()
        {
            if (IsReadOnly) return false;
            byte[] key = null;
            string temporary = null;
            try
            {
                ValidateData(Data);
                if (!Unchanged(SavePath, expectedMainHash) || (expectedMainHash == null && File.Exists(BackupPath)))
                { MarkReadOnly("Save files changed externally. Files preserved; reload before saving."); return false; }
                Directory.CreateDirectory(directory);
                if (File.Exists(KeyPath))
                {
                    key = ReadKey();
                    if (expectedKeyHash != null && !Equal(Hash(key), expectedKeyHash))
                    { MarkReadOnly("Local key changed. Existing files preserved; saving disabled."); return false; }
                }
                else
                {
                    if (expectedKeyHash != null || expectedMainHash != null)
                    { MarkReadOnly("Local key missing. Existing files preserved; saving disabled."); return false; }
                    key = new byte[64];
                    using (var random = RandomNumberGenerator.Create()) random.GetBytes(key);
                    using (var stream = new FileStream(KeyPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    { stream.Write(key, 0, key.Length); stream.Flush(true); }
                }
                expectedKeyHash = Hash(key);
                byte[] bytes = GameSaveCodec.Encrypt(JsonUtility.ToJson(Data), key);
                temporary = SavePath + ".tmp-" + Guid.NewGuid().ToString("N");
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
                if (File.Exists(SavePath)) File.Replace(temporary, SavePath, BackupPath);
                else File.Move(temporary, SavePath);
                temporary = null;
                expectedMainHash = Hash(bytes);
                dirty = false; Error = ""; WriteCount++;
                return true;
            }
            catch (Exception error) when (Recoverable(error))
            { Error = "Save failed. Current session data retained; retry saving when storage is available."; return false; }
            finally
            {
                if (key != null) Array.Clear(key, 0, key.Length);
                if (temporary != null)
                    try { if (File.Exists(temporary)) File.Delete(temporary); }
                    catch (Exception error) when (Recoverable(error)) { }
            }
        }

        private GameSaveData Decode(byte[] bytes, byte[] key)
        {
            string json = GameSaveCodec.Decrypt(bytes, key);
            // JsonUtility can supply field defaults for omitted fields; version markers are mandatory.
            if (!json.Contains("\"schemaVersion\"") || !json.Contains("\"inputAssetVersion\"") ||
                !json.Contains("\"monsters\"") || !json.Contains("\"masterVolume\"") ||
                !json.Contains("\"inputOffsetMs\"") || !json.Contains("\"bindingOverridesJson\""))
                throw new InvalidDataException("Incomplete save data.");
            var data = JsonUtility.FromJson<GameSaveData>(json);
            ValidateData(data);
            return data;
        }

        private void ValidateData(GameSaveData data)
        {
            if (data == null || data.schemaVersion != 1 || data.inputAssetVersion != "game-input-v1" || data.monsters == null)
                throw new InvalidDataException("Unknown or incomplete save version.");
            ValidateSettings(data.masterVolume, data.inputOffsetMs, data.bindingOverridesJson);
            if (data.monsters.Count > 100000) throw new InvalidDataException("Too many capture records.");
            var ids = new HashSet<Guid>();
            foreach (var record in data.monsters)
            {
                MonsterDefinition definition;
                Guid id;
                if (record == null || !Guid.TryParse(record.id, out id) || !ids.Add(id) || !definitions.TryGetValue(record.definitionId ?? "", out definition))
                    throw new InvalidDataException("Duplicate individual or unknown monster definition.");
                record.Restore(definition);
            }
        }

        private static void ValidateSettings(float volume, double offsetMs, string overrideJson)
        {
            if (float.IsNaN(volume) || float.IsInfinity(volume) || volume < 0 || volume > 1 ||
                double.IsNaN(offsetMs) || double.IsInfinity(offsetMs) || offsetMs < -200 || offsetMs > 200 || overrideJson == null || overrideJson.Length > 262144)
                throw new ArgumentException("Volume, offset or override data invalid.");
            if (overrideJson.Length == 0) return;
            string trimmed = overrideJson.Trim();
            if (!trimmed.StartsWith("{", StringComparison.Ordinal) || !trimmed.EndsWith("}", StringComparison.Ordinal))
                throw new ArgumentException("Override JSON object required.");
            var overrides = JsonUtility.FromJson<Overrides>(trimmed);
            if (overrides == null || overrides.bindings == null || overrides.bindings.Length > 256)
                throw new ArgumentException("Override binding array required.");
            foreach (var binding in overrides.bindings)
                if (binding == null || string.IsNullOrWhiteSpace(binding.id)) throw new ArgumentException("Override binding ID required.");
            // Exact binding IDs, keyboard controls, reserved keys and conflicts are checked by InputRebindingController.
        }

        private byte[] ReadKey()
        {
            if (!File.Exists(KeyPath) || new FileInfo(KeyPath).Length != 64) throw new InvalidDataException("Local save key missing or invalid.");
            return File.ReadAllBytes(KeyPath);
        }
        private static byte[] ReadBytes(string path)
        {
            long length = new FileInfo(path).Length;
            if (length < 1 || length > GameSaveCodec.MaxBytes) throw new InvalidDataException("Invalid save size.");
            return File.ReadAllBytes(path);
        }
        private static bool Unchanged(string path, byte[] expected)
        { return expected == null ? !File.Exists(path) : File.Exists(path) && Equal(Hash(ReadBytes(path)), expected); }
        private static byte[] Hash(byte[] bytes) { using (var sha = SHA256.Create()) return sha.ComputeHash(bytes); }
        private static bool Equal(byte[] a, byte[] b)
        { if (a.Length != b.Length) return false; int difference = 0; for (int i = 0; i < a.Length; i++) difference |= a[i] ^ b[i]; return difference == 0; }
        private static bool Recoverable(Exception error) => error is InvalidDataException || error is IOException || error is UnauthorizedAccessException ||
            error is System.Security.SecurityException || error is CryptographicException || error is ArgumentException ||
            error is InvalidOperationException || error is NotSupportedException || error is FormatException;
    }
}
