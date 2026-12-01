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
        private Mesh discMesh, ringMesh, sectorMesh, sectorOutlineMesh, sectorFillMesh;
        private Mesh laneFillMesh, laneOutlineMesh;   // charge gauge: unit strip x -0.5..0.5, z 0..1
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
            discMesh = BuildFan(0f, 360f, 48, 0f);
            sectorMesh = BuildFan(-40f, 40f, 24, 0f);
            // Fan outline is a thin sector ring (not a filled sector), so the red fill stays visible inside it.
            sectorOutlineMesh = BuildFan(-40f, 40f, 24, 0.94f);
            ringMesh = BuildFan(0f, 360f, 64, 0.94f);
            sectorFillMesh = sectorMesh;
            laneFillMesh = BuildLane(0f);
            laneOutlineMesh = BuildLane(0.04f);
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
            marker.position = point;
            if (!visible) return;
            float progress = Mathf.Clamp01((float)(elapsed / total));
            telegraphRoot.position = origin + Vector3.up * 0.03f;
            if (kind == BeatMonster.AttackKind.Charge)
            {
                // A straight gauge along the charge lane (reach = its width, fanRange = its length), filling toward the end.
                telegraphRoot.rotation = fanDir.sqrMagnitude > 0f ? Quaternion.LookRotation(fanDir) : Quaternion.identity;
                telegraphFill.localRotation = Quaternion.identity;
                telegraphOutline.localRotation = Quaternion.identity;
                telegraphFill.localScale = new Vector3(reach, 1f, fanRange * progress);
                telegraphOutline.localScale = new Vector3(reach, 1f, fanRange);
                telegraphFillMesh.sharedMesh = laneFillMesh;
                telegraphOutlineMesh.sharedMesh = laneOutlineMesh;
            }
            else if (kind == BeatMonster.AttackKind.Circle)
            {
                telegraphFill.localRotation = Quaternion.identity;
                telegraphOutline.localRotation = Quaternion.identity;
                telegraphFill.localScale = Vector3.one * reach * progress;
                telegraphOutline.localScale = Vector3.one * reach;
                telegraphFillMesh.sharedMesh = discMesh;
                telegraphOutlineMesh.sharedMesh = ringMesh;
                telegraphRoot.rotation = Quaternion.identity;
            }
            else
            {
                telegraphRoot.rotation = fanDir.sqrMagnitude > 0f ? Quaternion.LookRotation(fanDir) : Quaternion.identity;
                telegraphFill.localScale = new Vector3(fanRange * progress, 1f, fanRange * progress);
                telegraphOutline.localScale = new Vector3(fanRange, 1f, fanRange);
                telegraphFillMesh.sharedMesh = sectorFillMesh;
                telegraphOutlineMesh.sharedMesh = sectorOutlineMesh;
                telegraphFill.localRotation = Quaternion.identity;
                telegraphOutline.localRotation = Quaternion.identity;
            }
        }

        // Ground impact at the marked attack point: an expanding ring plus a fading flash disc.
        public void Shockwave(Vector3 pos)
        {
            var go = new GameObject("Shockwave");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = ringMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = new Material(ringMat);
            rings.Add((go.transform, r, 0f));

            var flash = new GameObject("ImpactFlash");
            flash.transform.position = pos + Vector3.up * 0.01f;
            flash.AddComponent<MeshFilter>().sharedMesh = discMesh;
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
            telegraphFill = NewPart(telegraphRoot, "Fill", discMesh, fillMat);
            telegraphOutline = NewPart(telegraphRoot, "Outline", ringMesh, outlineMat);
            telegraphFillMesh = telegraphFill.GetComponent<MeshFilter>();
            telegraphOutlineMesh = telegraphOutline.GetComponent<MeshFilter>();
            // Attack-point dot: world-space child so it stays at the marked point while the telegraph rotates.
            marker = NewPart(transform, "AttackPointMarker", discMesh, outlineMat);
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

        // Unit strip on the XZ plane, x -0.5..0.5 and z 0..1 (scaled to the lane). frame > 0 gives just its border, that
        // thick (as a fraction of the unit), so the fill stays visible inside.
        private static Mesh BuildLane(float frame)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Quad(float x0, float x1, float z0, float z1)
            {
                int i = verts.Count;
                verts.Add(new Vector3(x0, 0f, z0)); verts.Add(new Vector3(x0, 0f, z1));
                verts.Add(new Vector3(x1, 0f, z1)); verts.Add(new Vector3(x1, 0f, z0));
                tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            if (frame <= 0f) Quad(-0.5f, 0.5f, 0f, 1f);
            else
            {
                Quad(-0.5f, -0.5f + frame, 0f, 1f);
                Quad(0.5f - frame, 0.5f, 0f, 1f);
                Quad(-0.5f + frame, 0.5f - frame, 0f, frame);
                Quad(-0.5f + frame, 0.5f - frame, 1f - frame, 1f);
            }
            var mesh = new Mesh { name = frame > 0f ? "BeatLaneOutline" : "BeatLane" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Flat fan of triangles on the XZ plane around the origin, facing +Z. innerRadius > 0 gives a ring.
        private static Mesh BuildFan(float startDeg, float endDeg, int segments, float innerRadius)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float span = (endDeg - startDeg) * Mathf.Deg2Rad;
            float start = startDeg * Mathf.Deg2Rad;
            if (innerRadius <= 0f)
            {
                verts.Add(Vector3.zero);
                for (int i = 0; i <= segments; i++)
                {
                    float a = start + span * i / segments;
                    verts.Add(new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)));
                    if (i > 0) { tris.Add(0); tris.Add(i); tris.Add(i + 1); }
                }
            }
            else
            {
                for (int i = 0; i <= segments; i++)
                {
                    float a = start + span * i / segments;
                    float s = Mathf.Sin(a), c = Mathf.Cos(a);
                    verts.Add(new Vector3(s * innerRadius, 0f, c * innerRadius));
                    verts.Add(new Vector3(s, 0f, c));
                    if (i > 0)
                    {
                        int b = (i - 1) * 2;
                        tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                        tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
                    }
                }
            }
            var mesh = new Mesh { name = "BeatFan" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
