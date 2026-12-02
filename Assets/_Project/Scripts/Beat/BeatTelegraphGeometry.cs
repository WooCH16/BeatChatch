using System.Collections.Generic;
using UnityEngine;

namespace BeatCatch.Beat
{
    // The flat shapes of an attack telegraph, as unit meshes on the XZ plane. BeatEffects scales them to the attack and then
    // lays every vertex on the ground, so each shape is cut into cells about CellM across at the largest size a monster
    // uses: the path is sunk below the grass beside it with a bank under a metre wide, and a coarser shape would
    // bridge it.
    public static class BeatTelegraphGeometry
    {
        public const float CellM = 0.5f;
        public const float LargestReachM = 8f;      // the circle's radius
        public const float LargestFanM = 11f;       // the fan's range
        public const float LaneWidthM = 3f;         // the charge gauge
        public const float LaneLengthM = 10f;
        private const float Frame = 0.94f;          // an outline starts this far out (a fan, a ring) ...
        private const float LaneFrame = 0.04f;      // ... or is this thick (a lane), as a fraction of the unit

        public static Mesh Disc() => Fan("BeatDisc", 0f, 360f, Cells(LargestReachM * 2f * Mathf.PI), Cells(LargestReachM), 0f);
        public static Mesh Ring() =>
            Fan("BeatRing", 0f, 360f, Cells(LargestReachM * 2f * Mathf.PI), Cells(LargestReachM * (1f - Frame)), Frame);
        public static Mesh Sector() => Fan("BeatSector", -40f, 40f, Cells(LargestFanM * 80f * Mathf.Deg2Rad), Cells(LargestFanM), 0f);
        public static Mesh SectorOutline() =>
            Fan("BeatSectorOutline", -40f, 40f, Cells(LargestFanM * 80f * Mathf.Deg2Rad), Cells(LargestFanM * (1f - Frame)), Frame);
        public static Mesh LaneFill() => Lane("BeatLane", 0f);
        public static Mesh LaneOutline() => Lane("BeatLaneOutline", LaneFrame);
        // The attack-point dot and the impact effects: small, so they stay a single flat piece.
        public static Mesh Dot() => Fan("BeatDot", 0f, 360f, 24, 1, 0f);

        private static int Cells(float length) => Mathf.Max(1, Mathf.CeilToInt(length / CellM));

        // A flat fan on the XZ plane around the origin, facing +Z, cut into `rows` rings of `segments` pieces. innerRadius > 0
        // gives a ring (a band from innerRadius to 1).
        private static Mesh Fan(string name, float startDeg, float endDeg, int segments, int rows, float innerRadius)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float start = startDeg * Mathf.Deg2Rad, span = (endDeg - startDeg) * Mathf.Deg2Rad;
            bool solid = innerRadius <= 0f;
            if (solid) verts.Add(Vector3.zero);
            for (int k = solid ? 1 : 0; k <= rows; k++)
            {
                float r = Mathf.Lerp(innerRadius, 1f, (float)k / rows);
                for (int i = 0; i <= segments; i++)
                {
                    float a = start + span * i / segments;
                    verts.Add(new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r));
                }
            }
            int stride = segments + 1;
            int At(int row, int i) => (solid ? 1 : 0) + (row - (solid ? 1 : 0)) * stride + i;
            for (int i = 0; i < segments; i++)
            {
                if (solid) { tris.Add(0); tris.Add(At(1, i)); tris.Add(At(1, i + 1)); }
                for (int k = solid ? 1 : 0; k < rows; k++)
                {
                    int a = At(k, i), b = At(k + 1, i), c = At(k, i + 1), d = At(k + 1, i + 1);
                    tris.AddRange(new[] { a, b, c, b, d, c });
                }
            }
            return Finish(name, verts, tris);
        }

        // Unit strip on the XZ plane, x -0.5..0.5 and z 0..1 (scaled to the lane). frame > 0 gives just its border, that
        // thick, so the fill stays visible inside.
        private static Mesh Lane(string name, float frame)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Quad(float x0, float x1, float z0, float z1)
            {
                int nx = Cells((x1 - x0) * LaneWidthM), nz = Cells((z1 - z0) * LaneLengthM);
                int first = verts.Count;
                for (int j = 0; j <= nz; j++)
                    for (int i = 0; i <= nx; i++)
                        verts.Add(new Vector3(Mathf.Lerp(x0, x1, (float)i / nx), 0f, Mathf.Lerp(z0, z1, (float)j / nz)));
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int a = first + j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                        tris.AddRange(new[] { a, c, d, a, d, b });
                    }
            }
            if (frame <= 0f) Quad(-0.5f, 0.5f, 0f, 1f);
            else
            {
                Quad(-0.5f, -0.5f + frame, 0f, 1f);
                Quad(0.5f - frame, 0.5f, 0f, 1f);
                Quad(-0.5f + frame, 0.5f - frame, 0f, frame);
                Quad(-0.5f + frame, 0.5f - frame, 1f - frame, 1f);
            }
            return Finish(name, verts, tris);
        }

        private static Mesh Finish(string name, List<Vector3> verts, List<int> tris)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
