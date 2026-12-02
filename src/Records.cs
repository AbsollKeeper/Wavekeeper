using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace Wavekeeper
{
    // Wave Records (the user, 2026-12-01): a leaderboard of the best trick jumps on this world, shared by the riders who
    // have the mod, passed along by proximity.
    //  - Your best jump (TrickShow's total: points x the rush's X) is kept on your character, per world.
    //  - Your character carries a short list (the best Share riders you know, you included) in its network data. When
    //    you are near another rider with the mod, the game already sends you their character, so you read their list
    //    and keep the better score of each rider: scores pass from rider to rider like word of mouth.
    //  - Opened from the shared I wheel (KeepWheel) as "Wave Records".
    [HarmonyPatch]
    internal static class Records
    {
        internal static bool Open;

        private const int Share = 30;                 // riders carried on your character
        private const float ReadEvery = 3f, SendEvery = 5f;
        private const string ZKey = "wk_records";
        private const string SaveKey = "Wavekeeper_records_";
        private const string OldBestKey = "Wavekeeper_bestTrick_";

        internal class Entry { public long Id; public string Name; public int Score; public float X; public long Day; }

        private static readonly Dictionary<long, Entry> Table = new Dictionary<long, Entry>();
        private static readonly List<Entry> Sorted = new List<Entry>();
        private static string _world;
        private static Player _for;
        private static bool _dirty, _sendDirty;
        private static float _nextRead, _nextSend;
        private static readonly Dictionary<long, string> _seen = new Dictionary<long, string>();   // last list read from each rider

        private static string World() { return ZNet.instance != null ? ZNet.instance.GetWorldUID().ToString(CultureInfo.InvariantCulture) : "0"; }

        private static long Today() { return (long)(DateTime.UtcNow - new DateTime(2026, 1, 1)).TotalDays; }

        // ------------------------------------------------------------ keeping it

        private static void Load(Player p)
        {
            string w = World();
            if (p == _for && w == _world) return;
            _for = p; _world = w;
            Table.Clear(); _seen.Clear();
            string raw;
            if (p.m_customData.TryGetValue(SaveKey + w, out raw)) Merge(raw, false);
            // the best from before the leaderboard (TrickShow kept only a number)
            string old;
            int got;
            if (p.m_customData.TryGetValue(OldBestKey + w, out old) && int.TryParse(old, out got))
            {
                Entry me = Mine(p);
                if (got > me.Score) { me.Score = got; me.Day = Today(); }
                p.m_customData.Remove(OldBestKey + w);
                _dirty = true;
            }
            Sort();
            _sendDirty = true;
            Plugin.Debug("[records] " + Table.Count + " riders known on this world");
        }

        private static Entry Mine(Player p)
        {
            Entry e;
            long id = p.GetPlayerID();
            if (!Table.TryGetValue(id, out e)) { e = new Entry { Id = id, Name = Clean(p.GetPlayerName()) }; Table[id] = e; }
            e.Name = Clean(p.GetPlayerName());
            return e;
        }

        // a landed trick jump: true when it beats your best
        internal static bool Submit(int score, float x)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return false;
            Load(p);
            Entry me = Mine(p);
            bool had = me.Score > 0;
            if (score <= me.Score) return false;
            me.Score = score; me.X = x; me.Day = Today();
            _dirty = true; _sendDirty = true;
            Sort();
            return had;
        }

        private static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "?";
            s = s.Replace('|', ' ').Replace(';', ' ').Trim();
            return s.Length > 24 ? s.Substring(0, 24) : s;
        }

        private static string Pack(int max)
        {
            StringBuilder sb = new StringBuilder();
            int n = 0;
            foreach (Entry e in Sorted)
            {
                if (n++ >= max) break;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(e.Id.ToString(CultureInfo.InvariantCulture)).Append('|').Append(e.Name).Append('|')
                  .Append(e.Score.ToString(CultureInfo.InvariantCulture)).Append('|').Append(e.X.ToString("0.#", CultureInfo.InvariantCulture)).Append('|')
                  .Append(e.Day.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        // keeps the better score of each rider; true when anything changed
        private static bool Merge(string raw, bool fromOthers)
        {
            if (string.IsNullOrEmpty(raw)) return false;
            bool changed = false;
            long me = Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : 0L;
            foreach (string part in raw.Split(';'))
            {
                string[] f = part.Split('|');
                if (f.Length < 5) continue;
                long id; int score; float x; long day;
                if (!long.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out id) || id == 0L) continue;
                if (!int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out score) || score <= 0) continue;
                float.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out x);
                long.TryParse(f[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out day);
                if (fromOthers && id == me) continue;   // nobody else tells you your own score
                Entry e;
                if (!Table.TryGetValue(id, out e)) { Table[id] = new Entry { Id = id, Name = Clean(f[1]), Score = score, X = x, Day = day }; changed = true; continue; }
                if (score > e.Score) { e.Score = score; e.X = x; e.Day = day; e.Name = Clean(f[1]); changed = true; }
            }
            return changed;
        }

        private static void Sort()
        {
            Sorted.Clear();
            Sorted.AddRange(Table.Values);
            Sorted.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        }

        // every frame from Plugin.Update: read the riders around you now and then, save and share what changed
        internal static void Update()
        {
            Player p = Player.m_localPlayer;
            if (p == null) { Open = false; return; }
            Load(p);
            if (Open && (p.IsDead() || InventoryGui.IsVisible() || Minimap.IsOpen() || Menu.IsVisible() || StoreGui.IsVisible())) Open = false;
            float now = Time.time;
            if (now >= _nextRead)
            {
                _nextRead = now + ReadEvery;
                bool changed = false;
                foreach (Player o in Player.GetAllPlayers())
                {
                    if (o == null || o == p) continue;
                    ZNetView nv = o.GetComponent<ZNetView>();
                    ZDO z = nv != null && nv.IsValid() ? nv.GetZDO() : null;
                    string raw = z != null ? z.GetString(ZKey, "") : "";
                    if (raw.Length == 0) continue;
                    long id = o.GetPlayerID();
                    string was;
                    if (_seen.TryGetValue(id, out was) && was == raw) continue;
                    _seen[id] = raw;
                    if (Merge(raw, true)) { changed = true; Plugin.Debug("[records] new scores from " + o.GetPlayerName()); }
                }
                if (changed) { Sort(); _dirty = true; _sendDirty = true; }
            }
            if (_dirty)
            {
                _dirty = false;
                p.m_customData[SaveKey + _world] = Pack(int.MaxValue);
            }
            if (_sendDirty && now >= _nextSend)
            {
                _nextSend = now + SendEvery;
                _sendDirty = false;
                ZNetView nv = p.GetComponent<ZNetView>();
                if (nv != null && nv.IsValid() && nv.IsOwner()) nv.GetZDO().Set(ZKey, Pack(Share));
            }
        }

        internal static void Show(Player p)
        {
            Load(p);
            _scroll = Vector2.zero;
            Open = true;
        }

        // ------------------------------------------------------------ the window (the Recipe Book's look, COMO-FAZEMOS-MODS 7b)

        private static GUIStyle _bg, _panel, _title, _text, _small, _right, _num, _close, _rowMe;
        private static bool _fonted;
        private static Vector2 _scroll;
        private const float W = 640f, H = 600f;
        private static readonly Color Gold = new Color(1f, 0.82f, 0.45f);

        private static void Styles()
        {
            if (_bg == null || _bg.normal.background == null)
            {
                _bg = new GUIStyle(GUI.skin.box) { border = new RectOffset(2, 2, 2, 2), normal = { background = Skin.Framed(new Color(0.08f, 0.07f, 0.06f, 0.94f), new Color(0.95f, 0.72f, 0.3f, 0.55f)) } };
                _panel = new GUIStyle(GUI.skin.box) { border = Skin.InsetBorder, normal = { background = Skin.Inset() }, padding = new RectOffset(8, 8, 8, 8) };
                _title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, normal = { textColor = Gold } };
                _text = new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = new Color(0.92f, 0.9f, 0.85f) } };
                _small = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = new Color(0.7f, 0.68f, 0.62f) } };
                _right = new GUIStyle(_text) { alignment = TextAnchor.MiddleRight };
                _num = new GUIStyle(_text) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold, normal = { textColor = Gold } };
                _rowMe = new GUIStyle(GUI.skin.box) { border = new RectOffset(2, 2, 2, 2), normal = { background = Skin.Framed(new Color(1f, 0.75f, 0.3f, 0.18f), new Color(0.95f, 0.72f, 0.3f, 0.5f)) } };
                _close = Skin.Small(new GUIStyle(GUI.skin.button) { fontSize = 15 });
                _fonted = false;
            }
            if (!_fonted) _fonted = Skin.Fonts(_bg, _panel, _title, _text, _small, _right, _num, _close);
        }

        internal static void Draw()
        {
            if (!Open || Player.m_localPlayer == null) return;
            Styles();
            Skin.Push();
            float s = Screen.height / 1080f * Plugin.RecordsScale.Value;
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
            float sw = Screen.width / s, sh = Screen.height / s;
            Rect win = new Rect((sw - W) / 2f, (sh - H) / 2f, W, H);
            Skin.Back(win);   // textured back (7b step 3)

            GUILayout.BeginArea(new Rect(win.x + 14, win.y + 10, W - 28, H - 20));
            GUILayout.BeginHorizontal();
            GUILayout.Label("Wave Records", _title);
            GUILayout.FlexibleSpace();
            GUILayout.Label(Sorted.Count + (Sorted.Count == 1 ? " rider" : " riders") + "   ·   " + Plugin.RecordsKey.Value + " or Esc to close", _small);
            if (GUILayout.Button("✕", _close, GUILayout.Width(32), GUILayout.Height(26))) Open = false;
            GUILayout.EndHorizontal();
            Rule(0.35f);
            GUILayout.Space(4);
            GUILayout.Label("The best trick jump of each rider on this world: the jump's trick points times the wave rush's X when it lands. Scores pass from rider to rider when you meet.", _small);
            GUILayout.Space(6);

            GUILayout.BeginHorizontal();
            GUILayout.Label("#", _small, GUILayout.Width(36));
            GUILayout.Label("Rider", _small);
            GUILayout.FlexibleSpace();
            GUILayout.Label("Combo", _small, GUILayout.Width(70));
            GUILayout.Label("Best jump", _small, GUILayout.Width(110));
            GUILayout.Label("When", _small, GUILayout.Width(90));
            GUILayout.EndHorizontal();

            _scroll = GUILayout.BeginScrollView(_scroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar, _panel);
            if (Sorted.Count == 0) GUILayout.Label("No records yet. Land a trick (hold A/D or W/S in the air after a jump) and come back.", _small);
            long me = Player.m_localPlayer.GetPlayerID();
            long today = Today();
            for (int i = 0; i < Sorted.Count; i++)
            {
                Entry e = Sorted[i];
                Rect r = GUILayoutUtility.GetRect(10f, 30f, GUILayout.ExpandWidth(true), GUILayout.Height(30f));
                if (e.Id == me) GUI.Box(r, GUIContent.none, _rowMe);
                Color medal = i == 0 ? new Color(1f, 0.84f, 0.3f) : i == 1 ? new Color(0.8f, 0.82f, 0.86f) : i == 2 ? new Color(0.85f, 0.55f, 0.3f) : new Color(0.7f, 0.68f, 0.62f);
                Color keep = GUI.color;
                GUI.color = medal;
                GUI.Label(new Rect(r.x + 6, r.y + 4, 30, 22), (i + 1).ToString(), _text);
                GUI.color = keep;
                GUI.Label(new Rect(r.x + 40, r.y + 4, r.width - 320, 22), e.Name + (e.Id == me ? "  (you)" : ""), _text);
                GUI.Label(new Rect(r.xMax - 280, r.y + 4, 60, 22), e.X > 0f ? "x" + e.X.ToString("0.#", CultureInfo.InvariantCulture) : "", _right);
                GUI.Label(new Rect(r.xMax - 210, r.y + 4, 110, 22), e.Score.ToString("N0", CultureInfo.InvariantCulture), _num);
                long d = today - e.Day;
                GUI.Label(new Rect(r.xMax - 96, r.y + 4, 90, 22), d <= 0 ? "today" : d == 1 ? "yesterday" : d + " days ago", _right);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            Skin.Pop();
            GUI.matrix = old;
        }

        private static void Rule(float alpha)
        {
            Rect r = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true), GUILayout.Height(1f));
            Skin.Line(r, new Color(Skin.Gold.r, Skin.Gold.g, Skin.Gold.b, alpha));
        }

        // ------------------------------------------------------------ while the window or the wheel is open: free mouse, no walking, looking or zooming; Esc closes

        private static bool Busy { get { return Open || KeepWheel.Open; } }

        [HarmonyPatch(typeof(GameCamera), "UpdateMouseCapture"), HarmonyPostfix]
        private static void FreeCursor()
        {
            if (!Busy) return;
            ZCursor.LockState = CursorLockMode.None;
            ZCursor.Show();
        }

        [HarmonyPatch(typeof(PlayerController), "TakeInput"), HarmonyPrefix]
        private static bool NoControl(ref bool __result)
        {
            if (!Busy) return true;
            __result = false;
            return false;
        }

        [HarmonyPatch(typeof(Player), "TakeInput"), HarmonyPrefix]
        private static bool NoHotkeys(ref bool __result)
        {
            if (!Busy) return true;
            __result = false;
            return false;
        }

        [HarmonyPatch(typeof(ZInput), "GetMouseScrollWheel"), HarmonyPrefix]
        private static bool NoZoom(ref float __result)
        {
            if (!Busy) return true;
            __result = 0f;
            return false;
        }

        [HarmonyPatch(typeof(ZInput), "Internal_GetMouseScrollWheel"), HarmonyPrefix]
        private static bool NoZoomInner(ref float __result) { return NoZoom(ref __result); }

        [HarmonyPatch(typeof(Menu), "Update"), HarmonyPrefix]
        private static bool EscCloses()
        {
            if (Busy && ZInput.GetKeyDown(KeyCode.Escape)) { Open = false; KeepWheel.Open = false; return false; }
            return true;
        }
    }

    // What Wavekeeper puts on the shared I wheel (KeepWheel.cs). The other mods read this class by reflection, so its
    // name, namespace and public static methods must stay as they are.
    public static class KeepWheelEntry
    {
        public static string Label() { return "Wave Records"; }
        public static int Order() { return 1; }
        public static KeyCode Key() { return Plugin.RecordsKey.Value.MainKey; }
        public static Sprite Icon() { return Rush.Icon; }
        public static void Show(Player p) { Records.Show(p); }
        public static bool Visible() { return Records.Open; }
        public static void Hide() { Records.Open = false; }

        internal static bool KeyDown() { return Plugin.RecordsKey.Value.IsDown(); }
        internal static void Debug(string s) { Plugin.Debug(s); }
        internal static void Warn(string s) { Plugin.Log.LogWarning(s); }
    }
}
