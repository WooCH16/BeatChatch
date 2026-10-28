using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BeatCatch.Data;
using BeatCatch.Field;
using UnityEngine;

namespace BeatCatch.Tests.Manual
{
    public static class MonsterSpawnChecks
    {
        public static string RunAll(MonsterDefinition[] definitions)
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Run spawn checks in Play Mode.");
            MonsterSelection.Validate(definitions);
            int checks = 0;
            var random = UnityEngine.Random.state;
            var orders = new HashSet<string>();
            try
            {
                for (int seed = 0; seed < 64; seed++)
                {
                    UnityEngine.Random.InitState(seed);
                    orders.Add(RunCase(definitions, definitions.Length, ref checks));
                }
                Check(orders.Count > 1, "Spawn order remains random", ref checks);
                RunCase(new[] { definitions[0] }, 3, ref checks);
                RunCase(definitions, 1, ref checks);
                RunCase(definitions, definitions.Length * 2 + 1, ref checks);
                return checks + " spawn checks passed (64 seeds, species coverage, independent IDs, slot positions, repeated Spawn, small/large slot counts).";
            }
            finally { UnityEngine.Random.state = random; }
        }

        private static string RunCase(MonsterDefinition[] definitions, int slots, ref int checks)
        {
            var root = new GameObject("MonsterSpawnChecks_OwnedFixture");
            try
            {
                var points = new Transform[slots];
                for (int i = 0; i < slots; i++)
                {
                    points[i] = new GameObject("Point_" + i).transform;
                    points[i].SetParent(root.transform);
                    points[i].position = new Vector3(1000, 10, i * 3);
                }
                var spawner = root.AddComponent<MonsterSpawner>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(MonsterSpawner).GetField("candidates", flags).SetValue(spawner, definitions);
                typeof(MonsterSpawner).GetField("spawnPoints", flags).SetValue(spawner, points);
                spawner.Spawn();
                spawner.SetFieldActive(false);
                Check(spawner.Actors.Count == slots, "One actor per slot", ref checks);
                Check(spawner.Actors.Select(a => a.Instance.InstanceId).Distinct().Count() == slots, "Independent instance IDs", ref checks);
                for (int i = 0; i < slots; i++)
                    Check(spawner.Actors[i].Instance.SpawnPosition == points[i].position, "Original spawn position", ref checks);
                for (int start = 0; start < slots; start += definitions.Length)
                {
                    int count = Math.Min(definitions.Length, slots - start);
                    Check(spawner.Actors.Skip(start).Take(count).Select(a => a.Definition.DefinitionId).Distinct().Count() == count,
                        "No duplicate species within a batch", ref checks);
                }
                string order = string.Join(",", spawner.Actors.Select(a => a.Definition.DefinitionId));
                var first = spawner.Actors[0];
                spawner.Spawn();
                Check(spawner.Actors.Count == slots && spawner.Actors[0] == first, "Repeated Spawn does not replace actors", ref checks);
                return order;
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void Check(bool passed, string label, ref int checks)
        {
            if (!passed) throw new InvalidOperationException("Monster spawn check failed: " + label);
            checks++;
        }
    }
}
