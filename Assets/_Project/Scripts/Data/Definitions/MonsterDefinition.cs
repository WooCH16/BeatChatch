using System;
using UnityEngine;

namespace BeatCatch.Data
{
    [CreateAssetMenu(menuName = "BeatCatch/Monster Definition")]
    public sealed class MonsterDefinition : ScriptableObject
    {
        [SerializeField] private string definitionId;
        [SerializeField] private string displayName;
        [SerializeField] private string difficultyId = "validation-shared";
        [SerializeField] private string rhythmPatternId = "default-128";
        [SerializeField] private GameObject prefab;
        [SerializeField] private Color color = UnityEngine.Color.white;
        [SerializeField] private Sprite portrait;

        public string DefinitionId => definitionId;
        public string DisplayName => displayName;
        public string DifficultyId => difficultyId;
        public string RhythmPatternId => rhythmPatternId;
        public GameObject Prefab => prefab;
        public Color Color => color;
        public Sprite Portrait => portrait;

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(definitionId) || string.IsNullOrWhiteSpace(displayName) ||
                string.IsNullOrWhiteSpace(difficultyId) || string.IsNullOrWhiteSpace(rhythmPatternId) || prefab == null)
                throw new ArgumentException("Monster definition requires an ID, name, difficulty, rhythm pattern and prefab.");
            if (difficultyId != "validation-shared" || rhythmPatternId != "default-128")
                throw new InvalidOperationException("Only validation-shared difficulty and default-128 rhythm are supported until species profiles are assigned.");
        }
    }
}
