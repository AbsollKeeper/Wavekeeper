using System.Collections.Generic;
using UnityEngine;

namespace Wavekeeper
{
    // Builds the board's looks from board.json: each piece is a game part (GameParts) with the editor's corner moves
    // and cuts, placed, turned and stretched like in the editor, with a game material that shows the chosen texture.
    // A corner's place on the piece = its spot on the part minus the part's middle (centre); the piece's transform does
    // the rest, so a mirrored piece (negative stretch) is drawn right by Unity.
    // Pieces joined into the "rig" (sail + wishbone) hang under one transform at the mast joint (wk_rig), so the sail
    // can tilt about it; the rider's hand and foot spots are empty transforms (wk_gripL/R under the rig, wk_footL/R).
    internal static class BoardModel
    {
        internal static void Build(Transform model, int layer, out Bounds hull)
        {
            hull = new Bounds();
            bool haveHull = false;
            Transform rig = null;
            Dictionary<string, Material> mats = new Dictionary<string, Material>();
            int built = 0;
            foreach (PieceDef pd in Data.Pieces)
            {
                GamePart part = GameParts.Find(pd.Key);
                if (part == null) { Plugin.Log.LogWarning("[model] piece not found in the game: " + pd.Key); continue; }
                Mesh mesh = MakeMesh(part, pd);
                Transform parent = model;
                Vector3 at = pd.Pos;
                if (pd.Unit != "" && pd.HasPivot)
                {
                    if (rig == null)
                    {
                        rig = new GameObject("wk_rig").transform;
                        rig.SetParent(model, false);
                        rig.localPosition = pd.Pivot;
                    }
                    parent = rig;
                    at = pd.Pos - rig.localPosition;
                }
                GameObject go = new GameObject("wk_" + part.Prefab + "_" + built);
                go.layer = layer;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = at;
                go.transform.localRotation = pd.Rot;
                go.transform.localScale = pd.Scale;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = MaterialFor(pd, part, mats);
                if (pd.Key.IndexOf("Sail", System.StringComparison.OrdinalIgnoreCase) >= 0) go.name = "wk_sail";
                else if (parent == model && pd.Key.IndexOf("pole", System.StringComparison.OrdinalIgnoreCase) >= 0) go.name = "wk_mast_" + built;   // E works on it too
                built++;

                // the hull: the board itself (low pieces that are not part of the rig, not the mast, not the fin under it)
                if (parent == model && pd.Pos.y < 0.5f && pd.Key.IndexOf("pole", System.StringComparison.OrdinalIgnoreCase) < 0
                    && pd.Key.IndexOf("Rudder", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    Matrix4x4 m = Matrix4x4.TRS(pd.Pos, pd.Rot, pd.Scale);
                    foreach (Vector3 v in mesh.vertices) { Vector3 w = m.MultiplyPoint3x4(v); if (!haveHull) { hull = new Bounds(w, Vector3.zero); haveHull = true; } else hull.Encapsulate(w); }
                }
            }
            if (!haveHull) hull = new Bounds(new Vector3(0f, 0.09f, 0f), new Vector3(0.8f, 0.2f, 3f));
            // the hull box: a little thicker than the board, so it floats on something
            hull.size = new Vector3(hull.size.x, Mathf.Max(0.25f, hull.size.y), hull.size.z);

            if (rig == null) { rig = new GameObject("wk_rig").transform; rig.SetParent(model, false); rig.localPosition = new Vector3(0f, 1.3f, 0.35f); }
            Spot("wk_gripL", rig, Data.GripL - rig.localPosition);
            Spot("wk_gripR", rig, Data.GripR - rig.localPosition);
            Spot("wk_footL", model, Data.FootL);
            Spot("wk_footR", model, Data.FootR);
            Plugin.Debug("[model] built " + built + " of " + Data.Pieces.Count + " pieces, rig joint " + rig.localPosition + ", hull " + hull.center.ToString("0.00") + " size " + hull.size.ToString("0.00"));
        }

        private static void Spot(string name, Transform parent, Vector3 local)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
        }

        private static Mesh MakeMesh(GamePart part, PieceDef pd)
        {
            Vector3[] v = new Vector3[part.V.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 e;
                v[i] = (pd.Edits.TryGetValue(i, out e) ? e : part.V[i]) - pd.Centre;
            }
            List<int> tris = new List<int>();
            for (int i = 0; i + 2 < part.T.Length; i += 3)
            {
                int a = part.T[i], b = part.T[i + 1], c = part.T[i + 2];
                if (pd.Cut.Contains(a) || pd.Cut.Contains(b) || pd.Cut.Contains(c)) continue;
                tris.Add(a); tris.Add(b); tris.Add(c);
            }
            Mesh m = new Mesh { name = "wk_" + part.Key };
            m.vertices = v;
            if (part.Uv != null) m.uv = part.Uv;
            m.triangles = tris.ToArray();
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // a game material that shows the piece's texture, tinted and repeated like in the editor
        private static Material MaterialFor(PieceDef pd, GamePart part, Dictionary<string, Material> made)
        {
            string tex = string.IsNullOrEmpty(pd.Tex) ? part.Tex : pd.Tex;
            Material src;
            if (!GameParts.ByTexture.TryGetValue(tex, out src))
            {
                foreach (string c in Exporter.Candidates) GameParts.Of(c);      // a texture copied from a part we haven't read yet
                if (!GameParts.ByTexture.TryGetValue(tex, out src)) { src = part.Mat; Plugin.Log.LogWarning("[model] texture " + tex + " not found, " + pd.Key + " keeps its own"); }
            }
            if (src == null) return null;
            string key = src.GetInstanceID() + "|" + ColorUtility.ToHtmlStringRGB(pd.Tint) + "|" + pd.Rep.x + "|" + pd.Rep.y;
            Material m;
            if (made.TryGetValue(key, out m)) return m;
            m = new Material(src) { name = "wk_" + src.name };
            if (m.HasProperty("_Color")) m.color = src.color * pd.Tint;
            if (m.HasProperty("_MainTex")) m.mainTextureScale = pd.Rep;
            made[key] = m;
            return m;
        }
    }
}
