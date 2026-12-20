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
        internal static Texture2D Image(string file)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!ImageConversion.LoadImage(t, File.ReadAllBytes(file), true))
                throw new IOException(file);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            return t;
        }
        public DeviceModel(Plugin p)
        {
            texture = Image(Path.Combine(p.Root, "icon.png"));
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
            if (!mesh || swaps.ContainsKey(root))
                return;
            foreach (var stale in swaps.Keys.Where(k => !k).ToArray())
                swaps.Remove(stale);
            var original = root.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer)).ToArray();
            if (original.Length == 0)
                return;
            var filter = original[0].GetComponent<MeshFilter>();
            var g = new GameObject("gPod nana 7") { layer = original[0].gameObject.layer };
            g.transform.SetParent(original[0].transform, false);
            if (filter && filter.sharedMesh)
            {
                var bounds = filter.sharedMesh.bounds;
                g.transform.localPosition = bounds.center;
                Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
                var dims = bounds.size;
                var order = new[] { 0, 1, 2 }.OrderBy(i => dims[i]).ToArray();
                var forward = axes[order[0]];
                var up = axes[order[2]];
                if (Vector3.Dot(original[0].transform.TransformDirection(forward), root.transform.up) > 0)
                    forward = -forward;
                g.transform.localRotation = Quaternion.LookRotation(forward, up);
            }
            // Fit the replacement mesh to the original item's actual local bounds.
            // The previous inverse-world-scale made inventory previews enormous.
            var target = filter && filter.sharedMesh ? filter.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one * .1f);
            var source = mesh.bounds;
            float targetSize = Mathf.Max(.001f, target.size.magnitude);
            float sourceSize = Mathf.Max(.001f, source.size.magnitude);
            // Inventory 1x1 preview: do not inherit an oversized source prefab.
            // Clamp the physical mesh to a small handheld object (~45 mm).
            // Account for the inherited prefab hierarchy scale (including inventory preview).
            var parentScale = original[0].transform.lossyScale;
            float worldFactor = Mathf.Max(.0001f, Mathf.Max(Mathf.Abs(parentScale.x), Mathf.Max(Mathf.Abs(parentScale.y), Mathf.Abs(parentScale.z))));
            float fit = Mathf.Clamp(Mathf.Min(targetSize * .45f, .045f / worldFactor) / sourceSize, .00000001f, 1f);
            g.transform.localScale = Vector3.one * fit;
            g.transform.localPosition -= g.transform.localRotation * (source.center * fit);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterials = mats;
            swaps[root] = new Swap { originals = original, model = g };
            foreach (var o in original)
                o.enabled = false;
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
