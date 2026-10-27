using System;
using System.Collections.Generic;
using System.Globalization;
using BeatCatch.Data;
using UnityEngine;

namespace BeatCatch.Persistence
{
    [Serializable]
    public sealed class GameSaveData
    {
        public int schemaVersion = 1;
        public string inputAssetVersion = "game-input-v1";
        public List<CapturedMonsterRecord> monsters = new List<CapturedMonsterRecord>();
        public float masterVolume = 1;
        public double inputOffsetMs;
        public string bindingOverridesJson = "";
    }

    [Serializable]
    public sealed class CapturedMonsterRecord
    {
        public string id;
        public string definitionId;
        public Vector3 spawnPosition;
        public string dateUtc;
        public double gauge;
        public double chance;
        public string rank;

        public static CapturedMonsterRecord FromInstance(MonsterInstance instance)
        {
            if (instance == null || instance.State != MonsterState.Captured)
                throw new ArgumentException("Captured individual required.", nameof(instance));
            var record = new CapturedMonsterRecord
            {
                id = instance.InstanceId, definitionId = instance.DefinitionId, spawnPosition = instance.SpawnPosition,
                dateUtc = instance.CaptureTimestampUtc.ToString("O", CultureInfo.InvariantCulture),
                gauge = instance.CaptureGauge, chance = instance.CaptureChancePercent, rank = instance.Rank
            };
            record.Restore(instance.Definition);
            return record;
        }

        public MonsterInstance Restore(MonsterDefinition definition)
        {
            if (definition == null || definition.DefinitionId != definitionId)
                throw new ArgumentException("Record definition does not match.", nameof(definition));
            DateTime timestamp;
            if (!DateTime.TryParseExact(dateUtc, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out timestamp))
                throw new ArgumentException("Invalid capture date.");
            return MonsterInstance.RestoreCaptured(definition, id, spawnPosition, timestamp, gauge, chance, rank);
        }
    }
}
