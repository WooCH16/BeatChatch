using System.IO;
using BeatCatch.Beat;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BeatCatch.EditorTools
{
    // Bakes a portrait of every roster animal into Resources/UI/Monsters/<id>.png for the party window: a camera looks at
    // a clone of the animal high above the map (nothing else is in view) and renders it on a transparent background.
    public static class BeatMonsterIcons
    {
        public const string Folder = "Assets/_Project/Resources/UI/Monsters";
        private const int Size = 192;
        private const int RenderSize = 384;   // rendered twice as large, then cropped to the animal and scaled down

        [MenuItem("BeatCatch/Beat Melee/Bake Monster Icons")]
        public static void Bake()
        {
            var ctrl = Object.FindAnyObjectByType<BeatBattleController>();
            if (ctrl == null) throw new System.Exception("Open FieldScene first: there is no BeatBattleController");
            var roster = new SerializedObject(ctrl).FindProperty("roster");
            Directory.CreateDirectory(Folder);

            var camGo = new GameObject("IconCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = 24f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 200f;
            var rt = new RenderTexture(RenderSize, RenderSize, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;

            try
            {
                for (int i = 0; i < roster.arraySize; i++)
                {
                    var e = roster.GetArrayElementAtIndex(i);
                    var def = (BeatMonsterDef)e.FindPropertyRelative("def").objectReferenceValue;
                    var body = (BeatCharacter)e.FindPropertyRelative("body").objectReferenceValue;
                    string path = $"{Folder}/{def.Id}.png";
                    WritePortrait(cam, rt, body.gameObject, path);
                    Debug.Log($"BeatMonsterIcons: {path}");
                }
            }
            finally
            {
                Object.DestroyImmediate(camGo);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
            AssetDatabase.Refresh();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
        }

        // The animal's own area: rows and columns holding more than a few opaque pixels (a stray speck from a prop in the
        // hierarchy does not count and is dropped), made square with a margin, and scaled to Size x Size.
        private static Texture2D CropToAnimal(Texture2D src)
        {
            const float AlphaMin = 0.06f;
            const int SpeckPx = 8;
            Color32[] px = src.GetPixels32();
            int w = src.width, h = src.height;
            var rows = new int[h];
            var cols = new int[w];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (px[y * w + x].a > AlphaMin * 255f) { rows[y]++; cols[x]++; }
            int y0 = System.Array.FindIndex(rows, n => n >= SpeckPx), y1 = System.Array.FindLastIndex(rows, n => n >= SpeckPx);
            int x0 = System.Array.FindIndex(cols, n => n >= SpeckPx), x1 = System.Array.FindLastIndex(cols, n => n >= SpeckPx);
            if (y0 < 0 || x0 < 0) return new Texture2D(Size, Size, TextureFormat.RGBA32, false);   // nothing was drawn
            float side = Mathf.Max(x1 - x0 + 1, y1 - y0 + 1) * 1.1f;
            float cx = (x0 + x1 + 1) / 2f, cy = (y0 + y1 + 1) / 2f;
            var outTex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            var outPx = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float sx = cx + ((x + 0.5f) / Size - 0.5f) * side, sy = cy + ((y + 0.5f) / Size - 0.5f) * side;
                    bool inside = sx >= x0 && sx <= x1 + 1 && sy >= y0 && sy <= y1 + 1;
                    outPx[y * Size + x] = inside ? src.GetPixelBilinear(sx / w, sy / h) : Color.clear;
                }
            outTex.SetPixels(outPx);
            outTex.Apply();
            return outTex;
        }

        private static void WritePortrait(Camera cam, RenderTexture rt, GameObject source, string path)
        {
            var clone = Object.Instantiate(source);
            clone.hideFlags = HideFlags.HideAndDontSave;
            clone.SetActive(true);
            clone.transform.SetPositionAndRotation(new Vector3(0f, 5000f, 0f), Quaternion.identity);
            // A prop that rests below the feet in the bind pose (the rabbit's carrot sits under the ground until a clip
            // brings it up) is not part of the portrait.
            float feetY = clone.transform.position.y - 0.05f;
            foreach (var r in clone.GetComponentsInChildren<Renderer>(true)) r.enabled = r.bounds.center.y >= feetY;
            try
            {
                Bounds b = default;
                bool first = true;
                foreach (var r in clone.GetComponentsInChildren<Renderer>())
                {
                    if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
                }
                // The animals face +Z: look at them from a little to the side and above, as a portrait.
                float radius = b.extents.magnitude;
                float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.92f;
                Vector3 dir = Quaternion.Euler(14f, 28f, 0f) * Vector3.forward;
                cam.transform.position = b.center + dir * dist;
                cam.transform.LookAt(b.center);
                cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(RenderSize, RenderSize, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, RenderSize, RenderSize), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                var fitted = CropToAnimal(tex);
                File.WriteAllBytes(path, fitted.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(fitted);
            }
            finally
            {
                Object.DestroyImmediate(clone);
            }
        }
    }
}
