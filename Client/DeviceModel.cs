using UnityEngine;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Object = UnityEngine.Object;

namespace Nana
{
    internal sealed class DeviceModel : IDisposable
    {
        public Sprite Icon
        {
            get;
        }
        readonly Texture2D texture;
        Mesh mesh;
        Material[] mats;
        readonly Dictionary<GameObject, Swap> swaps = new Dictionary<GameObject, Swap>();
        public bool HasChanges => swaps.Count > 0;
        internal static Texture2D Image(string file, bool inventoryIcon = false)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, !inventoryIcon);
            try
            {
                if (!ImageConversion.LoadImage(t, File.ReadAllBytes(file), !inventoryIcon))
                    throw new IOException(file);
                if (inventoryIcon)
                {
                    // One native inventory cell. Avoid a second mip reduction of the fitted sprite.
                    var pixels = FitIcon(t.GetPixels32(), t.width, t.height, out int width, out int height);
                    Object.Destroy(t);
                    t = new Texture2D(width, height, TextureFormat.RGBA32, false);
                    t.SetPixels32(pixels);
                    t.Apply(false, true);
                }
                t.wrapMode = TextureWrapMode.Clamp;
                t.filterMode = inventoryIcon ? FilterMode.Bilinear : FilterMode.Trilinear;
                if (!inventoryIcon)
                    t.mipMapBias = -.38f;
                return t;
            }
            catch
            {
                if (t)
                    Object.Destroy(t);
                throw;
            }
        }

        // Run only once. Weight RGB by alpha so transparent pixels do not darken the edges.
        internal static Color32[] FitIcon(Color32[] src, int w, int h, out int width, out int height)
        {
            const int limit = 60;
            int edge = Math.Max(w, h);
            width = edge <= limit ? w : Math.Max(1, w * limit / edge);
            height = edge <= limit ? h : Math.Max(1, h * limit / edge);
            if (edge <= limit)
                return src;

            var dst = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int x0 = x * w / width, x1 = (x + 1) * w / width;
                int y0 = y * h / height, y1 = (y + 1) * h / height;
                long r = 0, g = 0, b = 0, a = 0;
                for (int j = y0; j < y1; j++)
                for (int i = x0; i < x1; i++)
                {
                    var c = src[j * w + i];
                    r += c.r * c.a;
                    g += c.g * c.a;
                    b += c.b * c.a;
                    a += c.a;
                }
                if (a == 0)
                    continue;
                int count = (x1 - x0) * (y1 - y0);
                dst[y * width + x] = new Color32(
                    (byte)((r + a / 2) / a), (byte)((g + a / 2) / a),
                    (byte)((b + a / 2) / a), (byte)((a + count / 2) / count));
            }
            // A small luminance edge boost recovers contrast after area filtering.
            // Keep the alpha coverage and exclude background pixels from the kernel.
            var result = (Color32[])dst.Clone();
            for (int y = 1; y < height - 1; y++)
            for (int x = 1; x < width - 1; x++)
            {
                int i = y * width + x;
                var c = dst[i];
                if (c.a < 220 || dst[i - 1].a < 180 || dst[i + 1].a < 180 ||
                    dst[i - width].a < 180 || dst[i + width].a < 180)
                    continue;
                static int Luma(Color32 p) => (54 * p.r + 183 * p.g + 19 * p.b) >> 8;
                int detail = (4 * Luma(c) - Luma(dst[i - 1]) - Luma(dst[i + 1]) -
                    Luma(dst[i - width]) - Luma(dst[i + width])) / 9;
                detail = Math.Max(-18, Math.Min(18, detail));
                byte Adjust(byte v) => (byte)Math.Max(0, Math.Min(255, v + detail));
                result[i] = new Color32(Adjust(c.r), Adjust(c.g), Adjust(c.b), c.a);
            }
            return result;
        }

        public DeviceModel(Plugin p)
        {
            texture = Image(Path.Combine(p.Root, "icon.png"), inventoryIcon: true);
            Icon = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            try
            {
                ReadMesh(Path.Combine(p.Root, "nana7.mesh"));
            }
            catch (Exception e) { p.Warn("Mesh: " + e); }
        }
        void ReadMesh(string file)
        {
            using var r = new BinaryReader(File.OpenRead(file));
            if (new string(r.ReadChars(4)) != "GP07")
                throw new InvalidDataException();
            int nv = r.ReadInt32(), ng = r.ReadInt32();
            if (nv < 1 || nv > 65000 || ng < 1 || ng > 32)
                throw new InvalidDataException();
            var pos = new Vector3[nv];
            var norm = new Vector3[nv];
            Vector3 Vec() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < nv; i++)
            {
                pos[i] = Vec();
                norm[i] = Vec();
            }
            var shader = Shader.Find("Standard") ?? Shader.Find("Legacy Shaders/Diffuse") ?? Shader.Find("Unlit/Color") ?? Shader.Find("UI/Default");
            if (!shader)
                throw new InvalidDataException("No compatible shader");
            var m = new Mesh { name = "gPod nana 7", vertices = pos, normals = norm, subMeshCount = ng };
            mats = new Material[ng];
            for (int i = 0; i < ng; i++)
            {
                Color c = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), 255);
                var metal = r.ReadSingle();
                var rough = r.ReadSingle();
                var glow = r.ReadSingle();
                var material = mats[i] = new Material(shader) { name = "nana" + i, color = c };
                if (material.HasProperty("_Metallic"))
                    material.SetFloat("_Metallic", metal);
                if (material.HasProperty("_Glossiness"))
                    material.SetFloat("_Glossiness", 1 - rough);
                if (glow > 0 && material.HasProperty("_EmissionColor"))
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", c * glow);
                }
                int count = r.ReadInt32();
                if (count < 0 || count > 500000 || count % 3 != 0)
                    throw new InvalidDataException();
                var idx = new int[count];
                for (int j = 0; j < count; j++)
                {
                    idx[j] = r.ReadInt32();
                    if (idx[j] < 0 || idx[j] >= nv)
                        throw new InvalidDataException();
                }
                m.SetTriangles(idx, i, false);
            }
            m.RecalculateBounds();
            m.UploadMeshData(false);
            mesh = m;
        }
        // Replace only renderer data on an individual live instance, never the shared prefab.
        sealed class Swap
        {
            public Renderer[] originals;
            public GameObject model;
        }
        public void Apply(GameObject root)
        {
            if (!mesh || !root || !root.scene.IsValid() || swaps.ContainsKey(root))
                return;
            foreach (var stale in swaps.Keys.Where(k => !k).ToArray())
                swaps.Remove(stale);
            // Work in the item root's coordinates. The preview camera may scale the root arbitrarily.
            var original = root.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer) && r.GetComponent<MeshFilter>()?.sharedMesh != mesh).ToArray();
            MeshFilter body = null;
            Vector3 center = default, up = default, forward = default;
            float best = 0, fit = 0;
            var size = mesh.bounds.size;
            foreach (var renderer in original)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh || filter.sharedMesh == mesh)
                    continue;
                var bounds = filter.sharedMesh.bounds;
                var local = root.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var axes = new[] {
                    local.MultiplyVector(Vector3.right * bounds.size.x),
                    local.MultiplyVector(Vector3.up * bounds.size.y),
                    local.MultiplyVector(Vector3.forward * bounds.size.z)
                };
                Array.Sort(axes, (a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
                float area = axes[1].magnitude * axes[2].magnitude;
                if (area <= best || axes[0].sqrMagnitude <= 1e-14f)
                    continue;
                best = area;
                body = filter;
                center = local.MultiplyPoint3x4(bounds.center);
                up = axes[2].normalized;
                forward = axes[0].normalized;
                if (forward.y < 0)
                    forward = -forward;
                fit = Mathf.Min(axes[2].magnitude / size.y, Mathf.Min(axes[1].magnitude / size.x, axes[0].magnitude / size.z));
            }
            if (!body || !(fit > 0) || float.IsInfinity(fit))
                return;
            var g = new GameObject("gPod nana 7") { layer = body.gameObject.layer };
            try
            {
                g.transform.SetParent(root.transform, false);
                g.transform.localRotation = Quaternion.LookRotation(forward, up);
                // Keep the 77 mm model within the original phone's bounds.
                fit = Mathf.Min(fit, 1f);
                g.transform.localScale = Vector3.one * fit;
                g.transform.localPosition = center - g.transform.localRotation * (mesh.bounds.center * fit);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                g.AddComponent<MeshRenderer>().sharedMaterials = mats;
                swaps[root] = new Swap { originals = original, model = g };
                foreach (var o in original)
                    o.enabled = false;
            }
            catch
            {
                if (swaps.ContainsKey(root))
                    Restore(root);
                else
                    Object.Destroy(g);
                throw;
            }
        }
        public void Restore(GameObject root)
        {
            if (!swaps.TryGetValue(root, out var info))
                return;
            swaps.Remove(root);
            if (info.model)
            {
                info.model.SetActive(false);
                Object.Destroy(info.model);
            }
            foreach (var o in info.originals)
                if (o)
                    o.enabled = true;
        }
        public void Dispose()
        {
            foreach (var k in swaps.Keys.ToArray())
                Restore(k);
            if (mesh)
                Object.Destroy(mesh);
            if (mats != null)
                foreach (var m in mats)
                    if (m)
                        Object.Destroy(m);
            if (Icon)
                Object.Destroy(Icon);
            if (texture)
                Object.Destroy(texture);
        }
    }
}
