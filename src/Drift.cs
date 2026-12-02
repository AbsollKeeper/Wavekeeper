using UnityEngine;

namespace Wavekeeper
{
    // Drifting, like a kart (the user, 2026-12-01): hold the right mouse button while turning with A/D. The board slides
    // into the turn and throws sparks that change colour the longer you hold it: blue, then orange, then purple. Let go
    // of the button and you get a short speed burst, longer for each colour. It is its own burst, on top of the wave rush
    // (the jumps' combo stays only for jumps and tricks).
    //   While drifting the turn stays on: A/D with the drift turns tighter, against it wider.
    //   A jump, a stop or slowing down too much ends the drift with no burst.
    // Only the rider's game drives it; the sparks show on every game (the board's "wk_drift").
    internal static class Drift
    {
        // --- the numbers (code constants, not cfg)
        private const float MinSpeed = 4f, KeepSpeed = 2.5f;                 // m/s forward to start / to keep drifting
        private static readonly float[] LevelAt = { 0.8f, 1.8f, 3f };        // seconds of drifting for blue, orange, purple
        private static readonly float[] BurstSecs = { 1f, 2f, 3f };          // how long each colour's burst lasts
        private static readonly float[] BurstKick = { 3f, 5f, 7f };          // m/s over the burst speed at once when it fires
        internal const float BurstBoost = 0.35f;                             // +35% speed while the burst runs
        // The user, 2026-12-01: the drift turned in circles on its own, and far too fast. Now it turns only while A/D is
        // held (into the drift full, against it a little), stops turning the moment you let go of A/D (even holding the
        // button), and turns slower than a normal turn.
        private const float AgainstSteer = 0.45f;                            // rudder share steering against the drift
        internal const float StopYaw = 360f;                                 // degrees per second each second taken off the turn with no A/D
        private const float SideGrip = 0.35f;                                // share of the sideways water grip while sliding
        internal const float MaxYaw = 35f;                                   // degrees per second at most while drifting (a normal turn: 45)

        internal const string ZKey = "wk_drift";                            // side * (level + 1); 0 = not drifting

        private static Ship _ship;
        private static bool _active;
        private static int _side, _level, _sent, _steer;
        private static float _time, _boostUntil, _burstAt = -10f;

        internal static bool Active(Ship ship) { return _active && ship == _ship; }
        internal static bool Quiet { get { return _active || Time.time - _burstAt < 1.5f; } }   // drifting, or just fired a burst
        internal static bool Bursting(Ship ship) { return ship != null && ship == _ship && Time.time < _boostUntil; }
        internal static int Side { get { return _side; } }
        internal static bool Steering(Ship ship) { return Active(ship) && _steer != 0; }

        internal static float BoostFor(Ship ship)
        {
            return ship != null && ship == _ship && Time.time < _boostUntil ? BurstBoost : 0f;
        }

        internal static float SideGripFor(Ship ship) { return Active(ship) ? SideGrip : 1f; }

        // the rudder while drifting: only while A/D is held
        internal static float Steer(Ship ship, float want)
        {
            if (!Active(ship)) return want;
            return want * _side >= 0f ? want : want * AgainstSteer;          // no A/D = no turn
        }

        internal static void Tick(Ship ship, Rigidbody body, ZNetView nview, bool afloat)
        {
            if (ship != _ship) { End(nview, false); _ship = ship; _boostUntil = 0f; }
            float now = Time.time;
            bool typing = Chat.instance != null && Chat.instance.HasFocus();
            bool held = !typing && (ZInput.GetButton("Block") || ZInput.GetButton("JoyBlock"));
            int steer = typing ? 0 : (ZInput.GetButton("Right") ? 1 : 0) - (ZInput.GetButton("Left") ? 1 : 0);
            _steer = steer;
            int stage = (int)ship.GetSpeedSetting();
            Vector3 fwd = ship.transform.forward; fwd.y = 0f; fwd.Normalize();
            float v = body != null ? Vector3.Dot(body.linearVelocity, fwd) : 0f;

            if (!_active)
            {
                if (held && steer != 0 && afloat && !Surf.InAir && stage >= 2 && v >= MinSpeed)
                {
                    _active = true; _side = steer; _time = 0f; _level = 0;
                    Plugin.Debug("[drift] start to the " + (_side > 0 ? "right" : "left") + " at " + v.ToString("0.0") + " m/s");
                    Send(nview);
                }
                return;
            }

            if (Surf.InAir || stage < 2 || v < KeepSpeed) { Plugin.Debug("[drift] broken (jump, stop or too slow): no burst"); End(nview, false); return; }
            if (!held) { End(nview, true, ship, body); return; }

            _time += Time.deltaTime;
            int lv = 0;
            for (int i = 0; i < LevelAt.Length; i++) if (_time >= LevelAt[i]) lv = i + 1;
            if (lv != _level)
            {
                _level = lv;
                Plugin.Debug("[drift] sparks " + Colour(lv));
                Send(nview);
            }
        }

        internal static void Cancel(ZNetView nview) { if (_active) { Plugin.Debug("[drift] called off"); End(nview, false); } }

        private static void End(ZNetView nview, bool burst, Ship ship = null, Rigidbody body = null)
        {
            if (!_active) return;
            int lv = _level;
            _active = false; _level = 0; _time = 0f;
            Send(nview);
            if (!burst || lv <= 0 || ship == null) { if (burst) Plugin.Debug("[drift] let go before the sparks: no burst"); return; }
            _boostUntil = Time.time + BurstSecs[lv - 1];
            _burstAt = Time.time;
            if (body != null && nview != null && nview.IsValid() && nview.IsOwner())
            {
                // the user, 2026-12-01: the burst didn't seem to work. The drift leaves the board slow and sliding sideways,
                // so the burst launches it straight ahead: at least its burst speed, plus the kick (it may go past the top
                // speed while the burst runs; Board doesn't brake it then).
                Vector3 fwd = ship.transform.forward; fwd.y = 0f; fwd.Normalize();
                Vector3 v = body.linearVelocity;
                Vector3 flat = new Vector3(v.x, 0f, v.z);
                float sp = Mathf.Max(flat.magnitude, Board.WaveTarget(ship)) + BurstKick[lv - 1];
                body.linearVelocity = fwd * sp + Vector3.up * v.y;
            }
            Vector3 at = ship.transform.position;
            if (ship.m_waterImpactEffect != null) ship.m_waterImpactEffect.Create(at - ship.transform.forward * 1.2f, Quaternion.identity);
            Surf.Spawn("sfx_fishingrod_swing", at, 1f);
            Plugin.Debug("[drift] " + Colour(lv) + " burst: +" + (BurstBoost * 100f).ToString("0") + "% for " + BurstSecs[lv - 1] + " s, kick " + BurstKick[lv - 1] + " m/s");
        }

        private static string Colour(int lv) { return lv == 1 ? "blue" : lv == 2 ? "orange" : lv == 3 ? "purple" : "none"; }

        private static void Send(ZNetView nview)
        {
            int want = _active ? _side * (_level + 1) : 0;
            if (want == _sent || nview == null || !nview.IsValid()) return;
            if (nview.IsOwner()) nview.GetZDO().Set(ZKey, want);
            _sent = want;
        }
    }
}
