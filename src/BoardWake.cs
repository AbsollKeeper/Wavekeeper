using System.Collections.Generic;
using UnityEngine;

namespace Wavekeeper
{
    // The wake (the user, 2026-11-29): the game's own foam behind a moving board, widened (MakeTrail). Another
    // board riding in that trail gets a slipstream: its wave speed (and top speed) +25%, so a friend can catch up.
    // Every player sees every wake (the path is read from how the board moves); each rider checks the other boards' paths.
    internal class BoardWake : MonoBehaviour
    {
        private const float MinSpeed = 3f;            // m/s: slower boards leave no wake
        private const float Keep = 4f;                // seconds of path kept (and how long the drawn wake lasts)
        private const float Step = 0.15f;             // seconds between path points
        private const float Near = 2.5f;              // m from the path to be in the slipstream
        private const float Fresh = 0.3f;             // the newest bit of path (right under the board) doesn't count
        internal const float SlipBoost = 0.25f;       // +25% speed in a slipstream

        private static readonly List<BoardWake> All = new List<BoardWake>();
        private readonly List<Vector4> _path = new List<Vector4>();   // xyz position, w time
        private Ship _ship;
        private Vector3 _last;
        private float _speed, _next;
        private bool _has;

        internal static BoardWake On(Transform board)
        {
            BoardWake w = board.GetComponent<BoardWake>();
            if (w != null) return w;
            w = board.gameObject.AddComponent<BoardWake>();
            w._ship = board.GetComponent<Ship>();
            w.MakeTrail();
            return w;
        }

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        // The look (the user, 2026-11-30): our own drawn trail is gone (it looked hand-drawn); the game's own foam (the
        // raft's speed-wake particles, ShipEffects.m_speedWakeRoot) stays, each foam puff growing up to Spread times as it
        // ages, so the wake stays narrow at the board and opens wide behind it.
        private const float Spread = 5f;
        private const float Density = 0.35f;          // share of the game's foam puffs kept
        private const float Length = 2f;              // the wake trails this many times longer than the game's
        // Foam follows speed (the user, 2026-11-30: thick when stopped, thin when fast): puffs per second grow with
        // speed, so there are about as many per metre of water whatever the speed. RefSpeed is where the rate is Density.
        private const float RefSpeed = 8f, MaxRate = 3f, NoFoamBelow = 2f;   // m/s: slower than this, no new foam (the user, 2026-11-30)
        private class Foam { public ParticleSystem Ps; public float Time, Distance; public bool Ring; }
        private readonly List<Foam> _foam = new List<Foam>();
        private float _rateShown = 1f;
        private float _foamSpeed;
        private Rigidbody _body;
        private GameObject _splash;   // the game's splashes around the hull, on whenever someone is aboard: ours to switch now   // starts "on", so a board that spawns still turns its foam off

        private void MakeTrail()
        {
            ShipEffects fx = GetComponentInChildren<ShipEffects>(true);
            if (fx == null || fx.m_speedWakeRoot == null) { Plugin.Log.LogWarning("[wake] the board has no game wake to widen"); return; }
            // the game starts its foam at a crawl (ShipEffects.SetWake: speed > m_minimumWakeVel): not below NoFoamBelow
            Plugin.Debug("[wake] the game's foam starts at " + fx.m_minimumWakeVel.ToString("0.##") + " m/s, now " + NoFoamBelow);
            fx.m_minimumWakeVel = Mathf.Max(fx.m_minimumWakeVel, NoFoamBelow);
            // the other foam (the user, 2026-11-30: it stayed on while stopped, even after getting off): the game shows
            // its hull splashes whenever a player is aboard, standing beside the board included. They go with speed too.
            if (fx.m_splashEffects != null)
            {
                _splash = fx.m_splashEffects;
                fx.m_splashEffects = null;
                Plugin.Debug("[wake] hull splashes " + _splash.name + " (" + _splash.GetComponentsInChildren<ParticleSystem>(true).Length + " particle systems) follow the board's speed");
            }
            int n = 0;
            foreach (ParticleSystem ps in fx.m_speedWakeRoot.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
                AnimationCurve was = sol.enabled && sol.size.mode == ParticleSystemCurveMode.Curve ? sol.size.curve : null;
                float mul = sol.enabled ? sol.sizeMultiplier : 1f;
                Keyframe[] keys = new Keyframe[9];
                for (int i = 0; i < keys.Length; i++)
                {
                    float t = i / (float)(keys.Length - 1);
                    float before = was != null ? was.Evaluate(t) : (sol.enabled && sol.size.mode == ParticleSystemCurveMode.Constant ? sol.size.constant : 1f);
                    keys[i] = new Keyframe(t, before * Mathf.Lerp(1f, Spread, t));
                }
                sol.enabled = true;
                sol.separateAxes = false;
                sol.size = new ParticleSystem.MinMaxCurve(was != null ? mul : 1f, new AnimationCurve(keys));
                // fewer puffs (the user, 2026-11-30: "muito efeito por m²"): the wider each puff, the fewer are needed
                ParticleSystem.EmissionModule em = ps.emission;
                _foam.Add(new Foam { Ps = ps, Time = em.rateOverTimeMultiplier, Distance = em.rateOverDistanceMultiplier * Density });
                em.rateOverTimeMultiplier *= Density;
                em.rateOverDistanceMultiplier *= Density;
                // twice as long (the user, 2026-11-30): each puff lives twice as long, so it still ends Spread times wide
                ParticleSystem.MainModule main = ps.main;
                main.startLifetimeMultiplier *= Length;
                // stopping our foam must not destroy it: the game keeps using these systems (stop action Destroy
                // flooded the log with errors from ShipEffects.SetWake, the user, 2026-11-30)
                main.stopAction = ParticleSystemStopAction.None;
                // a faint gold touch (the user, 2026-11-30)
                ParticleSystem.MinMaxGradient c = main.startColor;
                if (c.mode == ParticleSystemGradientMode.Color) main.startColor = Gilded(c.color);
                else if (c.mode == ParticleSystemGradientMode.TwoColors) main.startColor = new ParticleSystem.MinMaxGradient(Gilded(c.colorMin), Gilded(c.colorMax));
                else Plugin.Debug("[wake] " + ps.name + " colour mode " + c.mode + ": left as it is");
                // the shader may not use the particles' own colour: tint its material too
                ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
                Material m = pr != null ? pr.material : null;
                string tinted = "none";
                if (m != null)
                    foreach (string prop in new[] { "_Color", "_TintColor", "_BaseColor" })
                        if (m.HasProperty(prop)) { m.SetColor(prop, Gilded(m.GetColor(prop))); tinted = prop + " on " + m.shader.name; break; }
                Plugin.Debug("[wake] " + ps.name + ": start colour " + c.mode + ", material tint " + tinted);
                n++;
            }
            // the raft's other foam: a ring on the water around the hull, always on (vfx_water_surface, outside the speed
            // wake). The log found it (the user, 2026-11-30: foam around a still board). It goes on and off with ours.
            foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps.transform.IsChildOf(fx.m_speedWakeRoot.transform) || !ps.name.ToLowerInvariant().Contains("water")) continue;
                ParticleSystem.EmissionModule em = ps.emission;
                ParticleSystem.MainModule main = ps.main;
                main.stopAction = ParticleSystemStopAction.None;
                _foam.Add(new Foam { Ps = ps, Time = em.rateOverTimeMultiplier / Density, Distance = em.rateOverDistanceMultiplier, Ring = true });
                Plugin.Debug("[wake] the raft's " + ps.name + " (ring on the water) goes with the board's speed too");
            }
            Plugin.Debug("[wake] the game's foam widens " + Spread + "x behind the board (" + n + " particle systems)");
        }

        private void Update()
        {
            float now = Time.time, dt = Time.deltaTime;
            Vector3 p = transform.position;
            if (_has && dt > 0f)
            {
                Vector3 d = p - _last; d.y = 0f;
                float v = d.magnitude / dt;
                if (v < 60f) _speed = Mathf.Lerp(_speed, v, 1f - Mathf.Exp(-4f * dt));
            }
            _last = p; _has = true;
            // the foam goes by the board's real speed: measured from its position, its rocking on the water read as
            // 2+ m/s on a still board (the user, 2026-11-30: foam kept on while stopped). A board run by another game
            // has no physics speed here, so it falls back to the position.
            if (_body == null) _body = GetComponent<Rigidbody>();
            float real = _speed;
            if (_body != null && !_body.isKinematic) { Vector3 bv = _body.linearVelocity; bv.y = 0f; real = bv.magnitude; }
            _foamSpeed = Mathf.Lerp(_foamSpeed, real, 1f - Mathf.Exp(-4f * dt));
            FoamRate();

            float water = Floating.GetLiquidLevel(p, 1f, LiquidType.Water);
            bool afloat = p.y < water + 1f && p.y > water - 2f;
            bool on = _speed >= MinSpeed && afloat;
            while (_path.Count > 0 && now - _path[0].w > Keep) _path.RemoveAt(0);
            if (on && now >= _next)
            {
                _next = now + Step;
                _path.Add(new Vector4(p.x, p.y, p.z, now));
            }
        }

        private static readonly Color Gold = new Color(1f, 0.8f, 0.35f);
        private const float GoldShare = 0.75f;        // how far toward gold (0.35 was invisible on white foam, the user, 2026-11-30)

        private static Color Gilded(Color was)
        {
            Color g = Color.Lerp(was, new Color(Gold.r * Mathf.Max(was.r, 0.01f), Gold.g * Mathf.Max(was.g, 0.01f), Gold.b * Mathf.Max(was.b, 0.01f)), GoldShare);
            g.a = was.a;
            return g;
        }

        private void FoamRate()
        {
            if (_foam.Count == 0) return;
            float k = _foamSpeed < NoFoamBelow ? 0f : Mathf.Clamp(_foamSpeed / RefSpeed, 0f, MaxRate);   // no foam when (almost) still
            if (Mathf.Abs(k - _rateShown) < 0.05f && (k > 0f) == (_rateShown > 0f)) return;
            bool was = _rateShown > 0f, now = k > 0f;
            _rateShown = k;
            foreach (Foam f in _foam)
            {
                if (f.Ps == null) continue;
                ParticleSystem.EmissionModule em = f.Ps.emission;
                em.rateOverTimeMultiplier = f.Ring ? (now ? f.Time * Density : 0f) : f.Time * Density * k;   // the ring keeps its own rate while on
                em.rateOverDistanceMultiplier = now ? f.Distance : 0f;   // the bobbing of a still board made foam too
                if (!now && was) f.Ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                else if (now && !was) f.Ps.Play(false);
            }
            if (_splash != null && now != was) _splash.SetActive(now);
            if (now != was) Plugin.Debug("[wake] foam " + (now ? "on" : "off") + " at " + _foamSpeed.ToString("0.0") + " m/s (from its position " + _speed.ToString("0.0") + ")");
        }

        // is this board riding in another board's wake?
        internal static bool InSlip(Ship me)
        {
            if (me == null) return false;
            Vector3 p = me.transform.position;
            float now = Time.time;
            foreach (BoardWake w in All)
            {
                if (w == null || w._ship == me || w._speed < MinSpeed + 1f) continue;
                for (int i = w._path.Count - 1; i >= 0; i--)
                {
                    Vector4 q = w._path[i];
                    if (now - q.w < Fresh) continue;
                    float dx = q.x - p.x, dz = q.z - p.z;
                    if (dx * dx + dz * dz < Near * Near) return true;
                }
            }
            return false;
        }
    }
}
