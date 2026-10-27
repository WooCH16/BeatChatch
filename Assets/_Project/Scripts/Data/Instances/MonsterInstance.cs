using System;
using UnityEngine;

namespace BeatCatch.Data
{
    public enum MonsterState { Field, Encounter, Captured }

    // A spawned individual owns its state; its shared definition is never mutated.
    public sealed class MonsterInstance
    {
        public string InstanceId { get; }
        public MonsterDefinition Definition { get; }
        public string DefinitionId { get; }
        public Vector3 SpawnPosition { get; }
        public MonsterState State { get; private set; }
        public double CaptureGauge { get; private set; }
        public double CaptureChancePercent { get; private set; }
        public DateTime CaptureTimestampUtc { get; private set; }
        public string Rank => State == MonsterState.Captured ? CaptureGauge >= 130 ? "S" : CaptureGauge >= 115 ? "A" : "B" : "";

        public MonsterInstance(MonsterDefinition definition, Vector3 spawnPosition)
            : this(definition, Guid.NewGuid().ToString("N"), spawnPosition) { }

        private MonsterInstance(MonsterDefinition definition, string id, Vector3 spawnPosition)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            definition.Validate();
            if (!Finite(spawnPosition.x) || !Finite(spawnPosition.y) || !Finite(spawnPosition.z))
                throw new ArgumentOutOfRangeException(nameof(spawnPosition));
            Guid parsedId;
            if (!Guid.TryParse(id, out parsedId) || parsedId == Guid.Empty)
                throw new ArgumentException("Valid individual ID required.", nameof(id));
            InstanceId = id;
            Definition = definition;
            DefinitionId = definition.DefinitionId;
            SpawnPosition = spawnPosition;
            State = MonsterState.Field;
        }

        public static MonsterInstance RestoreCaptured(MonsterDefinition definition, string id, Vector3 spawnPosition,
            DateTime timestamp, double gauge, double chance, string rank)
        {
            if (timestamp.Kind != DateTimeKind.Utc || timestamp == default(DateTime) || timestamp > DateTime.UtcNow.AddMinutes(5))
                throw new ArgumentException("Valid UTC capture timestamp required.", nameof(timestamp));
            if (!Finite(gauge) || gauge < 0 || !Finite(chance) || chance != Math.Min(100, gauge))
                throw new ArgumentException("Capture probability must match gauge.");
            string expectedRank = gauge >= 130 ? "S" : gauge >= 115 ? "A" : "B";
            if (rank != expectedRank) throw new ArgumentException("Capture rank must match gauge.", nameof(rank));
            return new MonsterInstance(definition, id, spawnPosition)
            {
                CaptureTimestampUtc = timestamp, CaptureGauge = gauge,
                CaptureChancePercent = chance, State = MonsterState.Captured
            };
        }

        public bool TryEnterEncounter()
        {
            if (State != MonsterState.Field) return false;
            State = MonsterState.Encounter;
            return true;
        }

        public bool ReturnToField()
        {
            if (State != MonsterState.Encounter) return false;
            State = MonsterState.Field;
            return true;
        }

        public bool TryCapture(double gauge, double chance)
        {
            if (State != MonsterState.Encounter) return false;
            if (!Finite(gauge) || gauge < 0) throw new ArgumentOutOfRangeException(nameof(gauge));
            if (!Finite(chance) || chance < 0 || chance > 100) throw new ArgumentOutOfRangeException(nameof(chance));
            CaptureGauge = gauge;
            CaptureChancePercent = chance;
            CaptureTimestampUtc = DateTime.UtcNow;
            State = MonsterState.Captured;
            return true;
        }

        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
