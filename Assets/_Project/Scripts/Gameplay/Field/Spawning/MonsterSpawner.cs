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
        private readonly List<float> respawnRemaining = new List<float>();
        private bool fieldActive;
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
            var remaining = new List<MonsterDefinition>(candidates);
            foreach (var point in spawnPoints)
            {
                // Draw without replacement so every species appears before a new batch begins.
                if (remaining.Count == 0) remaining.AddRange(candidates);
                int index = Random.Range(0, remaining.Count);
                var definition = remaining[index];
                remaining.RemoveAt(index);
                var instance = new MonsterInstance(definition, point.position);
                var actor = Instantiate(definition.Prefab, point.position, point.rotation, transform).GetComponent<MonsterActor>();
                actor.Initialize(instance);
                actors.Add(actor);
                respawnRemaining.Add(0);
            }
        }
        public void ScheduleRespawn(MonsterActor actor)
        {
            int index = actors.IndexOf(actor);
            if (index < 0 || actor.Instance.State != MonsterState.Captured || respawnRemaining[index] > 0) return;
            actor.gameObject.SetActive(false);
            respawnRemaining[index] = Random.Range(10f, 20f);
        }
        private void Update()
        {
            if (!fieldActive) return;
            for (int i = 0; i < actors.Count; i++)
            {
                if (respawnRemaining[i] <= 0) continue;
                respawnRemaining[i] -= Time.deltaTime;
                if (respawnRemaining[i] > 0) continue;
                var previous = actors[i];
                var point = spawnPoints[i];
                var definition = previous.Definition;
                var actor = Instantiate(definition.Prefab, point.position, point.rotation, transform).GetComponent<MonsterActor>();
                actor.Initialize(new MonsterInstance(definition, point.position));
                actors[i] = actor;
                respawnRemaining[i] = 0;
                Destroy(previous.gameObject);
            }
        }
        public void SetFieldActive(bool value)
        {
            fieldActive = value;
            foreach (var actor in actors) if (actor != null) actor.SetFieldActive(value);
        }
    }
}
