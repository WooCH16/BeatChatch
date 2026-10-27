using System.Collections.Generic;
using BeatCatch.Data;
using UnityEngine;

namespace BeatCatch.Field
{
    public sealed class MonsterSpawner : MonoBehaviour
    {
        [SerializeField] private MonsterDefinition[] candidates;
        [SerializeField] private Transform[] spawnPoints;
        private readonly List<MonsterActor> actors = new List<MonsterActor>();
        public IReadOnlyList<MonsterActor> Actors => actors;
        public void Spawn()
        {
            if (actors.Count != 0) return;
            MonsterSelection.Validate(candidates);
            if (spawnPoints == null || spawnPoints.Length == 0) throw new System.InvalidOperationException("Spawn points required.");
            foreach (var point in spawnPoints)
                if (point == null) throw new System.InvalidOperationException("Missing spawn point.");
            foreach (var definition in candidates)
                if (definition.Prefab.GetComponent<MonsterActor>() == null)
                    throw new System.InvalidOperationException("Monster prefab needs MonsterActor.");
            foreach (var point in spawnPoints)
            {
                var definition = MonsterSelection.Select(candidates, count => Random.Range(0, count));
                var instance = new MonsterInstance(definition, point.position);
                var actor = Instantiate(definition.Prefab, point.position, point.rotation, transform).GetComponent<MonsterActor>();
                actor.Initialize(instance);
                actors.Add(actor);
            }
        }
        public void SetFieldActive(bool value)
        { foreach (var actor in actors) if (actor != null) actor.SetFieldActive(value); }
    }
}
