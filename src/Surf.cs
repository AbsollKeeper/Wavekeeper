using UnityEngine;

namespace Wavekeeper
{
    // Jumping on the board (for the local rider): hold Jump to crouch and load the jump, let go to leap.
    // Landing a jump at least MinHeight high gives a speed bonus ("wave rush") for a while. Each jump adds a fixed share:
    //   a high one (BigJump or more, or off a yellow band) +25%, a lower one +15%; landing again while the bonus still
    //   runs adds to it (combo), up to 200 points (8X) = +70% speed (Board.RushToSpeed). The icon shows only "X" = points / 25.
    //   (the user, 2026-11-29). Height and an enemy near you also make it last longer.
    // Jumping while over a yellow wave band (Crest) doubles the height; storms make bands come more often.
    // One icon shows the combo and the bonus.
    internal static class Surf
    {
        // --- the numbers (code constants, agreed in chat; not cfg)
        private const float MaxCharge = 1.2f;                 // seconds of holding for the highest jump (the bar fills in that time)
        private const float UpMin = 3f, UpMax = 6f;           // m/s straight up: about 0.5 m .. 1.8 m high (3.7 m over a band)
        private const float Gravity = 9.81f;
        private const float CrestHeight = 2f;                 // jumping over a yellow band: twice as high (speed x sqrt 2)
        private const float HoldFull = 2f;                    // a full jump can be held this long, then it is called off
        private const float MinHeight = 1.2f;                 // lower hops give no bonus and don't count for the combo (no spamming)
        private const float AfloatHeight = 0.5f;              // the board's origin this close to the water = on the water
        private const float LeapHeight = 1f;                  // a jump can start this high (the board bobbing up on a wave; the user, 2026-12-01: letting go did nothing while it floated high)
        private const float MaxMeters = 4f;                   // height counted for the bonus time
        private const float EnemyRange = 40f;
        private const int MaxCombo = 8;
        // Tricks can push the rush past 8X, up to 12X (the user, 2026-12-01: "an extra special"); plain jumps stop at 8X
        // but don't take away what tricks built.
        private const int MaxTrickCombo = 12;
        internal const float MaxTrickPct = 300f;
        private const float MaxPct = 200f;                    // the top bonus (8X)
        private const float HighPct = 25f, LowPct = 15f;      // what one jump adds: high (BigJump+ or a band) / lower
        private const float BaseSeconds = 4f, SecondsPerMeter = 1f, EnemySeconds = 2f, ComboSeconds = 2f, MaxSeconds = 25f;   // the user, 2026-11-29: a big combo lasts longer (was 0.5 s per step, max 15)
        private const float LandKick = 4f;                    // m/s forward at most, right when you land with the bonus

        private static Ship _ship;
        private static float _charge;
        private static bool _charging, _jumping, _enemy, _crest;
        private static float _jumpAt, _maxHeight, _nextEnemyCheck;

        private static float _tickAt = -10f, _fullFor, _vy, _pendingLoad, _pendingUntil;
        private const float Buffer = 0.5f;  // a jump let go just off the water waits this long for the board to touch down
        private static bool _flying;        // the jump's rise and fall is ours: the ship's water forces would eat it
        private static bool _waitRelease;   // a held-too-long jump: let go of Jump before loading again
        private static Texture2D _px;

        internal static int Combo;
        internal static float Pct, Until;

        internal static float Charge01 { get { return _charging ? Mathf.Clamp01(_charge / MaxCharge) : 0f; } }
        internal static bool InAir { get { return _jumping; } }
        internal static bool Charging { get { return _charging; } }
        internal static float LeapAt = -10f, LandAt = -10f;

        // how much of each pose moment the local rider shows right now (0..1): loading/landing crouch, in the air, the
        // sail pull ("whip") as you leap: in fast, back slowly
        internal static Vector3 Moments()
        {
            float now = Time.time;
            float crouch = _charging ? Mathf.Lerp(0.35f, 1f, Charge01) : 0f;
            float tl = now - LandAt;
            if (tl >= 0f && tl < 0.3f) crouch = Mathf.Max(crouch, 0.8f * (1f - tl / 0.3f));
            float air = _jumping && now - LeapAt > 0.12f ? 1f : 0f;
            float tw = now - LeapAt, whip = 0f;
            if (tw >= 0f && tw < 0.15f) whip = tw / 0.15f;
            else if (tw >= 0.15f) whip = Mathf.Max(0f, 1f - (tw - 0.15f) / 0.6f);
            return new Vector3(crouch, air, whip);
        }

        // the speed bonus for this board (only the local rider's board has one)
        internal static float BonusFor(Ship ship)
        {
            if (ship == null || ship != _ship || Time.time > Until) return 0f;
            return Pct / 100f;
        }

        internal static void Tick(Ship ship, Rigidbody body, ZNetView nview)
        {
            if (ship != _ship) { _ship = ship; _charging = false; _jumping = false; }
            _tickAt = Time.time;
            float now = Time.time, dt = Time.deltaTime;
            Crest.Tick(ship);
            float water = Floating.GetLiquidLevel(ship.transform.position, 1f, LiquidType.Water);
            float height = ship.transform.position.y - water;
            bool afloat = height < AfloatHeight;
            bool held = ZInput.GetButton("Jump") || ZInput.GetButton("JoyJump");
            if (Chat.instance != null && Chat.instance.HasFocus()) held = false;

            if (_jumping)
            {
                _maxHeight = Mathf.Max(_maxHeight, height);
                if (!_enemy && now >= _nextEnemyCheck) { _nextEnemyCheck = now + 0.25f; _enemy = EnemyNear(ship.transform.position); }
                if (now - _jumpAt > 0.3f && afloat) Land(ship, body, nview);
            }
            Tricks.Tick(ship, nview);
            Drift.Tick(ship, body, nview, afloat);

            if (_waitRelease) { if (!held) _waitRelease = false; _charging = false; _charge = 0f; return; }
            // loading works any time (even in the air or bouncing on a wave), so a jump is never lost
            if (held)
            {
                _charging = true;
                _charge = Mathf.Min(MaxCharge, _charge + dt);
                _fullFor = _charge >= MaxCharge ? _fullFor + dt : 0f;
                if (_fullFor > HoldFull)
                {
                    _charging = false; _charge = 0f; _fullFor = 0f; _waitRelease = true;
                    Plugin.Debug("[jump] held full too long: called off");
                }
                return;
            }
            if (_charging)
            {
                // let go: leap now, or as soon as the board touches the water again (within Buffer seconds)
                _pendingLoad = Mathf.Clamp01(_charge / MaxCharge);
                _pendingUntil = now + Buffer;
                _charging = false; _charge = 0f; _fullFor = 0f;
            }
            if (_pendingUntil > 0f)
            {
                if (!_jumping && height < LeapHeight) { _pendingUntil = 0f; Leap(ship, body, nview, _pendingLoad); }
                else if (now > _pendingUntil) { _pendingUntil = 0f; Plugin.Debug("[jump] let go off the water (" + height.ToString("0.0") + " m up): no jump"); }
            }
        }

        // The jump bar: like the stamina bar turned upright, just right of the board's speed indicator (BoardCamera.HudPos),
        // only while you load a jump. It fills
        // as you hold Jump (MaxCharge seconds to the top) and blinks blue when nearly full: you are about to jump high.
        // Held full for HoldFull seconds, the jump is called off and the bar empties.
        internal static void DrawBar()
        {
            if (!_charging || Time.time - _tickAt > 0.25f || Hud.instance == null || Event.current == null || Event.current.type != EventType.Repaint) return;
            if (_px == null) { _px = new Texture2D(1, 1); _px.SetPixel(0, 0, Color.white); _px.Apply(); Object.DontDestroyOnLoad(_px); }
            float s = Screen.height / 1080f;
            float w = 7f * s, h = 85f * s;
            Vector2 hud = BoardCamera.HudPos();   // screen pixels, y up
            Rect r = new Rect(hud.x + 80f * s, Screen.height - hud.y - h * 0.5f, w, h);
            float k = Charge01;
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), _px);
            GUI.color = new Color(0.2f, 0.22f, 0.25f, 0.85f);
            GUI.DrawTexture(r, _px);
            if (k > 0f)
            {
                Color fill = new Color(1f, 0.83f, 0.25f);                                  // the stamina bar's yellow
                if (k >= 0.8f)
                {
                    float blink = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(10f, 22f, (k - 0.8f) / 0.2f));
                    fill = Color.Lerp(fill, new Color(0.35f, 0.75f, 1f), Mathf.Lerp(0.4f, 1f, blink));
                }
                GUI.color = fill;
                float fh = r.height * k;
                GUI.DrawTexture(new Rect(r.x, r.yMax - fh, r.width, fh), _px);
            }
            GUI.color = old;
        }

        private static void Leap(Ship ship, Rigidbody body, ZNetView nview, float c)
        {
            if (body == null || nview == null || !nview.IsValid() || !nview.IsOwner())
            {
                Plugin.Debug("[jump] not the board's owner: no jump");
                return;
            }
            float up = Mathf.Lerp(UpMin, UpMax, c);
            _crest = Crest.Over(ship.transform.position);
            if (_crest) up *= Mathf.Sqrt(CrestHeight);
            Vector3 v = body.linearVelocity;
            if (v.y < 0f) v.y = 0f;
            v.y += up;
            body.linearVelocity = v;
            Drift.Cancel(nview);
            _vy = up; _flying = true; LeapAt = Time.time;
            _jumping = true; _jumpAt = Time.time; _maxHeight = 0f; _nextEnemyCheck = 0f;
            _enemy = EnemyNear(ship.transform.position);
            Plugin.Debug("[jump] leap, load " + c.ToString("0.00") + ", up " + up.ToString("0.0") + " m/s, crest " + _crest + ", enemy " + _enemy);
        }

        // after the ship's own physics step: the board flies a clean arc until it is back on the water
        internal static void Fly(Ship ship, Rigidbody body, float dt)
        {
            if (!_flying || ship != _ship || body == null) return;
            _vy -= Gravity * Tricks.Gravity * dt;   // a trick hangs in the air a little longer
            float water = Floating.GetLiquidLevel(ship.transform.position, 1f, LiquidType.Water);
            if (_vy < 0f && ship.transform.position.y - water < AfloatHeight) { _flying = false; return; }
            Vector3 v = body.linearVelocity;
            v.y = _vy;
            body.linearVelocity = v;
        }

        private static void Land(Ship ship, Rigidbody body, ZNetView nview)
        {
            _jumping = false; _flying = false; LandAt = Time.time;
            float now = Time.time;
            int tricks; float trickPct; bool crashed;
            Tricks.Land(ship, body, nview, out tricks, out trickPct, out crashed);
            if (crashed) return;   // landed crooked: no bonus from this jump
            bool counts = _maxHeight >= MinHeight;
            if (!counts && tricks == 0)
            {
                Plugin.Debug("[jump] landed: only " + _maxHeight.ToString("0.0") + " m high, no bonus");
                return;
            }
            float meters = Mathf.Clamp(_maxHeight, 0f, MaxMeters);
            bool chained = now <= Until;
            // each landed trick is one more step of the combo, like a jump (Tricks)
            int steps = (counts ? 1 : 0) + tricks;
            int comboCap = tricks > 0 ? MaxTrickCombo : Mathf.Max(MaxCombo, chained ? Combo : 0);
            Combo = chained ? Mathf.Min(comboCap, Combo + steps) : Mathf.Min(comboCap, steps);
            float pct = (counts ? (_maxHeight >= BigJump || _crest ? HighPct : LowPct) : 0f) + trickPct;
            float cap = tricks > 0 ? MaxTrickPct : Mathf.Max(MaxPct, chained ? Pct : 0f);
            Pct = Mathf.Min(cap, (chained ? Pct : 0f) + pct);
            TrickShow.Landed(Pct / 25f);
            float secs = BaseSeconds + SecondsPerMeter * meters + (_enemy ? EnemySeconds : 0f) + ComboSeconds * (Combo - 1);
            secs = Mathf.Min(MaxSeconds, secs);
            Until = now + secs;

            if (body != null && nview != null && nview.IsValid() && nview.IsOwner())
            {
                Vector3 fwd = ship.transform.forward; fwd.y = 0f; fwd.Normalize();
                body.AddForce(fwd * (LandKick * Mathf.Min(1f, Pct / MaxPct) + 1f), ForceMode.VelocityChange);
            }
            Rush.Show(secs);
            if (_maxHeight >= BigJump || _crest || tricks > 0) Cheer(ship);
            Plugin.Debug("[jump] landed: height " + _maxHeight.ToString("0.0") + " m, crest " + _crest + ", enemy " + _enemy + ", tricks " + tricks + ", combo " + Combo
                + " -> +" + pct.ToString("0") + "% = +" + Pct.ToString("0") + "% for " + secs.ToString("0.0") + " s");
        }

        // a high jump (or one off a yellow band) lands with a show: the board's big splash, a sparkle and a chime
        private const float BigJump = 2.5f;

        private static void Cheer(Ship ship)
        {
            Vector3 at = ship.transform.position;
            Quaternion rot = Quaternion.identity;
            if (ship.m_waterImpactEffect != null) ship.m_waterImpactEffect.Create(at, rot);
            Player p = Player.m_localPlayer;
            Vector3 me = p != null ? p.transform.position + Vector3.up * 1.2f : at;
            Spawn("fx_crit", me, CritVolume);
            Spawn("sfx_dverger_heal_finish", me, 1f);
        }

        private const float CritVolume = 0.45f;   // the user, 2026-11-29: the crit sound was too loud

        internal static void Spawn(string prefab, Vector3 at, float volume)
        {
            GameObject fx = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefab) : null;
            if (fx == null) { Plugin.Debug("[jump] effect not found: " + prefab); return; }
            GameObject go = Object.Instantiate(fx, at, Quaternion.identity);
            if (volume < 1f)
                foreach (ZSFX z in go.GetComponentsInChildren<ZSFX>(true)) z.SetVolumeModifier(volume);
        }

        internal static bool Stormy()
        {
            EnvMan env = EnvMan.instance;
            if (env == null) return false;
            EnvSetup cur = env.GetCurrentEnvironment();
            string n = cur != null && cur.m_name != null ? cur.m_name.ToLowerInvariant() : "";
            return n.Contains("storm") || env.GetWindIntensity() >= 0.85f;
        }

        // any enemy (serpent, drake, anything hostile, at sea or on a river bank): one is enough
        private static bool EnemyNear(Vector3 at)
        {
            Player me = Player.m_localPlayer;
            if (me == null) return false;
            foreach (Character c in Character.GetAllCharacters())
            {
                if (c == null || c == me || c.IsPlayer() || c.IsDead() || c.IsTamed()) continue;
                if ((c.transform.position - at).sqrMagnitude > EnemyRange * EnemyRange) continue;
                if (BaseAI.IsEnemy(me, c)) return true;
            }
            return false;
        }
    }

    // The one bonus icon: combo and total speed bonus; it runs out with the bonus.
    internal class Rush : StatusEffect
    {
        private static Rush _template;
        internal static Sprite Icon;

        public override string GetIconText()
        {
            // only the time left under the icon; the combo is the big tilted "3X" on the icon (RushHud), no % (the user, 2026-11-29)
            return base.GetIconText();
        }

        internal static void Show(float seconds)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            if (_template == null)
            {
                _template = ScriptableObject.CreateInstance<Rush>();
                _template.name = "Wavekeeper_Rush";
                _template.m_name = "Wave rush";
                _template.m_tooltip = "Faster on the water after a jump. Higher jumps, enemies nearby and chained jumps make it bigger and longer. Jump while over a yellow wave band to jump twice as high.";
                _template.m_icon = Icon;
            }
            if (_template.m_icon == null) _template.m_icon = Icon;
            _template.m_ttl = seconds;
            SEMan man = p.GetSEMan();
            StatusEffect on = man.GetStatusEffect(_template.NameHash());
            if (on == null) on = man.AddStatusEffect(_template, true, 0, 0f, 0);
            if (on != null) { on.m_ttl = seconds; on.ResetTime(); }
        }
    }
}

namespace Wavekeeper
{
    // The combo on the bonus icon, like a thumbnail stamp: a big tilted yellow "3X" with a dark outline over the icon.
    [HarmonyLib.HarmonyPatch]
    internal static class RushHud
    {
        private const string Name = "wk_combo";

        [HarmonyLib.HarmonyPatch(typeof(Hud), "UpdateStatusEffects"), HarmonyLib.HarmonyPostfix]
        private static void Stamp(Hud __instance, System.Collections.Generic.List<StatusEffect> statusEffects, System.Collections.Generic.List<RectTransform> ___m_statusEffects)
        {
            if (statusEffects == null || ___m_statusEffects == null) return;
            for (int i = 0; i < statusEffects.Count && i < ___m_statusEffects.Count; i++)
            {
                RectTransform slot = ___m_statusEffects[i];
                if (slot == null) continue;
                Transform old = slot.Find(Name);
                bool ours = statusEffects[i] is Rush && Surf.Pct > 0f;
                if (!ours) { if (old != null) old.gameObject.SetActive(false); continue; }
                TMPro.TMP_Text tx = old != null ? old.GetComponent<TMPro.TMP_Text>() : Make(slot);
                if (tx == null) continue;
                tx.gameObject.SetActive(true);
                tx.text = (Surf.Pct / 25f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "X";
                // past 8X (only tricks get there): the special colour, pulsing pink to violet
                if (Surf.Pct > 200f) tx.color = Color.Lerp(new Color(1f, 0.4f, 0.95f), new Color(0.6f, 0.35f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.time * 6f));
                else tx.color = new Color(1f, 0.86f, 0.15f);
            }
        }

        private static TMPro.TMP_Text Make(RectTransform slot)
        {
            Transform time = slot.Find("TimeText");
            Transform icon = slot.Find("Icon");
            if (time == null || icon == null) return null;
            GameObject go = Object.Instantiate(time.gameObject, slot, false);
            go.name = Name;
            TMPro.TMP_Text tx = go.GetComponent<TMPro.TMP_Text>();
            if (tx == null) { Object.Destroy(go); return null; }
            RectTransform rt = (RectTransform)go.transform;
            RectTransform ir = (RectTransform)icon;
            rt.anchorMin = ir.anchorMin; rt.anchorMax = ir.anchorMax; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = ir.anchoredPosition + new Vector2(6f, 8f);
            rt.sizeDelta = ir.sizeDelta * 1.4f;
            rt.localRotation = Quaternion.Euler(0f, 0f, 14f);
            tx.alignment = TMPro.TextAlignmentOptions.Center;
            tx.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            tx.fontSize = tx.fontSize * 2.2f;
            tx.fontStyle = TMPro.FontStyles.Bold;
            tx.color = new Color(1f, 0.86f, 0.15f);
            tx.outlineWidth = 0.28f;
            tx.outlineColor = new Color32(40, 18, 0, 255);
            tx.raycastTarget = false;
            go.transform.SetAsLastSibling();
            return tx;
        }
    }
}
