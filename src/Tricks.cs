using UnityEngine;

namespace Wavekeeper
{
    // Tricks in the air, by hand (the user, 2026-12-01: tricks that played by themselves after one key press were not fun).
    // After a jump, while the board is in the air, it turns only while you hold the key, and stops where you let go:
    //   A / D          = spin flat to the left / right
    //   W / S          = flip forward / backward
    //   Shift + A / D  = roll to the left / right
    // Keys can be held together (a spin and a flip at once). Each full turn on an axis (360 deg) is one trick, with a whoosh.
    // While you turn, the board falls a bit slower (hang time).
    // Landing: the board must come down about flat (within LandTol of level on every axis). Then each full turn adds to
    // the wave rush like a jump and counts for the combo (a turn short by less than LandTol still counts). Landing
    // crooked is a crash: no bonus from that jump, a splash and the board slows down, but you stay on (no falls).
    // W/S/A/D don't change the sail or steer while in the air.
    internal static class Tricks
    {
        // --- the numbers (code constants, not cfg)
        private const float SpinRate = 360f, FlipRate = 300f, RollRate = 360f;   // degrees per second while held (was 540/450/540: too fast, the user, 2026-12-01)
        internal const float HangGravity = 0.6f;       // share of gravity while you turn (slower turns need the time)
        private const float LandTol = 45f;             // degrees off level that still land clean
        private const float SpinPct = 15f, FlipPct = 20f, RollPct = 15f;   // what one full turn adds to the rush
        private const float CrashSlow = 0.6f;          // a crooked landing keeps this share of the speed
        private const float SendEvery = 0.07f;

        internal const string ZRot = "wk_trickRot";    // pitch, yaw, roll in degrees, for the other players

        private static Vector3 _ang;                   // x pitch (flip), y yaw (spin), z roll
        private static bool _turning;
        private static Ship _ship;
        private static float _sentAt;
        private static Vector3 _sent;

        internal static bool Turning { get { return _turning; } }
        internal static float Gravity { get { return _turning ? HangGravity : 1f; } }

        // the trick pose of this board, if the local player rides it
        internal static bool Local(Ship ship, out Quaternion rot)
        {
            rot = Rot(_ang);
            Player p = Player.m_localPlayer;
            return ship != null && ship == _ship && p != null && p.GetControlledShip() == ship;
        }

        internal static Quaternion Rot(Vector3 a)
        {
            return Quaternion.AngleAxis(a.y, Vector3.up) * Quaternion.AngleAxis(a.x, Vector3.right) * Quaternion.AngleAxis(a.z, Vector3.forward);
        }

        // called by Surf every frame while you ride
        internal static void Tick(Ship ship, ZNetView nview)
        {
            _ship = ship;
            _turning = false;
            if (Surf.InAir && Time.time - Surf.LeapAt >= 0.1f && !(Chat.instance != null && Chat.instance.HasFocus()))
            {
                float dt = Time.deltaTime;
                bool roll = ZInput.GetButton("Run") || ZInput.GetButton("JoyRun");
                int h = (ZInput.GetButton("Right") ? 1 : 0) - (ZInput.GetButton("Left") ? 1 : 0);
                int v = (ZInput.GetButton("Forward") ? 1 : 0) - (ZInput.GetButton("Backward") ? 1 : 0);
                Vector3 was = _ang;
                if (h != 0)
                {
                    if (roll) _ang.z -= h * RollRate * dt;   // a positive roll lifts the right side: rolling right is negative
                    else _ang.y += h * SpinRate * dt;
                }
                if (v != 0) _ang.x += v * FlipRate * dt;
                _turning = h != 0 || v != 0;
                // a new full turn on an axis: its name and points pop up (TrickShow)
                if (Turns(_ang.y) > Turns(was.y)) TrickShow.Turn(TrickShow.Axis.Spin, Turns(_ang.y));
                if (Turns(_ang.x) > Turns(was.x)) TrickShow.Turn(TrickShow.Axis.Flip, Turns(_ang.x));
                if (Turns(_ang.z) > Turns(was.z)) TrickShow.Turn(TrickShow.Axis.Roll, Turns(_ang.z));
                if (Turns(was.x) != Turns(_ang.x) || Turns(was.y) != Turns(_ang.y) || Turns(was.z) != Turns(_ang.z))
                {
                    Player p = Player.m_localPlayer;
                    if (p != null) Surf.Spawn("sfx_fishingrod_swing", p.transform.position, 0.6f);
                    Plugin.Debug("[trick] full turn: flips " + Turns(_ang.x) + ", spins " + Turns(_ang.y) + ", rolls " + Turns(_ang.z));
                }
            }
            Send(nview, false);
        }

        private static int Turns(float a) { return Mathf.FloorToInt(Mathf.Abs(a) / 360f); }

        // the jump is over: tricks landed and what they add, or a crash (landed crooked)
        internal static void Land(Ship ship, Rigidbody body, ZNetView nview, out int done, out float pct, out bool crashed)
        {
            done = 0; pct = 0f; crashed = false;
            if (_ang != Vector3.zero)
            {
                bool flat = Mathf.Abs(Mathf.DeltaAngle(0f, _ang.x)) <= LandTol && Mathf.Abs(Mathf.DeltaAngle(0f, _ang.y)) <= LandTol
                    && Mathf.Abs(Mathf.DeltaAngle(0f, _ang.z)) <= LandTol;
                if (flat)
                {
                    int fx = Full(_ang.x), fy = Full(_ang.y), fz = Full(_ang.z);
                    // a turn just short of full still counts: it shows now
                    for (int i = Turns(_ang.y) + 1; i <= fy; i++) TrickShow.Turn(TrickShow.Axis.Spin, i);
                    for (int i = Turns(_ang.x) + 1; i <= fx; i++) TrickShow.Turn(TrickShow.Axis.Flip, i);
                    for (int i = Turns(_ang.z) + 1; i <= fz; i++) TrickShow.Turn(TrickShow.Axis.Roll, i);
                    done = fx + fy + fz;
                    pct = fx * FlipPct + fy * SpinPct + fz * RollPct;
                    Plugin.Debug("[trick] clean landing: flips " + fx + ", spins " + fy + ", rolls " + fz + " -> +" + pct.ToString("0") + "%");
                }
                else
                {
                    crashed = true;
                    TrickShow.Bail();
                    Plugin.Debug("[trick] crooked landing (" + _ang.ToString("0") + "): crash, no bonus, board slowed down");
                    if (body != null && nview != null && nview.IsValid() && nview.IsOwner())
                    {
                        Vector3 v = body.linearVelocity;
                        body.linearVelocity = new Vector3(v.x * CrashSlow, v.y, v.z * CrashSlow);
                    }
                    if (ship != null && ship.m_waterImpactEffect != null) ship.m_waterImpactEffect.Create(ship.transform.position, Quaternion.identity);
                }
            }
            Reset(nview);
        }

        // full turns, counting one short by less than LandTol
        private static int Full(float a) { return Mathf.FloorToInt((Mathf.Abs(a) + LandTol) / 360f); }

        internal static void Reset(ZNetView nview)
        {
            _ang = Vector3.zero; _turning = false;
            Send(nview, true);
        }

        private static void Send(ZNetView nview, bool now)
        {
            if (_ang == _sent || nview == null || !nview.IsValid() || !nview.IsOwner()) return;
            if (!now && Time.time - _sentAt < SendEvery) return;
            nview.GetZDO().Set(ZRot, _ang);
            _sent = _ang; _sentAt = Time.time;
        }
    }

    // How a board looks while it drifts or does a trick, on every game that sees it (from the board's ZDO): the board and
    // its rider turn together about a point a little above the board; drifting turns the nose into the turn and leans it,
    // with sparks at the tail.
    internal class BoardMoves
    {
        private const float PivotUp = 0.9f;                  // the trick turns about this point above the board's bottom
        private const float DriftYaw = 22f, DriftLean = 10f, DriftRate = 3f;
        private const float SmoothRate = 20f;                 // how fast a shown pose catches up (per second)

        private readonly Transform _model;
        private readonly Vector3 _rest;
        private readonly Vector3 _pivot;
        private Quaternion _shown = Quaternion.identity;   // the trick pose on screen, eased
        private Quaternion _lean = Quaternion.identity, _trick = Quaternion.identity;
        private readonly Ship _ship;
        private float _drift;                                 // -1..1, eased
        private int _sparkLevel = -1;
        private ParticleSystem[] _sparks;

        internal BoardMoves(Transform root, Transform model)
        {
            _model = model;
            _ship = root.GetComponent<Ship>();
            _rest = model.localPosition;
            _pivot = new Vector3(Board.HullCentre.x, _rest.y + PivotUp, Board.HullCentre.z);
            _sparks = MakeSparks(root, model);
        }

        internal void Apply(ZNetView nv, float dt)
        {
            ZDO z = nv != null && nv.IsValid() ? nv.GetZDO() : null;
            if (z == null || _model == null) return;
            // the rider's own game turns the board exactly with the keys; the others follow the sent pose, smoothed.
            // After a landing the pose eases back flat (a crash turns back over about 0.15 s).
            Quaternion want;
            bool mine = Tricks.Local(_ship, out want);
            if (!mine) want = Tricks.Rot(z.GetVec3(Tricks.ZRot, Vector3.zero));
            if (mine && Surf.InAir) _shown = want;
            else _shown = Quaternion.Slerp(_shown, want, 1f - Mathf.Exp(-SmoothRate * dt));
            Quaternion trick = _shown;

            int d = z.GetInt(Drift.ZKey, 0);
            int side = d > 0 ? 1 : d < 0 ? -1 : 0;
            _drift = Mathf.MoveTowards(_drift, side, DriftRate * dt);
            Quaternion lean = Quaternion.AngleAxis(_drift * DriftYaw, Vector3.up) * Quaternion.AngleAxis(-_drift * DriftLean, Vector3.forward);
            Sparks(side != 0 ? Mathf.Abs(d) - 1 : -1);

            _lean = lean; _trick = trick;
            Quaternion r = lean * trick;
            _model.localRotation = r;
            _model.localPosition = _pivot + r * (_rest - _pivot);
        }

        // the trick's turn in the world, about pivot: a point of the board without the trick -> with it
        internal Quaternion TrickWorld(out Vector3 pivot)
        {
            Transform root = _model.parent;
            pivot = root.TransformPoint(_pivot);
            Quaternion m = _lean * _trick * Quaternion.Inverse(_lean);
            return root.rotation * m * Quaternion.Inverse(root.rotation);
        }

        // ------------------------------------------------------------ the drift sparks

        private static readonly Color[] SparkColour =
        {
            new Color(1f, 1f, 1f, 0.6f),          // drifting, no colour yet: a white spray
            new Color(0.3f, 0.65f, 1f, 1f),       // blue
            new Color(1f, 0.55f, 0.1f, 1f),       // orange
            new Color(0.8f, 0.35f, 1f, 1f),       // purple
        };
        private static readonly float[] SparkRate = { 12f, 45f, 55f, 70f };
        private static Material _mat;

        private void Sparks(int level)
        {
            if (_sparks == null || level == _sparkLevel) return;
            _sparkLevel = level;
            foreach (ParticleSystem ps in _sparks)
            {
                if (ps == null) continue;
                ParticleSystem.EmissionModule em = ps.emission;
                if (level < 0) { em.rateOverTime = 0f; continue; }
                int i = Mathf.Clamp(level, 0, SparkColour.Length - 1);
                ParticleSystem.MainModule main = ps.main;
                main.startColor = SparkColour[i];
                main.startSize = new ParticleSystem.MinMaxCurve(i == 0 ? 0.06f : 0.08f, i == 0 ? 0.1f : 0.16f + 0.03f * i);
                em.rateOverTime = SparkRate[i];
                if (!ps.isPlaying) ps.Play();
            }
        }

        private static ParticleSystem[] MakeSparks(Transform root, Transform model)
        {
            try
            {
                Material mat = SparkMaterial(root);
                if (mat == null) return null;
                Vector3 c = Board.HullCentre - model.localPosition;   // the hull's middle, in the model's space
                Vector3 s = Board.HullSize;
                ParticleSystem[] all = new ParticleSystem[2];
                for (int i = 0; i < 2; i++)
                {
                    float x = (i == 0 ? -1f : 1f) * s.x * 0.45f;
                    GameObject go = new GameObject("wk_sparks" + i);
                    go.transform.SetParent(model, false);
                    go.transform.localPosition = new Vector3(c.x + x, c.y - s.y * 0.3f, c.z - s.z * 0.45f);
                    go.transform.localRotation = Quaternion.Euler(-35f, i == 0 ? 200f : 160f, 0f);   // back, out and up
                    ParticleSystem ps = go.AddComponent<ParticleSystem>();
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ParticleSystem.MainModule main = ps.main;
                    main.playOnAwake = false;
                    main.loop = true;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
                    main.gravityModifier = 1.2f;
                    main.simulationSpace = ParticleSystemSimulationSpace.World;
                    main.maxParticles = 150;
                    ParticleSystem.EmissionModule em = ps.emission;
                    em.rateOverTime = 0f;
                    ParticleSystem.ShapeModule sh = ps.shape;
                    sh.shapeType = ParticleSystemShapeType.Cone;
                    sh.angle = 25f;
                    sh.radius = 0.05f;
                    ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
                    sz.enabled = true;
                    sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));
                    ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
                    pr.sharedMaterial = mat;
                    pr.renderMode = ParticleSystemRenderMode.Stretch;
                    pr.velocityScale = 0.04f;
                    pr.lengthScale = 1.5f;
                    all[i] = ps;
                }
                return all;
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[drift] no sparks: " + e.Message); return null; }
        }

        private static Material SparkMaterial(Transform root)
        {
            if (_mat != null) return _mat;
            foreach (string name in new[] { "Legacy Shaders/Particles/Additive", "Particles/Standard Unlit", "Sprites/Default" })
            {
                Shader sh = Shader.Find(name);
                if (sh == null) continue;
                _mat = new Material(sh);
                Plugin.Debug("[drift] sparks drawn with " + name);
                return _mat;
            }
            foreach (ParticleSystemRenderer r in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (r.sharedMaterial == null) continue;
                _mat = r.sharedMaterial;
                Plugin.Debug("[drift] sparks drawn with the raft's " + _mat.name);
                return _mat;
            }
            Plugin.Log.LogWarning("[drift] no material for the sparks");
            return null;
        }
    }
}
