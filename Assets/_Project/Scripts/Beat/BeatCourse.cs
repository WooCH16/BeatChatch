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
