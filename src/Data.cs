using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Wavekeeper
{
    // What the Board Bench editor saved (copied next to the dll at build time):
    //   board.json = the board's pieces, rider.json = where the rider stands and holds on, and the poses for each moment
    //   rest.json  = the character's standing pose, from Skysail's character export (Hips in the player's space, every
    //                bone's local rotation), the pose the editor starts from
    // All numbers are in the game's frame (the editor shows them mirrored on x, but saves them like this).
    internal class PieceDef
    {
        internal string Key, Tex, Unit;
        internal Vector3 Centre, Pos, Scale, Pivot;
        internal Quaternion Rot;
        internal Vector2 Rep;
        internal Color Tint;
        internal Dictionary<int, Vector3> Edits = new Dictionary<int, Vector3>();
        internal HashSet<int> Cut = new HashSet<int>();
        internal bool HasPivot;
    }

    internal class PoseKey
    {
        internal float Lean, Drop, Side;
        internal Dictionary<string, Vector3> Turns = new Dictionary<string, Vector3>();
    }

    internal static class Data
    {
        internal static readonly List<PieceDef> Pieces = new List<PieceDef>();
        internal static Vector3 Stand, FootL, FootR, GripL, GripR;
        internal static float Yaw = -90f;
        internal static readonly Dictionary<string, PoseKey> Keys = new Dictionary<string, PoseKey>();
        internal static Vector3 HipsPos;
        internal static Quaternion HipsRot = Quaternion.identity;
        internal static readonly Dictionary<string, Quaternion> RestLocal = new Dictionary<string, Quaternion>();
        internal static bool Loaded;

        internal static void Load(string dir)
        {
            try
            {
                ReadBoard(File.ReadAllText(Path.Combine(dir, "board.json")));
                ReadRider(File.ReadAllText(Path.Combine(dir, "rider.json")));
                ReadRest(File.ReadAllText(Path.Combine(dir, "rest.json")));
                Loaded = Pieces.Count > 0;
                Plugin.Log.LogInfo("[data] board " + Pieces.Count + " pieces, rider poses " + Keys.Count + ", rest bones " + RestLocal.Count);
            }
            catch (System.Exception e) { Plugin.Log.LogError("[data] could not read the board files next to the dll: " + e.Message); }
        }

        private static Vector3 V(object o, Vector3 fallback)
        {
            float[] f = MiniJson.Floats(o);
            return f != null && f.Length >= 3 ? new Vector3(f[0], f[1], f[2]) : fallback;
        }

        private static void ReadBoard(string json)
        {
            Dictionary<string, object> d = MiniJson.Obj(MiniJson.Parse(json));
            foreach (object o in MiniJson.Arr(MiniJson.Get(d, "pieces")))
            {
                Dictionary<string, object> p = MiniJson.Obj(o);
                PieceDef pd = new PieceDef();
                pd.Key = MiniJson.Str(MiniJson.Get(p, "key"));
                pd.Centre = V(MiniJson.Get(p, "centre"), Vector3.zero);
                pd.Pos = V(MiniJson.Get(p, "pos"), Vector3.zero);
                float[] r = MiniJson.Floats(MiniJson.Get(p, "rot"));
                pd.Rot = r != null && r.Length == 4 ? new Quaternion(r[0], r[1], r[2], r[3]) : Quaternion.identity;
                pd.Scale = V(MiniJson.Get(p, "scale"), Vector3.one);
                pd.Tex = MiniJson.Str(MiniJson.Get(p, "tex")) ?? "";
                float[] rep = MiniJson.Floats(MiniJson.Get(p, "rep"));
                pd.Rep = rep != null && rep.Length == 2 ? new Vector2(rep[0], rep[1]) : Vector2.one;
                Color c;
                pd.Tint = ColorUtility.TryParseHtmlString(MiniJson.Str(MiniJson.Get(p, "tint")) ?? "#ffffff", out c) ? c : Color.white;
                Dictionary<string, object> ed = MiniJson.Obj(MiniJson.Get(p, "edits"));
                if (ed != null) foreach (KeyValuePair<string, object> kv in ed) { int i; if (int.TryParse(kv.Key, out i)) pd.Edits[i] = V(kv.Value, Vector3.zero); }
                float[] cut = MiniJson.Floats(MiniJson.Get(p, "cut"));
                if (cut != null) foreach (float f in cut) pd.Cut.Add((int)f);
                pd.Unit = MiniJson.Str(MiniJson.Get(p, "unit")) ?? "";
                object pv = MiniJson.Get(p, "pivot");
                if (pv != null) { pd.Pivot = V(pv, Vector3.zero); pd.HasPivot = true; }
                if (!string.IsNullOrEmpty(pd.Key)) Pieces.Add(pd);
            }
        }

        private static void ReadRider(string json)
        {
            Dictionary<string, object> d = MiniJson.Obj(MiniJson.Parse(json));
            Stand = V(MiniJson.Get(d, "stand"), Vector3.zero);
            Yaw = MiniJson.Num(MiniJson.Get(d, "yaw"), -90f);
            Dictionary<string, object> feet = MiniJson.Obj(MiniJson.Get(d, "feet")), grips = MiniJson.Obj(MiniJson.Get(d, "grips"));
            FootL = V(MiniJson.Get(feet, "L"), Vector3.zero); FootR = V(MiniJson.Get(feet, "R"), Vector3.zero);
            GripL = V(MiniJson.Get(grips, "L"), Vector3.zero); GripR = V(MiniJson.Get(grips, "R"), Vector3.zero);
            Dictionary<string, object> keys = MiniJson.Obj(MiniJson.Get(d, "keys"));
            if (keys == null) return;
            foreach (KeyValuePair<string, object> kv in keys)
            {
                Dictionary<string, object> k = MiniJson.Obj(kv.Value);
                PoseKey pk = new PoseKey { Lean = MiniJson.Num(MiniJson.Get(k, "lean")), Drop = MiniJson.Num(MiniJson.Get(k, "drop")), Side = MiniJson.Num(MiniJson.Get(k, "side")) };
                Dictionary<string, object> pose = MiniJson.Obj(MiniJson.Get(k, "pose"));
                if (pose != null) foreach (KeyValuePair<string, object> b in pose) pk.Turns[b.Key] = V(b.Value, Vector3.zero);
                Keys[kv.Key] = pk;
            }
        }

        private static void ReadRest(string json)
        {
            Dictionary<string, object> d = MiniJson.Obj(MiniJson.Parse(json));
            HipsPos = V(MiniJson.Get(d, "hipsPos"), new Vector3(0f, 0.9f, 0f));
            float[] hr = MiniJson.Floats(MiniJson.Get(d, "hipsRot"));
            if (hr != null && hr.Length == 4) HipsRot = new Quaternion(hr[0], hr[1], hr[2], hr[3]);
            Dictionary<string, object> lr = MiniJson.Obj(MiniJson.Get(d, "lr"));
            if (lr != null) foreach (KeyValuePair<string, object> kv in lr)
            {
                float[] q = MiniJson.Floats(kv.Value);
                if (q != null && q.Length == 4) RestLocal[kv.Key] = new Quaternion(q[0], q[1], q[2], q[3]);
            }
        }
    }
}
