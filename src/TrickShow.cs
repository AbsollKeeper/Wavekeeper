using System.Collections.Generic;
using UnityEngine;

namespace Wavekeeper
{
    // Trick points and names (the user, 2026-12-01: "a name generator of silly tricks that don't exist", popping up small
    // beside the rider, rising and glowing).
    //   Each full turn in the air (Tricks) shows a made-up name and its points: "+150 Drunken Troll Somersault".
    //   Two or three turns on the same axis in one jump say Double / Triple / Quadruple...
    //   A clean landing shows the jump's total: the points times the wave rush's X after that landing.
    //   The best jump is kept on the character (per world) and a better one says NEW BEST.
    //   A crooked landing shows BAIL in red and the jump's points are lost.
    // Only on the rider's own screen. All text is English (house rule).
    internal static class TrickShow
    {
        // --- the numbers (code constants, not cfg)
        private const int SpinPts = 100, FlipPts = 150, RollPts = 120;
        private const float Life = 1.9f, Grow = 0.28f, Rise = 110f;      // seconds on screen, seconds to pop up, pixels it rises
        private const float BaseSize = 26f;                               // font size at 1080p

        internal enum Axis { Spin, Flip, Roll }

        private class Pop { public string Text; public Color Colour, Glow; public float Born, Size, Lift; }
        private static readonly List<Pop> Pops = new List<Pop>();
        private static int _jumpPts, _turns;
        private static GUIStyle _style;
        private static Font _font;

        // ------------------------------------------------------------ the names

        private static readonly string[] Adjectives =
        {
            "Drunken", "Soggy", "Furious", "Upside-down", "Greasy", "Holy", "Feral", "Sleepy", "Frosty", "Smoky",
            "Grumpy", "Reckless", "Wobbly", "Royal", "Cursed", "Slippery", "Thundering", "Ticklish", "Bearded", "Salty",
            "Haunted", "Spicy", "Bashful", "Mighty", "Rusty", "Glorious", "Tipsy", "Shameless", "Ancient", "Turbo",
        };
        private static readonly string[] Things =
        {
            "Troll", "Greydwarf", "Neck", "Boar", "Draugr", "Serpent", "Deathsquito", "Lox", "Goblin", "Moder",
            "Yagluth", "Bonemass", "Haldor", "Hugin", "Mead", "Turnip", "Carrot", "Herring", "Valkyrie", "Odin",
            "Loki", "Fenrir", "Jotun", "Seeker", "Fuling", "Wraith", "Cultist", "Blob", "Leech", "Bjorn",
        };
        private static readonly string[] SpinWords = { "Whirl", "Twister", "Tornado", "Helicopter", "Spinner", "Pirouette", "Whirligig", "Cyclone" };
        private static readonly string[] FlipWords = { "Somersault", "Flip", "Flapjack", "Backflop", "Head-over-heels", "Cartwheel", "Tumble", "Loop" };
        private static readonly string[] RollWords = { "Barrel", "Corkscrew", "Roll", "Log Roll", "Rotisserie", "Sidewinder", "Screw", "Spiral" };
        private static readonly string[] Times = { "", "", "Double ", "Triple ", "Quadruple ", "Quintuple ", "Ludicrous " };

        private static string Name(Axis a, int count)
        {
            string[] words = a == Axis.Spin ? SpinWords : a == Axis.Flip ? FlipWords : RollWords;
            string times = Times[Mathf.Clamp(count, 0, Times.Length - 1)];
            string adj = Adjectives[Random.Range(0, Adjectives.Length)];
            string thing = Things[Random.Range(0, Things.Length)];
            string word = words[Random.Range(0, words.Length)];
            // now and then the thing owns it: "Loki's Soggy Corkscrew"
            return Random.value < 0.3f ? times + thing + "'s " + adj + " " + word : times + adj + " " + thing + " " + word;
        }

        // ------------------------------------------------------------ what Tricks and Surf tell us

        // a full turn on one axis, the count-th on that axis this jump
        internal static void Turn(Axis a, int count)
        {
            int pts = (a == Axis.Spin ? SpinPts : a == Axis.Flip ? FlipPts : RollPts) * Mathf.Max(1, count);
            _jumpPts += pts; _turns++;
            Add("+" + pts + "  " + Name(a, count), new Color(1f, 0.9f, 0.45f), new Color(1f, 0.6f, 0.1f), 1f);
            Plugin.Debug("[trick] +" + pts + " points (" + _jumpPts + " this jump)");
        }

        // a clean landing: the jump's points times the rush's X
        internal static void Landed(float x)
        {
            if (_turns == 0) { _jumpPts = 0; return; }
            float mult = Mathf.Max(1f, x);
            int total = Mathf.RoundToInt(_jumpPts * mult);
            string line = total.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + "  (x" + mult.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + ")";
            bool best = Records.Submit(total, mult);   // the best per world lives in Wave Records
            Color gold = mult > 8f ? new Color(1f, 0.5f, 1f) : new Color(1f, 0.95f, 0.6f);
            Add(line, gold, mult > 8f ? new Color(0.6f, 0.2f, 1f) : new Color(1f, 0.55f, 0f), 1.45f);
            if (best) Add("NEW BEST!", new Color(0.6f, 1f, 1f), new Color(0.1f, 0.6f, 1f), 1.3f);
            Plugin.Debug("[trick] landed " + _jumpPts + " points x" + mult.ToString("0.#") + " = " + total + (best ? " (new best)" : ""));
            _jumpPts = 0; _turns = 0;
        }

        internal static void Bail()
        {
            if (_turns > 0 || _jumpPts > 0) Add("BAIL!", new Color(1f, 0.35f, 0.3f), new Color(0.6f, 0f, 0f), 1.3f);
            _jumpPts = 0; _turns = 0;
        }

        internal static void Clear() { _jumpPts = 0; _turns = 0; }

        // ------------------------------------------------------------ the popups

        private static void Add(string text, Color c, Color glow, float size)
        {
            Pops.Add(new Pop { Text = text, Colour = c, Glow = glow, Born = Time.time, Size = size });
        }

        internal static void Draw()
        {
            if (Pops.Count == 0 || Event.current == null || Event.current.type != EventType.Repaint) return;
            float now = Time.time;
            Pops.RemoveAll(o => now - o.Born > Life);
            Player p = Player.m_localPlayer;
            Camera cam = GameCamera.instance != null ? GameCamera.instance.GetComponent<Camera>() : Camera.main;
            if (p == null || cam == null || Hud.IsUserHidden()) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
                _font = GameFont();
                if (_font != null) _style.font = _font;
            }
            // beside the rider: a bit to the right of him and at chest height
            Vector3 at = p.transform.position + cam.transform.right * 0.9f + Vector3.up * 1.3f;
            Vector3 sp = cam.WorldToScreenPoint(at);
            if (sp.z <= 0f) return;
            float s = Screen.height / 1080f;
            Color old = GUI.color;
            // the newest line sits lowest; each older one is pushed up by the full height of the lines below it
            // (their real size, so big totals never cover the names), sliding there smoothly
            float stack = 0f;
            for (int k = Pops.Count - 1; k >= 0; k--)
            {
                Pop o = Pops[k];
                o.Lift = o.Lift <= 0f && stack <= 0f ? 0f : Mathf.Lerp(o.Lift, stack, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
                stack += BaseSize * o.Size * 1.3f;
            }
            foreach (Pop o in Pops)
            {
                float t = now - o.Born;
                // pops up from small with a little overshoot, rises, fades at the end
                float g = Mathf.Clamp01(t / Grow);
                float scale = g < 1f ? Mathf.Lerp(0.25f, 1.12f, Mathf.SmoothStep(0f, 1f, g)) : Mathf.Lerp(1.12f, 1f, Mathf.Clamp01((t - Grow) / 0.15f));
                float alpha = 1f - Mathf.Clamp01((t - (Life - 0.5f)) / 0.5f);
                float size = BaseSize * o.Size * scale * s;
                _style.fontSize = Mathf.Max(6, Mathf.RoundToInt(size));
                float x = sp.x + 10f * s;
                float y = Screen.height - sp.y - Rise * s * (t / Life) - o.Lift * s;
                Rect r = new Rect(x, y - size, 900f * s, size * 2f);
                // the glow: the text smeared around itself in the glow colour, pulsing
                float pulse = 0.55f + 0.45f * Mathf.Sin(t * 14f);
                Color gc = o.Glow; gc.a = 0.22f * pulse * alpha;
                GUI.color = gc;
                float w = Mathf.Max(1.5f, 3f * s);
                for (int i = 0; i < 8; i++)
                {
                    float ang = i * Mathf.PI / 4f;
                    GUI.Label(new Rect(r.x + Mathf.Cos(ang) * w, r.y + Mathf.Sin(ang) * w, r.width, r.height), o.Text, _style);
                }
                Color sh = new Color(0.1f, 0.05f, 0f, 0.85f * alpha);
                GUI.color = sh;
                GUI.Label(new Rect(r.x + 1.5f * s, r.y + 1.5f * s, r.width, r.height), o.Text, _style);
                // a shimmer running through the colour
                Color c = Color.Lerp(o.Colour, Color.white, 0.25f + 0.25f * Mathf.Sin(t * 9f));
                c.a = alpha;
                GUI.color = c;
                GUI.Label(r, o.Text, _style);
            }
            GUI.color = old;
        }

        private static Font GameFont()
        {
            Font pick = null;
            foreach (Font f in Resources.FindObjectsOfTypeAll<Font>())
            {
                if (f == null || f.name == null) continue;
                if (f.name.Contains("AveriaSerifLibre-Bold")) return f;
                if (pick == null && f.name.Contains("AveriaSerif")) pick = f;
            }
            return pick;
        }
    }
}
