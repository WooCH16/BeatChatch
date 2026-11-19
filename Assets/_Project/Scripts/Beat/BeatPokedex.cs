using System;
using System.Collections.Generic;

namespace BeatCatch.Beat
{
    // Dex (도감) registry. Session-only for now: nothing is written to disk yet.
    public static class BeatPokedex
    {
        private static readonly HashSet<string> captured = new();

        public static event Action Changed;

        public static bool IsCaptured(string id) => !string.IsNullOrEmpty(id) && captured.Contains(id);

        public static void Register(string id)
        {
            if (string.IsNullOrEmpty(id) || !captured.Add(id)) return;
            Changed?.Invoke();
        }
    }
}
