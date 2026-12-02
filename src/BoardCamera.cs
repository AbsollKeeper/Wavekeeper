using HarmonyLib;
using UnityEngine;

namespace Wavekeeper
{
    // On the board (the user, 2026-11-29):
    //   - the camera sits over the shoulder and close to the body, not far behind like on a ship; it glides there and back
    //     (BlendTime) when you get on and off; the scroll zooms as usual, out to Close at most;
    //   - the game's camera shakes are softer while jumping and landing (ShakeOnBoard);
    //   - the speed indicator (the game's ship controls HUD) sits low in the middle of the screen, not on the board
    //     (the game puts it where the ship's m_controlGuiPos shows on screen, which on the board is mid-screen);
    //   - the jump bar is drawn just right of that indicator (Surf.DrawBar uses HudPos).
    [HarmonyPatch]
    internal static class BoardCamera
    {
        // While riding, the arrow keys move the camera (left/right = side, up/down = height); the values show on screen for a
        // moment and are kept in BepInEx/config/Wavekeeper_camera.txt ("side height"). Zoom is the scroll, out to Close at most.
        // (the user, 2026-11-29: a player feature, not a tuning tool)
        private const float Close = 6f;                                     // on the board the scroll zooms out at most this far (m)
        private const float BlendTime = 0.6f;                               // seconds to glide between the normal and the board camera
        private static float _blend;                                        // 0 normal camera .. 1 board camera
        private static Vector3 Shoulder = new Vector3(0.6f, 0.15f, 0f);     // in the look frame: right, up
        private static float _shownUntil;
        private static bool _loaded;
        private static string FilePath { get { return System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "Wavekeeper_camera.txt"); } }
        private const float HudHeight = 0.24f;                              // the indicator's height, share of the screen from the bottom

        internal static bool Riding()
        {
            Player p = Player.m_localPlayer;
            return p != null && p.IsAttached() && Board.IsBoard(p.GetControlledShip());
        }

        internal static void Tune()
        {
            if (!_loaded)
            {
                _loaded = true;
                try
                {
                    if (System.IO.File.Exists(FilePath))
                    {
                        string[] v = System.IO.File.ReadAllText(FilePath).Trim().Split(' ');
                        var ci = System.Globalization.CultureInfo.InvariantCulture;
                        Shoulder = new Vector3(Mathf.Clamp(float.Parse(v[0], ci), -2f, 2f), Mathf.Clamp(float.Parse(v[1], ci), -1.5f, 2f), 0f);
                    }
                }
                catch (System.Exception e) { Plugin.Log.LogWarning("camera file: " + e.Message); }
            }
            _blend = Mathf.MoveTowards(_blend, Riding() ? 1f : 0f, Time.deltaTime / BlendTime);
            if (!Riding() || Console.IsVisible() || Chat.instance != null && Chat.instance.HasFocus()) return;
            float d = Time.deltaTime * 0.8f;   // m per second held
            Vector3 before = Shoulder;
            if (Input.GetKey(KeyCode.RightArrow)) Shoulder.x += d;
            if (Input.GetKey(KeyCode.LeftArrow)) Shoulder.x -= d;
            if (Input.GetKey(KeyCode.UpArrow)) Shoulder.y += d;
            if (Input.GetKey(KeyCode.DownArrow)) Shoulder.y -= d;
            Shoulder.x = Mathf.Clamp(Shoulder.x, -2f, 2f);
            Shoulder.y = Mathf.Clamp(Shoulder.y, -1.5f, 2f);
            if (Shoulder != before)
            {
                _shownUntil = Time.time + 3f;
                try { System.IO.File.WriteAllText(FilePath, string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.00} {1:0.00}", Shoulder.x, Shoulder.y)); }
                catch { }
            }
        }

        internal static void DrawTune()
        {
            if (Time.time > _shownUntil || Event.current == null || Event.current.type != EventType.Repaint) return;
            string t = string.Format(System.Globalization.CultureInfo.InvariantCulture, "Camera  side {0:0.00}   height {1:0.00}", Shoulder.x, Shoulder.y);
            GUIStyle st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(22f * Screen.height / 1080f), alignment = TextAnchor.MiddleCenter };
            Rect r = new Rect(0f, Screen.height * 0.12f, Screen.width, 40f);
            GUI.color = Color.black; GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), t, st);
            GUI.color = Color.white; GUI.Label(r, t, st);
        }

        // the indicator's centre in screen pixels (y up)
        internal static Vector2 HudPos() { return new Vector2(Screen.width * 0.5f, Screen.height * HudHeight); }

        [HarmonyPatch(typeof(GameCamera), "GetCameraOffset"), HarmonyPostfix]
        private static void OverShoulder(GameCamera __instance, Player player, float ___m_distance, ref Vector3 __result)
        {
            if (_blend <= 0f || ___m_distance <= 0f || player == null || player != Player.m_localPlayer) return;
            // in a level frame turned with the look (no roll): the board's rocking doesn't swing the camera
            Vector3 f = player.m_eye.forward; 
            Quaternion look = f.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(f, Vector3.up) : player.m_eye.rotation;
            __result = Vector3.Lerp(__result, look * Shoulder, Mathf.SmoothStep(0f, 1f, _blend));
        }

        // Zoom: the scroll works as usual; on the board the distance itself is held at Close at most (eased in on getting on),
        // so scrolling in or out answers at once (before, the game's own far distance hid under the cap and the scroll seemed dead).
        [HarmonyPatch(typeof(GameCamera), "GetCameraPosition"), HarmonyPrefix]
        private static void Near(float dt, ref float ___m_distance)
        {
            if (Riding() && ___m_distance > Close) ___m_distance = Mathf.MoveTowards(___m_distance, Close, 8f * dt);
        }

        // The camera follows the board's attach point, which the board's interpolated body draws smoothly every frame. The game
        // follows the attached player, who is moved only in physics steps: the board and rider shook against the camera
        // (the user, 2026-11-29: "como se a posição do barco não fosse smooth").
        [HarmonyPatch(typeof(GameCamera), "GetOffsetedEyePos"), HarmonyPostfix]
        private static void SmoothEye(ref Vector3 __result)
        {
            Player p = Player.m_localPlayer;
            if (_blend <= 0f || p == null || !p.IsAttached()) return;
            Transform at = p.GetAttachPoint();
            if (at == null || !Board.IsBoard(at.GetComponentInParent<Ship>())) return;
            Vector3 spot = RiderRoot.LocalSpot(at);   // the spot without a trick's turn: a flip doesn't swing the camera
            __result += (spot - p.transform.position) * Mathf.SmoothStep(0f, 1f, _blend);
        }

        private const float DriftShake = 0.1f;
        private const float ShakeOnBoard = 0.3f;   // the landing splash shook the camera too hard (the user, 2026-11-29)

        [HarmonyPatch(typeof(GameCamera), "AddShake"), HarmonyPrefix]
        private static void SoftShake(ref float strength)
        {
            if (Riding() && (Surf.InAir || Time.time - Surf.LandAt < 1f)) strength *= ShakeOnBoard;
            if (Riding() && Drift.Quiet) strength *= DriftShake;   // drifting and its burst: almost no shake (the user, 2026-12-01)
        }

        // The game tilts the camera with the ship's rocking, and the closer the camera the less it smooths that: right over the
        // shoulder the camera shook with every little rock of the board on the water (the user, 2026-11-29). On the board the
        // horizon stays level.
        private static Quaternion _untilted;

        [HarmonyPatch(typeof(GameCamera), "ApplyCameraTilt"), HarmonyPrefix]
        private static void BeforeTilt(Quaternion rot) { _untilted = rot; }

        [HarmonyPatch(typeof(GameCamera), "ApplyCameraTilt"), HarmonyPostfix]
        private static void NoTilt(ref Quaternion rot)
        {
            if (_blend > 0f) rot = Quaternion.Slerp(rot, _untilted, Mathf.SmoothStep(0f, 1f, _blend));
        }

        [HarmonyPatch(typeof(Hud), "UpdateShipHud"), HarmonyPostfix]
        private static void LowHud(GameObject ___m_shipControlsRoot)
        {
            if (___m_shipControlsRoot == null || !___m_shipControlsRoot.activeSelf || !Riding()) return;
            Vector2 p = HudPos();
            ___m_shipControlsRoot.transform.position = new Vector3(p.x, p.y, 0f);
        }
    }
}
