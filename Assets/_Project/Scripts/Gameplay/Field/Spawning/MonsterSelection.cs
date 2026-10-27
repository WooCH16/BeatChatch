using System;
using System.Collections.Generic;
using BeatCatch.Data;

namespace BeatCatch.Field
{
    public static class MonsterSelection
    {
        public static void Validate(MonsterDefinition[] definitions)
        {
            if (definitions == null) throw new ArgumentNullException(nameof(definitions));
            if (definitions.Length == 0) throw new ArgumentException("At least one monster candidate required.", nameof(definitions));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var definition in definitions)
            {
                if (definition == null) throw new ArgumentException("Monster candidate cannot be null.", nameof(definitions));
                definition.Validate();
                if (!ids.Add(definition.DefinitionId))
                    throw new ArgumentException("Monster candidate IDs must be distinct.", nameof(definitions));
            }
        }

        public static MonsterDefinition Select(MonsterDefinition[] definitions, Func<int, int> chooseIndex)
        {
            Validate(definitions);
            if (chooseIndex == null) throw new ArgumentNullException(nameof(chooseIndex));
            int index = chooseIndex(definitions.Length);
            if (index < 0 || index >= definitions.Length)
                throw new ArgumentOutOfRangeException(nameof(chooseIndex), "Selected monster index outside candidate array.");
            return definitions[index];
        }
    }
}
