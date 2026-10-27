using System;
using System.Collections.Generic;
using BeatCatch.Data;
using BeatCatch.Input;
using BeatCatch.Persistence;
using UnityEngine;

namespace BeatCatch.Inventory
{
    [DefaultExecutionOrder(-50)]
    public sealed class GameProgress : MonoBehaviour
    {
        [SerializeField] private MonsterDefinition[] definitions;
        [SerializeField] private InputRebindingController rebinding;
        [SerializeField] private RhythmInputBridge timing;
#if UNITY_EDITOR
        [SerializeField, HideInInspector] private string validationSaveDirectory;
#endif
        private readonly List<MonsterInstance> captured = new List<MonsterInstance>();
        public IReadOnlyList<MonsterInstance> Captured => captured;
        public GameSaveStore Store { get; private set; }
        public bool Ready { get; private set; }
        public string Error => Store == null ? "" : Store.Error;
        public bool IsReadOnly => Store != null && Store.IsReadOnly;
        public double OffsetMs => timing.UserOffsetSeconds * 1000;
        public event Action Changed;

        private void Start()
        {
            string directory = Application.persistentDataPath;
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(validationSaveDirectory)) directory = validationSaveDirectory;
#endif
            Store = new GameSaveStore(directory, definitions);
            Store.Load();
            foreach (var record in Store.Data.monsters)
            {
                var definition = Array.Find(definitions, value => value.DefinitionId == record.definitionId);
                captured.Add(record.Restore(definition));
            }
            AudioListener.volume = Store.Data.masterVolume;
            timing.UserOffsetSeconds = Store.Data.inputOffsetMs / 1000;
            if (!rebinding.ImportOverrides(Store.Data.bindingOverridesJson))
                Store.MarkReadOnly("저장된 입력 설정을 적용할 수 없습니다. 원본 저장을 보존합니다.");
            rebinding.BindingsChanged += SaveSettings;
            Ready = true;
            Changed?.Invoke();
        }
        private void OnDestroy()
        { if (rebinding != null) rebinding.BindingsChanged -= SaveSettings; }
        public void RecordCapture(MonsterInstance instance)
        {
            if (!Ready) throw new InvalidOperationException("Save data is not ready.");
            foreach (var value in captured) if (value.InstanceId == instance.InstanceId) return;
            captured.Add(instance);
            Store.TryAddCapture(instance);
            Changed?.Invoke();
        }
        public void SetVolume(float value)
        {
            if (!Ready) return;
            AudioListener.volume = Mathf.Clamp01(value);
            SaveSettings();
        }
        public void SetOffsetMs(float value)
        {
            if (!Ready) return;
            timing.UserOffsetSeconds = Mathf.Clamp(value, -200, 200) / 1000.0;
            SaveSettings();
        }
        private void SaveSettings()
        {
            if (!Ready) return;
            Store.SaveSettings(AudioListener.volume, OffsetMs, rebinding.ExportOverrides());
            Changed?.Invoke();
        }
        public void RetrySave() { if (Ready) { Store.RetrySave(); Changed?.Invoke(); } }
    }
}
