using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BeatCatch.Beat
{
    // Battle visuals (design §10, §11): attack telegraphs, shockwave rings, hit sprites, capture ball.
    // Geometry is generated in code so the scene needs no extra mesh assets.
    public sealed class BeatEffects : MonoBehaviour
    {
        [SerializeField] private Sprite slashSprite;
        [SerializeField] private Sprite sparkSprite;

        private const float RingLife = 0.5f;
        private const float HitLife = 0.3f;

        private Transform telegraphRoot;
        private Transform marker;
        private readonly List<(Transform t, Renderer r, float age)> flashes = new();
        private Transform telegraphFill;
        private Transform telegraphOutline;
        private MeshFilter telegraphFillMesh, telegraphOutlineMesh;
        // Effects that never change colour share one material per colour, made once; a fading ring or flash owns its
        // material (its alpha changes) and destroys it with the object, so nothing piles up over a run.
        private readonly Dictionary<Color, Material> solidMats = new();
        private Material spriteMat;
        // A telegraph shape is laid on the ground vertex by vertex every frame (BeatTerrain.Drape), so each has a mesh of its
        // own whose vertices are written in world space.
        private sealed class Draped
        {
            public readonly Mesh Mesh;
            public readonly Vector3[] Unit, World;

            public Draped(Mesh mesh)
            {
                Mesh = mesh;
                Unit = mesh.vertices;
                World = new Vector3[Unit.Length];
                mesh.MarkDynamic();
            }
        }

        private const float TelegraphLiftM = 0.03f;   // the gauge floats this far above the ground
        private Draped fillDisc, fillSector, fillLane, outlineRing, outlineSector, outlineLane;
        private Mesh dotMesh, shockRingMesh;          // the marker and the impact effects stay flat
        private System.Func<Vector3, float> groundFn;
        // The ground height under a point, set by the battle controller; without it the gauge lies at floor level.
        public System.Func<Vector3, float> Ground;
        private Material fillMat, outlineMat, ringMat;
        private readonly List<(Transform t, Renderer r, float age)> rings = new();
        private readonly List<(Transform t, SpriteRenderer[] parts, float age)> hits = new();
        private Transform ball;

        public void SetSprites(Sprite slash, Sprite spark)
        {
            slashSprite = slash;
            sparkSprite = spark;
        }

        private void Awake()
        {
            // An outline is a thin ring (not a filled shape), so the red fill stays visible inside it.
            fillDisc = new Draped(BeatTelegraphGeometry.Disc());
            fillSector = new Draped(BeatTelegraphGeometry.Sector());
            fillLane = new Draped(BeatTelegraphGeometry.LaneFill());
            outlineRing = new Draped(BeatTelegraphGeometry.Ring());
            outlineSector = new Draped(BeatTelegraphGeometry.SectorOutline());
            outlineLane = new Draped(BeatTelegraphGeometry.LaneOutline());
            dotMesh = BeatTelegraphGeometry.Dot();
            shockRingMesh = BeatTelegraphGeometry.Ring();
            groundFn = GroundAt;
            fillMat = MakeMat(new Color(1f, 0.25f, 0.2f, 0.45f));
            outlineMat = MakeMat(new Color(1f, 0.85f, 0.2f, 0.7f));
            ringMat = MakeMat(new Color(1f, 0.9f, 0.5f, 0.9f));
            spriteMat = new Material(Shader.Find("Sprites/Default"));
            BuildTelegraph();
            HideTelegraph();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var (t, r, age) = rings[i];
                age += dt;
                if (age >= RingLife) { DestroyWithMaterial(t, r); rings.RemoveAt(i); continue; }
                float k = age / RingLife;
                t.localScale = Vector3.one * (1f + age * 8f) * 0.8f;
                r.sharedMaterial.color = new Color(ringMat.color.r, ringMat.color.g, ringMat.color.b, 0.9f * (1f - k));
                rings[i] = (t, r, age);
            }
            for (int i = flashes.Count - 1; i >= 0; i--)
            {
                var (t, r, age) = flashes[i];
                age += dt;
                if (age >= RingLife) { DestroyWithMaterial(t, r); flashes.RemoveAt(i); continue; }
                float k = age / RingLife;
                t.localScale = Vector3.one * (0.6f + age * 6f);
                r.sharedMaterial.color = new Color(1f, 0.95f, 0.6f, 0.6f * (1f - k));
                flashes[i] = (t, r, age);
            }
            for (int i = hits.Count - 1; i >= 0; i--)
            {
                var (t, parts, age) = hits[i];
                age += dt;
                if (age >= HitLife) { Destroy(t.gameObject); hits.RemoveAt(i); continue; }
                float k = age / HitLife;
                foreach (var p in parts)
                {
                    p.color = new Color(1, 1, 1, 1f - k);
                    p.transform.localScale = Vector3.one * (1f + age * 3f) * (p == parts[0] ? 2.2f : 1.4f);
                }
                hits[i] = (t, parts, age);
            }
        }

        private static void DestroyWithMaterial(Transform t, Renderer r)
        {
            Destroy(r.sharedMaterial);
            Destroy(t.gameObject);
        }

        public void HideTelegraph()
        {
            if (telegraphRoot != null) telegraphRoot.gameObject.SetActive(false);
            if (marker != null) marker.gameObject.SetActive(false);
        }

        public void UpdateTelegraph(Vector3 origin, BeatMonster.AttackKind kind, Vector3 fanDir,
            double elapsed, double total, float reach, float fanRange, float halfAngle, bool visible, Vector3 point)
        {
            if (telegraphRoot == null) return;
            telegraphRoot.gameObject.SetActive(visible);
            marker.gameObject.SetActive(visible);
            marker.position = new Vector3(point.x, GroundAt(point) + TelegraphLiftM, point.z);
            if (!visible) return;
            float progress = Mathf.Clamp01((float)(elapsed / total));
            // The shapes carry world-space vertices, so their transforms stay at the origin.
            telegraphRoot.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Quaternion facing = fanDir.sqrMagnitude > 0f ? Quaternion.LookRotation(fanDir) : Quaternion.identity;
            if (kind == BeatMonster.AttackKind.Charge)
            {
                // A straight gauge along the charge lane (reach = its width, fanRange = its length), filling toward the end.
                Lay(fillLane, telegraphFillMesh, origin, facing, new Vector3(reach, 1f, fanRange * progress));
                Lay(outlineLane, telegraphOutlineMesh, origin, facing, new Vector3(reach, 1f, fanRange));
            }
            else if (kind == BeatMonster.AttackKind.Circle)
            {
                Lay(fillDisc, telegraphFillMesh, origin, Quaternion.identity, Vector3.one * reach * progress);
                Lay(outlineRing, telegraphOutlineMesh, origin, Quaternion.identity, Vector3.one * reach);
            }
            else
            {
                Lay(fillSector, telegraphFillMesh, origin, facing, new Vector3(fanRange * progress, 1f, fanRange * progress));
                Lay(outlineSector, telegraphOutlineMesh, origin, facing, new Vector3(fanRange, 1f, fanRange));
            }
        }

        private float GroundAt(Vector3 p) => Ground != null ? Ground(p) : 0f;

        // Puts a telegraph shape at `origin`, turned to `facing` and scaled, on the ground under it.
        private void Lay(Draped shape, MeshFilter filter, Vector3 origin, Quaternion facing, Vector3 scale)
        {
            BeatTerrain.Drape(shape.Unit, Matrix4x4.TRS(origin, facing, scale), groundFn, TelegraphLiftM, shape.World);
            shape.Mesh.SetVertices(shape.World);
            shape.Mesh.RecalculateBounds();
            filter.sharedMesh = shape.Mesh;
        }

        // Ground impact at the marked attack point: an expanding ring plus a fading flash disc.
        public void Shockwave(Vector3 pos)
        {
            var go = new GameObject("Shockwave");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = shockRingMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = new Material(ringMat);
            rings.Add((go.transform, r, 0f));

            var flash = new GameObject("ImpactFlash");
            flash.transform.position = pos + Vector3.up * 0.01f;
            flash.AddComponent<MeshFilter>().sharedMesh = dotMesh;
            var fr = flash.AddComponent<MeshRenderer>();
            fr.sharedMaterial = MakeMat(new Color(1f, 0.95f, 0.6f, 0.6f));
            flashes.Add((flash.transform, fr, 0f));
        }

        public void HitSprite(Vector3 pos)
        {
            var go = new GameObject("HitFx");
            go.transform.position = pos + Vector3.up * 1.2f;
            var slash = AddSprite(go.transform, slashSprite, 2.2f);
            var spark = AddSprite(go.transform, sparkSprite, 1.4f);
            hits.Add((go.transform, new[] { slash, spark }, 0f));
        }

        // A small bolt flying from a shooter to the monster (ranged attacks). Visual only; the damage is applied by the caller.
        public void Tracer(Vector3 from, Vector3 to, Color color, float seconds = 0.15f) => StartCoroutine(FlyTracer(from, to, color, seconds));

        private IEnumerator FlyTracer(Vector3 from, Vector3 to, Color color, float seconds)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Shot";
            go.transform.localScale = Vector3.one * 0.3f;
            go.GetComponent<Renderer>().sharedMaterial = SolidMat(color);
            Destroy(go.GetComponent<Collider>());
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                go.transform.position = Vector3.Lerp(from, to, t / seconds);
                yield return null;
            }
            Destroy(go);
        }

        public Transform CreateBall(float radius, Color color)
        {
            if (ball != null) Destroy(ball.gameObject);
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "CaptureBall";
            go.transform.localScale = Vector3.one * radius * 2f;
            go.GetComponent<Renderer>().sharedMaterial = SolidMat(color);
            Destroy(go.GetComponent<Collider>());
            ball = go.transform;
            return ball;
        }

        public void DestroyBall()
        {
            if (ball != null) Destroy(ball.gameObject);
            ball = null;
        }

        private SpriteRenderer AddSprite(Transform parent, Sprite sprite, float size)
        {
            var child = new GameObject(sprite != null ? sprite.name : "Sprite").transform;
            child.SetParent(parent, false);
            var sr = child.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = spriteMat;
            child.localScale = Vector3.one * size;
            return sr;
        }

        private void BuildTelegraph()
        {
            telegraphRoot = new GameObject("MonsterTelegraph").transform;
            telegraphRoot.SetParent(transform, false);
            telegraphFill = NewPart(telegraphRoot, "Fill", null, fillMat);
            telegraphOutline = NewPart(telegraphRoot, "Outline", null, outlineMat);
            telegraphFillMesh = telegraphFill.GetComponent<MeshFilter>();
            telegraphOutlineMesh = telegraphOutline.GetComponent<MeshFilter>();
            // Attack-point dot: world-space child so it stays at the marked point while the telegraph rotates.
            marker = NewPart(transform, "AttackPointMarker", dotMesh, outlineMat);
            marker.localScale = Vector3.one * 0.35f;
        }

        private static Transform NewPart(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        private Material SolidMat(Color c)
        {
            if (!solidMats.TryGetValue(c, out var m)) solidMats[c] = m = MakeMat(c);
            return m;
        }

        private static Material MakeMat(Color c)
        {
            var m = new Material(Shader.Find("Sprites/Default")) { color = c };
            return m;
        }
    }
}
