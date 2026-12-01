using UnityEngine;

namespace Wavekeeper
{
    // The yellow wave bands (local rider only): every few seconds a flat yellow band appears straight ahead of the board,
    // lying on the water, with ">>>" arrows that run the way you were sailing. From then on it is on its own: it rolls
    // toward where you were at a steady speed, in a fixed direction, whatever you do with the board.
    // Jumping while the board is over the band doubles the jump's height (Surf). They come at random times within a range (not every N s, so you can't count them); in a storm about twice as often.
    internal static class Crest
    {
        private const float MinEvery = 4f, MaxEvery = 7f;               // seconds between bands, picked at random each time
        private const float StormMin = 2f, StormMax = 5f, Retry = 1f;   // ... in a storm
        private const float Ahead = 24f, Speed = 5f;                    // where it appears (m ahead), how fast it rolls (m/s)
        private const float HalfWidth = 6f, HalfDepth = 1.6f;           // the band: 12 m across, 3.2 m along the way
        private const float MinSpeed = 3f, MaxAge = 12f;
        private const float ArrowSpeed = 1.2f;                          // arrow rows per second, running forward
        private const int Across = 13, Along = 5;                       // mesh points (it follows the wave's shape)

        private static bool _on, _used;
        private static Vector3 _p, _axis, _side;   // a point on the crest, the travel axis it was found on, along the band
        private static float _born, _next, _usedAt;
        private static GameObject _go;
        private static Mesh _mesh;
        private static Material _mat;
        private static Vector3[] _v;

        internal static void Tick(Ship ship)
        {
            float now = Time.time;
            Rigidbody body = ship.GetComponent<Rigidbody>();
            float speed = body != null ? body.linearVelocity.magnitude : 0f;
            bool sailing = (int)ship.GetSpeedSetting() >= 2 && speed >= MinSpeed;
            Vector3 pos = ship.transform.position;

            if (_on)
            {
                _p -= _axis * Speed * Time.deltaTime;
                if (now - _born > MaxAge || (pos - _p).sqrMagnitude > 70f * 70f || (_used && now - _usedAt > 0.6f)) Clear();
            }
            if (!_on && sailing && now >= _next)
            {
                if (Spawn(ship)) { _born = now; _next = now + (Surf.Stormy() ? Random.Range(StormMin, StormMax) : Random.Range(MinEvery, MaxEvery)); }
                else _next = now + Retry;
            }
            Draw(now);
        }

        // jumping with the board over the band? (each band gives it once, then fades)
        internal static bool Over(Vector3 pos)
        {
            if (!_on || _used) return false;
            Vector3 d = pos - _p;
            if (Mathf.Abs(Vector3.Dot(d, _axis)) > HalfDepth + 0.5f || Mathf.Abs(Vector3.Dot(d, _side)) > HalfWidth) return false;
            _used = true; _usedAt = Time.time;
            return true;
        }

        internal static void Clear()
        {
            _on = false; _used = false;
            if (_go != null) _go.SetActive(false);
        }

        private static float Level(Vector3 p) { return Floating.GetLiquidLevel(p, 1f, LiquidType.Water); }

        private static bool Spawn(Ship ship)
        {
            Vector3 fwd = ship.transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) return false;
            fwd.Normalize();
            _axis = fwd;
            _side = Vector3.Cross(Vector3.up, fwd).normalized;
            _p = ship.transform.position + fwd * Ahead;
            _on = true; _used = false;
            Plugin.Debug("[crest] band " + Ahead + " m ahead" + (Surf.Stormy() ? " (storm)" : ""));
            return true;
        }

        private static void Make()
        {
            _go = new GameObject("wk_crest");
            Object.DontDestroyOnLoad(_go);
            _mesh = new Mesh { name = "wk_crest" };
            _mesh.MarkDynamic();
            _v = new Vector3[Across * Along];
            Vector2[] uv = new Vector2[_v.Length];
            int[] tris = new int[(Across - 1) * (Along - 1) * 6];
            int k = 0;
            for (int j = 0; j < Along; j++)
                for (int i = 0; i < Across; i++)
                {
                    // u across the band (4 arrows side by side), v along the way (one arrow row per band depth)
                    uv[j * Across + i] = new Vector2(i / (float)(Across - 1) * 4f, j / (float)(Along - 1));
                    if (i < Across - 1 && j < Along - 1)
                    {
                        int a = j * Across + i, b = a + 1, c = a + Across, d = c + 1;
                        tris[k++] = a; tris[k++] = c; tris[k++] = b;
                        tris[k++] = b; tris[k++] = c; tris[k++] = d;
                    }
                }
            _mesh.vertices = _v;
            _mesh.uv = uv;
            _mesh.triangles = tris;
            _go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            MeshRenderer mr = _go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            Shader sh = Shader.Find("Sprites/Default");
            _mat = new Material(sh) { mainTexture = Arrows(), name = "wk_crest" };
            mr.sharedMaterial = _mat;
        }

        // one tile: a soft yellow wash with a ">" chevron pointing up the tile (= forward)
        private static Texture2D Arrows()
        {
            const int S = 64;
            Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, name = "wk_arrows" };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S - 0.5f, v = (y + 0.5f) / S;
                    // chevron: two strokes meeting at the top middle
                    float tip = 0.78f - Mathf.Abs(u) * 1.1f;
                    float d = Mathf.Abs(v - tip);
                    float stroke = Mathf.Abs(u) < 0.36f ? Mathf.Clamp01(1f - (d - 0.06f) / 0.04f) : 0f;
                    float a = Mathf.Max(0.18f, stroke * 0.85f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            Object.DontDestroyOnLoad(t);
            return t;
        }

        private static void Draw(float now)
        {
            if (!_on) { if (_go != null && _go.activeSelf) _go.SetActive(false); return; }
            if (_go == null) Make();
            if (!_go.activeSelf) _go.SetActive(true);
            _go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            for (int j = 0; j < Along; j++)
            {
                float t = Mathf.Lerp(-HalfDepth, HalfDepth, j / (float)(Along - 1));
                for (int i = 0; i < Across; i++)
                {
                    float s = Mathf.Lerp(-HalfWidth, HalfWidth, i / (float)(Across - 1));
                    Vector3 q = _p + _axis * t + _side * s;
                    q.y = Level(q) + 0.06f;
                    _v[j * Across + i] = q;
                }
            }
            _mesh.vertices = _v;
            _mesh.RecalculateBounds();
            // soft glow; fades out once used; the arrows run forward
            float alpha = 0.45f + 0.12f * Mathf.Sin(now * 4f);
            if (_used) alpha *= Mathf.Clamp01(1f - (now - _usedAt) / 0.6f);
            _mat.color = new Color(1f, 0.85f, 0.2f, alpha);
            _mat.mainTextureOffset = new Vector2(0f, -now * ArrowSpeed);
        }
    }
}
