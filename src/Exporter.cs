using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Wavekeeper
{
    // Saves the game's own model parts for the board editor (agreed with the user, 2026-11-29: the board is built
    // from pieces that already exist in the game, with the game's textures).
    // F8 in a world, with DetailedLog on: every prefab in Candidates is copied (inactive, so none of its game code
    // runs), each mesh of it is written as one part (corners, uv, triangles per material) and each texture once.
    // Output: BepInEx/config/Wavekeeper_parts/parts.json and textures/<name>.png. A list of other prefabs whose
    // names look useful goes to the log, to pick more candidates.
    internal static class Exporter
    {
        internal static readonly string[] Candidates =
        {
            "Raft", "Karve", "VikingShip", "VikingShip_Ashlands", "windmill",
            "wood_pole", "wood_pole2", "wood_pole_log", "wood_beam", "wood_beam_1", "wood_beam_26", "wood_beam_45",
            "wood_floor", "wood_floor_1x1", "darkwood_pole", "darkwood_beam",
            "piece_banner01", "piece_banner02", "piece_banner03", "piece_banner04", "piece_banner05",
            "piece_banner06", "piece_banner07", "piece_banner08", "piece_banner09", "piece_banner10", "piece_banner11",
            "ShieldWood", "ShieldWoodTower", "ShieldBronzeBuckler", "Bow", "BowFineWood", "BowHuntsman",
            "SpearFlint", "Club", "piece_cloth_hanging_door", "rug_deer", "rug_wolf", "Tar",
        };

        private static readonly string[] LookFor = { "raft", "karve", "ship", "sail", "mast", "windmill", "banner", "pole", "beam", "plank", "floor", "oar", "rope", "cloth", "flag", "tarp", "shield", "bow", "rug", "drape", "curtain", "tent", "awning" };

        private const int MaxTex = 1024;

        internal static void Update()
        {
            if (!Plugin.DetailedLog.Value || !Input.GetKeyDown(KeyCode.F8)) return;
            if (ZNetScene.instance == null || Player.m_localPlayer == null) { Plugin.Log.LogInfo("[export] F8: enter a world first"); return; }
            Export();
        }

        private static void Export()
        {
            string dir = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "Wavekeeper_parts");
            string texDir = System.IO.Path.Combine(dir, "textures");
            Directory.CreateDirectory(texDir);
            Dictionary<string, string> texFiles = new Dictionary<string, string>();   // texture name -> file
            StringBuilder sb = new StringBuilder("{\"parts\":[");
            bool first = true;
            int parts = 0;
            foreach (string name in Candidates)
            {
                List<GamePart> list = GameParts.Of(name);
                foreach (GamePart p in list)
                {
                    string tex = SaveTexture(p.Mat, texDir, texFiles);
                    if (!first) sb.Append(",");
                    first = false;
                    WritePart(sb, p, tex);
                    parts++;
                }
                Plugin.Log.LogInfo("[export] " + name + ": " + list.Count + " parts");
            }
            sb.Append("]}");
            File.WriteAllText(System.IO.Path.Combine(dir, "parts.json"), sb.ToString());
            Plugin.Log.LogInfo("[export] saved " + parts + " parts and " + texFiles.Count + " textures to " + dir);

            // more prefabs that might hold a useful piece
            StringBuilder more = new StringBuilder();
            foreach (GameObject p in ZNetScene.instance.m_prefabs)
            {
                if (p == null) continue;
                string n = p.name.ToLowerInvariant();
                foreach (string k in LookFor) if (n.Contains(k)) { more.Append(" ").Append(p.name); break; }
            }
            Plugin.Log.LogInfo("[export] other prefabs that may help:" + more);
        }

        private static void WritePart(StringBuilder sb, GamePart p, string tex)
        {
            Material mat = p.Mat;
            sb.Append("{\"prefab\":\"").Append(p.Prefab).Append("\",\"path\":\"").Append(Esc(p.Path)).Append("\"");
            sb.Append(",\"mat\":\"").Append(Esc(mat != null ? mat.name : "")).Append("\",\"tex\":\"").Append(Esc(tex)).Append("\"");
            if (mat != null && mat.HasProperty("_Color")) { Color c = mat.color; sb.Append(",\"color\":[").Append(F(c.r)).Append(",").Append(F(c.g)).Append(",").Append(F(c.b)).Append(",").Append(F(c.a)).Append("]"); }
            sb.Append(",\"v\":[");
            for (int k = 0; k < p.V.Length; k++) { Vector3 q = p.V[k]; if (k > 0) sb.Append(","); sb.Append(F(q.x)).Append(",").Append(F(q.y)).Append(",").Append(F(q.z)); }
            sb.Append("],\"uv\":[");
            if (p.Uv != null) for (int k = 0; k < p.Uv.Length; k++) { Vector2 u = p.Uv[k]; if (k > 0) sb.Append(","); sb.Append(F(u.x)).Append(",").Append(F(u.y)); }
            sb.Append("],\"t\":[");
            for (int k = 0; k < p.T.Length; k++) { if (k > 0) sb.Append(","); sb.Append(p.T[k]); }
            sb.Append("]}");
        }

        private static string SaveTexture(Material mat, string texDir, Dictionary<string, string> done)
        {
            Texture tex = mat != null && mat.HasProperty("_MainTex") ? mat.mainTexture : null;
            if (tex == null) return "";
            string key = tex.name;
            string file;
            if (done.TryGetValue(key, out file)) return file;
            file = GameParts.Safe(key) + ".png";
            try
            {
                int w = Mathf.Min(MaxTex, tex.width), h = Mathf.Min(MaxTex, tex.height);
                RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                RenderTexture prev = RenderTexture.active;
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                t.Apply();
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                File.WriteAllBytes(System.IO.Path.Combine(texDir, file), ImageConversion.EncodeToPNG(t));
                Object.Destroy(t);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[export] texture " + key + ": " + e.Message); file = ""; }
            done[key] = file;
            return file;
        }

        private static string Esc(string s) { return s.Replace("\\", "\\\\").Replace("\"", "\\\""); }

        private static string F(float v) { return v.ToString("0.####", CultureInfo.InvariantCulture); }
    }
}
