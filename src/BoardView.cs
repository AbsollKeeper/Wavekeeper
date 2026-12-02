using System.Collections.Generic;
using UnityEngine;

namespace Wavekeeper
{
    // What moves on a board, on every game that sees it:
    //  - the rig (sail + wishbone) tilts up to 5° each way about its mast joint, with the rudder (steering)
    //  - the sail fills with the wind (a belly away from the rider) and its back edge flaps when slack
    //  - whoever rides it is posed like in the Board Bench editor: the moment's pose (riding, blending into "strong
    //    wind" with speed), the body leans/crouches about the feet, then legs reach the straps and arms the wishbone
    //    (two-bone reach), the body coming closer when an arm is too short. Same steps and numbers as the editor.
    internal class BoardView : MonoBehaviour
    {
        private const float MaxTilt = 5f;            // agreed with the user: the sail only tilts 5° each way
        private Ship _ship;
        private Rigidbody _body;
        private Transform _rig, _attach, _gripL, _gripR, _footL, _footR, _sail;
        private float _tilt, _wind;
        private BoardMoves _moves;   // drift lean, tricks and sparks
        private ZNetView _nv;

        // sail belly, worked out once from the sail's outline
        private Mesh _sailMesh;
        private Vector3[] _base, _work;
        private float[] _w, _chord, _s;
        private int _thin = -1;
        private Vector3 _scale;

        private class RiderBones { internal Transform Hips; internal Dictionary<string, Transform> ByName = new Dictionary<string, Transform>(); }
        private readonly Dictionary<Player, RiderBones> _riders = new Dictionary<Player, RiderBones>();
        private static readonly List<Player> Near = new List<Player>();

        // pose moments (crouch, air, whip) per rider, eased; how fast each comes in / goes out (per second)
        private const string KeyC = "Wavekeeper_poseCrouch", KeyA = "Wavekeeper_poseAir", KeyW = "Wavekeeper_poseWhip";
        private const float CrouchRate = 5f, AirRate = 6.5f, AirOutRate = 3.3f, WhipRate = 12f;
        private readonly Dictionary<Player, Vector3> _moments = new Dictionary<Player, Vector3>();
        private static Vector3 _sent = new Vector3(-1f, -1f, -1f);

        private Vector3 MomentsOf(Player p, float dt)
        {
            Vector3 target;
            if (p == Player.m_localPlayer) target = Surf.Moments();
            else
            {
                ZNetView nv = p.GetComponent<ZNetView>();
                ZDO z = nv != null && nv.IsValid() ? nv.GetZDO() : null;
                target = z != null ? new Vector3(z.GetFloat(KeyC, 0f), z.GetFloat(KeyA, 0f), z.GetFloat(KeyW, 0f)) : Vector3.zero;
            }
            Vector3 cur;
            _moments.TryGetValue(p, out cur);
            cur.x = Mathf.MoveTowards(cur.x, target.x, CrouchRate * dt);
            cur.y = Mathf.MoveTowards(cur.y, target.y, (target.y > cur.y ? AirRate : AirOutRate) * dt);
            cur.z = Mathf.MoveTowards(cur.z, target.z, WhipRate * dt);
            _moments[p] = cur;
            return cur;
        }

        private static Quaternion E(PoseKey k, string bone) { Vector3 t; return k.Turns.TryGetValue(bone, out t) ? Quaternion.Euler(t) : Quaternion.identity; }

        private void Awake()
        {
            _ship = GetComponent<Ship>();
            _body = GetComponent<Rigidbody>();
            Transform model = transform.Find("wk_model");
            if (model == null) { enabled = false; return; }
            _rig = model.Find("wk_rig");
            _nv = GetComponent<ZNetView>();
            _moves = new BoardMoves(transform, model);
            _footL = model.Find("wk_footL"); _footR = model.Find("wk_footR");
            if (_rig != null) { _gripL = _rig.Find("wk_gripL"); _gripR = _rig.Find("wk_gripR"); _sail = _rig.Find("wk_sail"); }
            _attach = _ship != null && _ship.m_shipControlls != null ? _ship.m_shipControlls.m_attachPoint : null;
            if (_sail != null) PrepBelly();
            BoardWind.On(transform);   // wind streaks by speed
            BoardWake.On(transform);   // the wake on the water, and the slipstream for other boards
            // the weight sits low under the middle of the board, so it floats upright and rights itself
            if (_body != null) _body.centerOfMass = new Vector3(Board.HullCentre.x, Board.WeightY, Board.HullCentre.z);
        }

        private readonly List<Player> _onMe = new List<Player>();

        private void Update()
        {
            if (_moves != null) _moves.Apply(_nv, Time.deltaTime);   // before the rider is put on his spot
            if (_attach != null)
            {
                _onMe.Clear();
                foreach (Player p in Player.GetAllPlayers()) if (p != null && p.IsAttached() && p.GetAttachPoint() == _attach) _onMe.Add(p);
                Vector3 pivot = transform.position;
                Quaternion turn = _moves != null ? _moves.TrickWorld(out pivot) : Quaternion.identity;
                RiderRoot.Follow(_onMe, _attach, turn, pivot);
            }
            Player me = Player.m_localPlayer;
            if (_ship != null && me != null && me.GetControlledShip() == _ship)
            {
                Surf.Tick(_ship, _body, _ship.GetComponent<ZNetView>());
                // the moments go on our player, so other players see the crouch, the flight and the sail pull too
                Vector3 m = Surf.Moments();
                if ((m - _sent).sqrMagnitude > 0.0004f || (m == Vector3.zero && _sent != Vector3.zero))
                {
                    ZNetView nv = me.GetComponent<ZNetView>();
                    ZDO z = nv != null && nv.IsValid() ? nv.GetZDO() : null;
                    if (z != null) { z.Set(KeyC, m.x); z.Set(KeyA, m.y); z.Set(KeyW, m.z); _sent = m; }
                }
            }
        }

        private static bool _loggedBody;

        private void LateUpdate()
        {
            if (_rig == null || _ship == null) return;
            float dt = Time.deltaTime;
            _tilt = Mathf.MoveTowards(_tilt, -_ship.GetRudderValue() * MaxTilt, 25f * dt);
            _rig.localRotation = Quaternion.AngleAxis(_tilt, Vector3.right);

            float open;
            switch (_ship.GetSpeedSetting())
            {
                case Ship.Speed.Full: open = 1f; break;
                case Ship.Speed.Half: open = 0.65f; break;
                case Ship.Speed.Slow: open = 0.3f; break;
                default: open = 0f; break;
            }
            float intensity = EnvMan.instance != null ? EnvMan.instance.GetWindIntensity() : 0.5f;
            _wind = Mathf.MoveTowards(_wind, open * Mathf.Lerp(0.5f, 1f, intensity), dt * 0.8f);
            Belly(Time.time, _wind);

            if (_attach == null) return;
            if (!_loggedBody && _body != null) { _loggedBody = true; Plugin.Debug("[ride] board body interpolation " + _body.interpolation); }
            float speed = _body != null ? _body.linearVelocity.magnitude : 0f;
            Near.Clear();
            foreach (Player p in Player.GetAllPlayers()) if (p != null && p.IsAttached() && p.GetAttachPoint() == _attach) Near.Add(p);
            foreach (Player p in Near) Pose(p, speed, MomentsOf(p, dt));
        }

        // ------------------------------------------------------------ the rider

        private RiderBones BonesOf(Player p)
        {
            RiderBones rb;
            if (_riders.TryGetValue(p, out rb) && rb.Hips != null) return rb;
            rb = new RiderBones { Hips = Utils.FindChild(p.transform, "Hips") };
            if (rb.Hips != null) foreach (Transform t in rb.Hips.GetComponentsInChildren<Transform>(true)) if (!rb.ByName.ContainsKey(t.name)) rb.ByName[t.name] = t;
            _riders[p] = rb;
            if (rb.Hips == null) Plugin.Log.LogWarning("[ride] no Hips bone on " + p.GetPlayerName());
            return rb;
        }

        private static PoseKey Key(string k) { PoseKey pk; return Data.Keys.TryGetValue(k, out pk) ? pk : new PoseKey(); }

        private static Quaternion Turn(PoseKey a, PoseKey b, float w, string bone)
        {
            Vector3 ta, tb;
            bool ha = a.Turns.TryGetValue(bone, out ta), hb = b.Turns.TryGetValue(bone, out tb);
            if (!ha && !hb) return Quaternion.identity;
            return Quaternion.Slerp(Quaternion.Euler(ha ? ta : Vector3.zero), Quaternion.Euler(hb ? tb : Vector3.zero), w);
        }

        private static Quaternion Mix(PoseKey a, PoseKey b, float w, PoseKey kc, float wc, PoseKey ka, float wa, PoseKey kw, float ww, string bone)
        {
            Quaternion q = Turn(a, b, w, bone);
            if (wc > 0f) q = Quaternion.Slerp(q, E(kc, bone), wc);
            if (wa > 0f) q = Quaternion.Slerp(q, E(ka, bone), wa);
            if (ww > 0f) q = Quaternion.Slerp(q, E(kw, bone), ww);
            return q;
        }

        private void Pose(Player p, float speed, Vector3 m)
        {
            RiderBones rb = BonesOf(p);
            if (rb.Hips == null) return;
            // the pose is built on the board's attach point, not on the player: the game moves an attached player to the
            // attach point only in FixedUpdate, while the board itself is drawn every frame, so the body built on the player
            // shook against the feet and hands on the board (the user, 2026-11-29: the rider trembled on the water)
            Transform root = _attach != null ? _attach : p.transform, hips = rb.Hips;
            // riding, blending into "strong wind" as the board speeds up
            PoseKey a = Key("ride"), b = Key("hang");
            float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 9f, speed));
            float lean = Mathf.Lerp(a.Lean, b.Lean, w), drop = Mathf.Lerp(a.Drop, b.Drop, w), side = Mathf.Lerp(a.Side, b.Side, w);
            // then the moments on top, in order: crouch (loading a jump, landing), air, whip (pulling the sail to leap)
            PoseKey kc = Key("crouch"), ka = Key("air"), kw = Key("whip");
            float wc = Mathf.SmoothStep(0f, 1f, m.x), wa = Mathf.SmoothStep(0f, 1f, m.y), ww = Mathf.SmoothStep(0f, 1f, m.z);
            lean = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(lean, kc.Lean, wc), ka.Lean, wa), kw.Lean, ww);
            drop = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(drop, kc.Drop, wc), ka.Drop, wa), kw.Drop, ww);
            side = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(side, kc.Side, wc), ka.Side, wa), kw.Side, ww);

            // the standing pose from the editor, plus the moment's turns
            hips.position = root.TransformPoint(Data.HipsPos);
            hips.rotation = root.rotation * Data.HipsRot * Mix(a, b, w, kc, wc, ka, wa, kw, ww, "Hips");
            foreach (KeyValuePair<string, Quaternion> kv in Data.RestLocal)
            {
                if (kv.Key == "Hips") continue;
                Transform t;
                if (rb.ByName.TryGetValue(kv.Key, out t)) t.localRotation = kv.Value * Mix(a, b, w, kc, wc, ka, wa, kw, ww, kv.Key);
            }
            // the whole body: crouch, then lean back and sway, about the feet (the rider's own ground)
            Quaternion R = Quaternion.AngleAxis(-lean, Vector3.right) * Quaternion.AngleAxis(-side, Vector3.forward);
            Vector3 lp = root.InverseTransformPoint(hips.position);
            lp.y -= drop;
            hips.position = root.TransformPoint(R * lp);
            hips.rotation = root.rotation * R * Quaternion.Inverse(root.rotation) * hips.rotation;

            Transform armL, foreL, handL, armR, foreR, handR;
            if (!Get(rb, "LeftArm", out armL) || !Get(rb, "LeftForeArm", out foreL) || !Get(rb, "LeftHand", out handL)
                || !Get(rb, "RightArm", out armR) || !Get(rb, "RightForeArm", out foreR) || !Get(rb, "RightHand", out handR)) return;

            // the hands always reach the wishbone: when an arm is too short, the body comes closer (the feet stay put)
            for (int it = 0; it < 3; it++)
            {
                float worst = 0f; Vector3 pull = Vector3.zero;
                Check(armL, foreL, handL, _gripL, ref worst, ref pull);
                Check(armR, foreR, handR, _gripR, ref worst, ref pull);
                if (worst <= 0.002f) break;
                hips.position += pull * worst;
            }
            // legs to the straps (knees forward), arms to the wishbone (elbows down and out)
            Transform up, low, end;
            if (_footL != null && Get(rb, "LeftUpLeg", out up) && Get(rb, "LeftLeg", out low) && Get(rb, "LeftFoot", out end))
                Reach(up, low, end, _footL.position, root.TransformDirection(new Vector3(0f, 0.3f, 1f)));
            if (_footR != null && Get(rb, "RightUpLeg", out up) && Get(rb, "RightLeg", out low) && Get(rb, "RightFoot", out end))
                Reach(up, low, end, _footR.position, root.TransformDirection(new Vector3(0f, 0.3f, 1f)));
            if (_gripL != null) Reach(armL, foreL, handL, Wrist(armL, _gripL), root.TransformDirection(new Vector3(-0.6f, -1f, -0.4f)));
            if (_gripR != null) Reach(armR, foreR, handR, Wrist(armR, _gripR), root.TransformDirection(new Vector3(0.6f, -1f, -0.4f)));
        }

        private static bool Get(RiderBones rb, string n, out Transform t) { return rb.ByName.TryGetValue(n, out t) && t != null; }

        // the wrist sits 7 cm short of the grip, so the palm is on it
        private static Vector3 Wrist(Transform shoulder, Transform grip)
        {
            Vector3 g = grip.position;
            return g + (shoulder.position - g).normalized * 0.07f;
        }

        private static void Check(Transform a, Transform b, Transform c, Transform grip, ref float worst, ref Vector3 pull)
        {
            if (grip == null) return;
            Vector3 w = Wrist(a, grip);
            float over = Vector3.Distance(a.position, w) - (Vector3.Distance(a.position, b.position) + Vector3.Distance(b.position, c.position)) * 0.97f;
            if (over > worst) { worst = over; pull = (w - a.position).normalized; }
        }

        // two-bone reach: upper (a), lower (b), end (c) to target t; the middle joint bends toward pole
        private static void Reach(Transform a, Transform b, Transform c, Vector3 t, Vector3 pole)
        {
            Vector3 A = a.position, B = b.position, C = c.position;
            float la = Vector3.Distance(A, B), lb = Vector3.Distance(B, C);
            Vector3 toT = t - A;
            float d = Mathf.Clamp(toT.magnitude, 1e-3f, la + lb - 1e-4f);
            Vector3 dir = toT.normalized;
            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f), sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 sideV = pole - dir * Vector3.Dot(pole, dir);
            if (sideV.sqrMagnitude < 1e-8f) sideV = Vector3.down;
            sideV.Normalize();
            Vector3 B2 = A + dir * (la * cosA) + sideV * (la * sinA);
            a.rotation = Quaternion.FromToRotation(B - A, B2 - A) * a.rotation;
            Vector3 Bn = b.position, Cn = c.position, C2 = A + dir * d;
            b.rotation = Quaternion.FromToRotation(Cn - Bn, C2 - Bn) * b.rotation;
        }

        // ------------------------------------------------------------ the sail's belly

        private static Vector3 Axis(int k) { return k == 0 ? Vector3.right : k == 1 ? Vector3.up : Vector3.forward; }

        private void PrepBelly()
        {
            MeshFilter mf = _sail.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            _sailMesh = Instantiate(mf.sharedMesh);       // each board bends its own sail
            mf.sharedMesh = _sailMesh;
            _base = _sailMesh.vertices; _work = (Vector3[])_base.Clone();
            int[] ix = _sailMesh.triangles;
            HashSet<int> used = new HashSet<int>(ix);
            Vector3 lo = Vector3.one * 1e9f, hi = Vector3.one * -1e9f;
            foreach (int i in used) { lo = Vector3.Min(lo, _base[i]); hi = Vector3.Max(hi, _base[i]); }
            _scale = new Vector3(Mathf.Abs(_sail.localScale.x), Mathf.Abs(_sail.localScale.y), Mathf.Abs(_sail.localScale.z));
            float[] ext = { (hi.x - lo.x) * _scale.x, (hi.y - lo.y) * _scale.y, (hi.z - lo.z) * _scale.z };
            _thin = ext[0] <= ext[1] && ext[0] <= ext[2] ? 0 : ext[1] <= ext[2] ? 1 : 2;
            int o1 = _thin == 0 ? 1 : 0, o2 = _thin == 2 ? 1 : 2;
            int up = Mathf.Abs((_sail.localRotation * Axis(o1)).y) > Mathf.Abs((_sail.localRotation * Axis(o2)).y) ? o1 : o2, across = up == o1 ? o2 : o1;
            _w = new float[_base.Length]; _chord = new float[_base.Length]; _s = new float[_base.Length];
            foreach (int i in used)
            {
                float h = _base[i][up], mn = 1e9f, mx = -1e9f;
                for (int t = 0; t + 2 < ix.Length; t += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int p = ix[t + e], r = ix[t + (e + 1) % 3];
                        float hp = _base[p][up], hr = _base[r][up];
                        if ((hp - h) * (hr - h) > 0f || hp == hr) continue;
                        float u = _base[p][across] + (_base[r][across] - _base[p][across]) * (h - hp) / (hr - hp);
                        mn = Mathf.Min(mn, u); mx = Mathf.Max(mx, u);
                    }
                if (mx <= mn) continue;
                float s = Mathf.Clamp01((_base[i][across] - mn) / (mx - mn));
                float v = Mathf.Clamp01((h - lo[up]) / Mathf.Max(1e-6f, hi[up] - lo[up]));
                _w[i] = Mathf.Sin(Mathf.PI * s) * Mathf.Pow(Mathf.Sin(Mathf.PI * v), 0.5f);
                _chord[i] = (mx - mn) * _scale[across];
                _s[i] = s;
            }
        }

        private void Belly(float time, float wind)
        {
            if (_sailMesh == null || _thin < 0) return;
            // fills away from the rider
            Vector3 n = _sail.TransformDirection(Axis(_thin));
            Vector3 toRider = _attach != null ? _attach.position - _sail.position : transform.right;
            float sign = Vector3.Dot(n, toRider) > 0f ? -1f : 1f;
            float sc = Mathf.Max(1e-6f, _scale[_thin]);
            for (int i = 0; i < _base.Length; i++)
            {
                Vector3 v = _base[i];
                if (_w[i] > 0f)
                {
                    float gust = 1f + 0.08f * Mathf.Sin(time * 2.3f + _s[i] * 2f);
                    float fill = wind * 0.09f * _chord[i] * _w[i] * gust;                                  // a curved belly, deepest in the middle
                    float flap = (1f - wind) * 0.05f * Mathf.Sin(time * 9f + _s[i] * 7f) * _s[i] * _s[i];   // a slack sail flaps at its back edge
                    v[_thin] += sign * (fill + flap) / sc;
                }
                _work[i] = v;
            }
            _sailMesh.vertices = _work;
            _sailMesh.RecalculateNormals();
            _sailMesh.RecalculateBounds();
        }
    }
}
