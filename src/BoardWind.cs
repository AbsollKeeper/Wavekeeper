using System.Collections.Generic;
using UnityEngine;

namespace Wavekeeper
{
    // Speed trails, like in a racing game: thin white lines drawn in the air, so they curve behind you when you turn.
    // The user, 2026-11-29: slow = only the 2 from the board's tail corners; faster, more appear, up to 6: the 2 at the
    // tail, 1 coming right out of the mast top, and 3 scattered in the air around you. Every player sees them (the speed
    // is read from how the board moves).
    internal class BoardWind : MonoBehaviour
    {
        private const float StartSpeed = 6f, FullSpeed = 15f;   // m/s: first faint trails .. all six, longest (Wave rush +200%)
        private const float MastAt = 0.2f;                       // share of the way to FullSpeed where the mast trail starts
        private static readonly float[] LooseAt = { 0.45f, 0.7f, 0.9f };   // ... and each scattered one
        private static Material _mat;
        private readonly List<TrailRenderer> _tail = new List<TrailRenderer>();
        private TrailRenderer _mast;
        private readonly Loose[] _loose = new Loose[3];
        private Vector3 _last;
        private float _speed;
        private bool _has;

        // a trail loose in the air beside the board: it draws for a moment, then starts again somewhere else
        private class Loose
        {
            public TrailRenderer T;
            public float Until, Next;
        }

        internal static BoardWind On(Transform board)
        {
            BoardWind w = board.GetComponent<BoardWind>();
            if (w != null) return w;
            w = board.gameObject.AddComponent<BoardWind>();
            w._ship = board.GetComponent<Ship>();
            w.Build(board);
            return w;
        }

        private void Build(Transform board)
        {
            // the tail corners, from the board's hull box
            Transform h = board.Find("wk_hull");
            BoxCollider hull = h != null ? h.GetComponent<BoxCollider>() : null;
            if (hull != null)
            {
                Vector3 c = hull.center, s = hull.size * 0.5f;
                _tail.Add(Make(board, new Vector3(c.x - s.x + 0.05f, c.y + s.y, c.z - s.z + 0.1f)));
                _tail.Add(Make(board, new Vector3(c.x + s.x - 0.05f, c.y + s.y, c.z - s.z + 0.1f)));
            }
            // the mast top: the highest point of any part but the sail cloth, on that part (it tilts with the rig)
            Transform model = board.Find("wk_model");
            if (model != null)
            {
                Transform best = null;
                Vector3 bestLocal = Vector3.zero;
                float bestY = float.MinValue;
                foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || mf.name == "wk_sail" || !mf.sharedMesh.isReadable) continue;
                    foreach (Vector3 v in mf.sharedMesh.vertices)
                    {
                        float y = board.InverseTransformPoint(mf.transform.TransformPoint(v)).y;
                        if (y > bestY) { bestY = y; best = mf.transform; bestLocal = v; }
                    }
                }
                if (best != null)
                {
                    // the middle of the mast's tip: average the vertices close to the top
                    Vector3 sum = Vector3.zero; int n = 0;
                    MeshFilter bm = best.GetComponent<MeshFilter>();
                    foreach (Vector3 v in bm.sharedMesh.vertices)
                        if (bestY - board.InverseTransformPoint(best.TransformPoint(v)).y < 0.05f) { sum += v; n++; }
                    if (n > 0) bestLocal = sum / n;
                    _mast = Make(best, bestLocal);
                    _mast.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, best.lossyScale.x), 1f / Mathf.Max(0.01f, best.lossyScale.y), 1f / Mathf.Max(0.01f, best.lossyScale.z));
                }
            }
            for (int i = 0; i < _loose.Length; i++)
                _loose[i] = new Loose { T = Make(board, Vector3.zero), Next = Random.Range(0f, 0.6f) };
            Plugin.Debug("[wind] speed trails: " + _tail.Count + " tail, mast " + (_mast != null) + ", " + _loose.Length + " loose");
        }

        private static TrailRenderer Make(Transform parent, Vector3 local)
        {
            GameObject go = new GameObject("wk_trail");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            TrailRenderer t = go.AddComponent<TrailRenderer>();
            t.sharedMaterial = Mat();
            t.time = 0.3f;
            t.minVertexDistance = 0.15f;
            t.widthMultiplier = 0.035f;
            t.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f));
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f, 0.08f), new GradientAlphaKey(0.25f, 0.6f), new GradientAlphaKey(0f, 1f) });
            t.colorGradient = g;
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.receiveShadows = false;
            t.alignment = LineAlignment.View;
            t.emitting = false;
            return t;
        }

        private static Material Mat()
        {
            if (_mat == null) _mat = new Material(Shader.Find("Sprites/Default")) { name = "wk_trail" };
            return _mat;
        }

        private void Update()
        {
            // the speed from how far the board moved (the same on every player's screen)
            Vector3 p = transform.position;
            float dt = Time.deltaTime;
            if (_has && dt > 0f)
            {
                Vector3 d = p - _last; d.y = 0f;
                float v = d.magnitude / dt;
                if (v < 60f) _speed = Mathf.Lerp(_speed, v, 1f - Mathf.Exp(-4f * dt));   // a teleport is ignored
            }
            _last = p; _has = true;
            bool on = _speed >= StartSpeed;
            float k = Mathf.InverseLerp(StartSpeed, FullSpeed, _speed);
            float time = Mathf.Lerp(0.25f, 1.1f, k), width = Mathf.Lerp(0.02f, 0.045f, k);

            // gold when the wind is at its best angle (or Moder's): the user, 2026-11-30
            float gold = Board.WindShare(_ship) >= 0.98f ? 1f : 0f;
            _gold = Mathf.MoveTowards(_gold, gold, dt * 2f);
            if (Mathf.Abs(_gold - _shownGold) > 0.04f || (_gold != _shownGold && (_gold == 0f || _gold == 1f))) Tint(_gold);
            foreach (TrailRenderer t in _tail) Set(t, on, time, width);
            if (_mast != null) Set(_mast, on && k >= MastAt, time, width);

            float now = Time.time;
            for (int i = 0; i < _loose.Length; i++)
            {
                Loose l = _loose[i];
                if (l == null || l.T == null) continue;
                bool want = on && k >= LooseAt[i];
                if (l.T.emitting && (!want || now >= l.Until))
                {
                    l.T.emitting = false;                              // finish this line; it fades on its own
                    l.Next = now + Random.Range(0.2f, 0.7f);
                }
                else if (!l.T.emitting && want && now >= l.Next)
                {
                    // start again somewhere else beside the board: 1.5..6 m to a side, 0.3..4 m up, a little ahead or behind
                    float side = Random.Range(1.5f, 6f) * (Random.value < 0.5f ? -1f : 1f);
                    l.T.transform.localPosition = new Vector3(Board.HullCentre.x + side, Random.Range(0.3f, 4f), Board.HullCentre.z + Random.Range(-2f, 4f));
                    l.T.Clear();
                    l.T.time = time; l.T.widthMultiplier = width;
                    l.T.emitting = true;
                    l.Until = now + Random.Range(0.6f, 1.6f);
                }
                if (l.T.emitting) { l.T.time = time; l.T.widthMultiplier = width; }
            }
        }

        private static readonly Color Gold = new Color(1f, 0.78f, 0.25f);
        private float _gold, _shownGold;
        private Ship _ship;

        private void Tint(float k)
        {
            _shownGold = k;
            Color c = Color.Lerp(Color.white, Gold, k);
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(Mathf.Lerp(0.55f, 0.8f, k), 0.08f), new GradientAlphaKey(Mathf.Lerp(0.25f, 0.4f, k), 0.6f), new GradientAlphaKey(0f, 1f) });
            foreach (TrailRenderer t in _tail) if (t != null) t.colorGradient = g;
            if (_mast != null) _mast.colorGradient = g;
            foreach (Loose l in _loose) if (l != null && l.T != null) l.T.colorGradient = g;
        }

        private static void Set(TrailRenderer t, bool on, float time, float width)
        {
            if (t == null) return;
            t.emitting = on;
            t.time = time;
            t.widthMultiplier = width;
        }
    }
}
