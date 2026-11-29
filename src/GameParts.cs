using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Wavekeeper
{
    // The game's own model parts, read the same way for the editor export (Exporter) and for building the board in
    // the game (BoardModel), so a part's key and its corner numbers are the same in both: the editor saves corner
    // edits by number.
    // A part = one sub-mesh of one renderer of a prefab, its corners in the prefab root's space, only the corners its
    // triangles use, in the order they first appear. Key = prefab|path(#sub-mesh)|n, n counting parts with the same
    // prefab|path (the raft has two logs with one name).
    internal class GamePart
    {
        internal string Prefab, Path, Key, Tex;
        internal Vector3[] V;
        internal Vector2[] Uv;      // null when the mesh has none
        internal int[] T;
        internal Material Mat;
    }

    internal static class GameParts
    {
        private static readonly Dictionary<string, List<GamePart>> Cache = new Dictionary<string, List<GamePart>>();
        internal static readonly Dictionary<string, Material> ByTexture = new Dictionary<string, Material>();   // texture file name -> a material using it

        internal static List<GamePart> Of(string prefabName)
        {
            List<GamePart> list;
            if (Cache.TryGetValue(prefabName, out list)) return list;
            list = new List<GamePart>();
            Cache[prefabName] = list;
            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefabName) : null;
            if (prefab == null) { Plugin.Debug("[parts] no prefab named " + prefabName); return list; }
            GameObject copy = null;
            bool was = prefab.activeSelf;
            Dictionary<string, int> seen = new Dictionary<string, int>();
            try
            {
                prefab.SetActive(false);   // an inactive copy: no Awake, no network object
                copy = Object.Instantiate(prefab, new Vector3(0f, -2000f, 0f), Quaternion.identity);
                prefab.SetActive(was);
                HashSet<Renderer> skip = LowLods(copy);
                foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true))
                {
                    if (skip.Contains(r) || !Shown(r.transform, copy.transform) || !r.enabled) continue;
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                    Matrix4x4 mx;
                    Mesh mesh = MeshOf(r, copy.transform, out mx);
                    if (mesh == null || mesh.vertexCount == 0) continue;
                    Material[] mats = r.sharedMaterials;
                    Vector3[] v = mesh.vertices;
                    Vector2[] uv = mesh.uv;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        int[] tri = mesh.GetTriangles(s);
                        if (tri.Length == 0) continue;
                        Material mat = mats.Length > 0 ? mats[Mathf.Min(s, mats.Length - 1)] : null;
                        Dictionary<int, int> remap = new Dictionary<int, int>();
                        List<int> order = new List<int>();
                        foreach (int i in tri) if (!remap.ContainsKey(i)) { remap[i] = order.Count; order.Add(i); }
                        GamePart p = new GamePart { Prefab = prefabName, Path = PathOf(r.transform, copy.transform) + (mesh.subMeshCount > 1 ? "#" + s : ""), Mat = mat };
                        string pk = p.Prefab + "|" + p.Path;
                        int n; seen.TryGetValue(pk, out n); seen[pk] = n + 1;
                        p.Key = pk + "|" + n;
                        p.V = new Vector3[order.Count];
                        for (int k = 0; k < order.Count; k++) p.V[k] = mx.MultiplyPoint3x4(v[order[k]]);
                        if (uv.Length == v.Length) { p.Uv = new Vector2[order.Count]; for (int k = 0; k < order.Count; k++) p.Uv[k] = uv[order[k]]; }
                        p.T = new int[tri.Length];
                        for (int k = 0; k < tri.Length; k++) p.T[k] = remap[tri[k]];
                        Texture tex = mat != null && mat.HasProperty("_MainTex") ? mat.mainTexture : null;
                        p.Tex = tex != null ? Safe(tex.name) + ".png" : "";
                        if (p.Tex != "" && !ByTexture.ContainsKey(p.Tex)) ByTexture[p.Tex] = mat;
                        list.Add(p);
                    }
                }
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[parts] " + prefabName + ": " + e); }
            finally
            {
                prefab.SetActive(was);
                if (copy != null) Object.DestroyImmediate(copy);
            }
            return list;
        }

        internal static GamePart Find(string key)
        {
            int bar = key.IndexOf('|');
            if (bar <= 0) return null;
            foreach (GamePart p in Of(key.Substring(0, bar))) if (p.Key == key) return p;
            return null;
        }

        // the mesh in the prefab root's space; skinned ones as they are posed
        private static Mesh MeshOf(Renderer r, Transform root, out Matrix4x4 mx)
        {
            mx = root.worldToLocalMatrix * r.transform.localToWorldMatrix;
            SkinnedMeshRenderer sk = r as SkinnedMeshRenderer;
            if (sk != null)
            {
                if (sk.sharedMesh == null) return null;
                Mesh baked = new Mesh();
                sk.BakeMesh(baked);
                mx = root.worldToLocalMatrix * Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
                return baked;
            }
            MeshFilter f = r.GetComponent<MeshFilter>();
            return Readable(f != null ? f.sharedMesh : null);
        }

        // the game's meshes are often locked for reading: bake a copy through a skinned renderer then
        private static Mesh Readable(Mesh m)
        {
            if (m == null) return null;
            if (m.isReadable) return m;
            GameObject tmp = null;
            try
            {
                tmp = new GameObject("WK_PartTmp");
                SkinnedMeshRenderer sk = tmp.AddComponent<SkinnedMeshRenderer>();
                sk.sharedMesh = m;
                Mesh baked = new Mesh();
                sk.BakeMesh(baked);
                return baked.vertexCount > 0 ? baked : null;
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[parts] locked mesh " + m.name + ": " + e.Message); return null; }
            finally { if (tmp != null) Object.DestroyImmediate(tmp); }
        }

        // renderers of the lower levels of detail (keep only the closest one)
        private static HashSet<Renderer> LowLods(GameObject go)
        {
            HashSet<Renderer> skip = new HashSet<Renderer>();
            foreach (LODGroup g in go.GetComponentsInChildren<LODGroup>(true))
            {
                LOD[] lods = g.GetLODs();
                for (int i = 1; i < lods.Length; i++) foreach (Renderer r in lods[i].renderers) if (r != null) skip.Add(r);
            }
            return skip;
        }

        // switched on all the way up to the copy's root (the root itself is off on purpose)
        private static bool Shown(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent) if (!t.gameObject.activeSelf) return false;
            return true;
        }

        private static string PathOf(Transform t, Transform root)
        {
            string s = t.name;
            for (t = t.parent; t != null && t != root; t = t.parent) s = t.name + "/" + s;
            return s;
        }

        internal static string Safe(string s)
        {
            StringBuilder b = new StringBuilder();
            foreach (char c in s) b.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
            return b.Length > 0 ? b.ToString() : "tex";
        }
    }
}
