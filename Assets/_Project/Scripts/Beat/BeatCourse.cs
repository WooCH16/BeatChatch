using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BeatCatch.Beat
{
    // The run's route over the island: the monsters wait at the map's spawn points, nearest to the start first, and the
    // run ends at the portal.
    public static class BeatCourse
    {
        public const float PortalReachM = 3f;

        // The sites by flat distance from `start`, nearest first; sites equally far keep the order they came in.
        public static List<Vector3> ByDistanceFrom(Vector3 start, IReadOnlyList<Vector3> sites) =>
            sites.OrderBy(s => (s.x - start.x) * (s.x - start.x) + (s.z - start.z) * (s.z - start.z)).ToList();

        // Which site the n-th fight (counting from 0) is at; once the list runs out it starts over.
        public static int SiteIndex(int encounter, int siteCount)
        {
            if (siteCount <= 0) throw new ArgumentException("There is no site to fight at.", nameof(siteCount));
            return encounter % siteCount;
        }

        // Which of several monsters standing in the field is the one on it: the nearest to `from` (flat distance) that is not
        // gone, or -1 when none is left. `current` keeps the lead unless another is more than `stickyM` nearer, so two at about
        // the same distance do not trade places as the player moves; a current one that is gone keeps nothing.
        public static int NearestIndex(Vector3 from, IReadOnlyList<Vector3> spots, IReadOnlyList<bool> gone, int current, float stickyM)
        {
            int best = -1;
            float bestDist = float.PositiveInfinity;
            for (int i = 0; i < spots.Count; i++)
            {
                if (gone[i]) continue;
                float d = BeatMonster.DistFlat(from, spots[i]);
                if (d < bestDist) { bestDist = d; best = i; }
            }
            if (best < 0 || current < 0 || current >= spots.Count || gone[current] || best == current) return best;
            return BeatMonster.DistFlat(from, spots[current]) - bestDist > stickyM ? best : current;
        }

        // Which way `to` lies from `from` as the camera sees it (`forward` is where it looks): one of eight arrows, or a dot
        // when the two are on top of each other. Heights do not count.
        public static string Arrow(Vector3 from, Vector3 to, Vector3 forward)
        {
            Vector3 d = BeatMonster.Flat(to - from), f = BeatMonster.Flat(forward);
            if (d.sqrMagnitude < 0.0001f || f.sqrMagnitude < 0.0001f) return "·";
            float angle = Vector3.SignedAngle(f, d, Vector3.up);   // positive turns right (clockwise seen from above)
            int sector = Mathf.RoundToInt(angle / 45f);
            return new[] { "↑", "↗", "→", "↘", "↓", "↙", "←", "↖" }[((sector % 8) + 8) % 8];
        }
    }
}
