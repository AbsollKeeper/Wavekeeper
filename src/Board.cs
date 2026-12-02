using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Wavekeeper
{
    // The windsurf board: a copy of the game's raft (it floats, rides the waves and sails like any ship) with the raft's
    // looks and solid parts switched off, and the board from the Board Bench editor built from the game's own meshes.
    // The sail and the wishbone hang on one joint at the mast ("rig"); the rider holds the wishbone and stands in the
    // straps (BoardView poses him). Built with the hammer near a workbench.
    [HarmonyPatch]
    internal static class Board
    {
        internal const string PrefabName = "Wavekeeper_Board";
        private static GameObject _prefab;

        // how high the board sits on the raft's body: the bottom of our board where the raft's logs start
        internal const float ModelY = 0.4f;
        // sailing, compared with the raft (agreed: faster than the raft, one person, no cargo)
        // floating box width and the weight's height (low = it rights itself)
        internal const float FloatWidth = 2.2f, WeightY = -0.5f;
        internal static Vector3 HullCentre, HullSize;
        private const float SailForce = 2.2f, Steer = 1.0f, RudderSpeed = 1.6f, ForwardDamping = 0.6f;

        [HarmonyPatch(typeof(ZNetScene), "Awake"), HarmonyPostfix]
        private static void RegisterPrefab(ZNetScene __instance)
        {
            if (_prefab == null)
            {
                try { _prefab = Build(__instance); }
                catch (System.Exception e) { Plugin.Log.LogError("[board] could not build the board: " + e); }
            }
            if (_prefab == null) return;
            if (Rush.Icon == null)
            {
                Rush.Icon = BoardIcon.Make(_prefab.transform.Find("wk_model"));
                Piece pc = _prefab.GetComponent<Piece>();
                if (Rush.Icon != null && pc != null) pc.m_icon = Rush.Icon;
            }
            if (!__instance.m_prefabs.Contains(_prefab)) __instance.m_prefabs.Add(_prefab);
            Dictionary<int, GameObject> named = AccessTools.Field(typeof(ZNetScene), "m_namedPrefabs").GetValue(__instance) as Dictionary<int, GameObject>;
            if (named != null) named[PrefabName.GetStableHashCode()] = _prefab;
            if (ObjectDB.instance != null) AddToHammer(ObjectDB.instance);
        }

        [HarmonyPatch(typeof(ObjectDB), "Awake"), HarmonyPostfix]
        private static void DBAwake(ObjectDB __instance) { AddToHammer(__instance); }

        [HarmonyPatch(typeof(ObjectDB), "CopyOtherDB"), HarmonyPostfix]
        private static void DBCopy(ObjectDB __instance) { AddToHammer(__instance); }

        private static void AddToHammer(ObjectDB db)
        {
            if (_prefab == null || db == null || db.m_items == null || db.m_items.Count == 0) return;
            GameObject hammer = db.GetItemPrefab("Hammer");
            PieceTable table = hammer != null ? hammer.GetComponent<ItemDrop>().m_itemData.m_shared.m_buildPieces : null;
            if (table == null) return;
            Piece piece = _prefab.GetComponent<Piece>();
            // recipe agreed with the user: fine wood (board, mast), wolf pelt (sail), silver (fittings), needle (Plains)
            List<Piece.Requirement> reqs = new List<Piece.Requirement>();
            AddReq(db, reqs, "FineWood", 10);
            AddReq(db, reqs, "WolfPelt", 4);
            AddReq(db, reqs, "Silver", 2);
            AddReq(db, reqs, "Needle", 5);
            piece.m_resources = reqs.ToArray();
            GameObject wb = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("piece_workbench") : null;
            piece.m_craftingStation = wb != null ? wb.GetComponent<CraftingStation>() : null;
            if (!table.m_pieces.Contains(_prefab)) table.m_pieces.Add(_prefab);
        }

        private static void AddReq(ObjectDB db, List<Piece.Requirement> reqs, string item, int amount)
        {
            GameObject ip = db.GetItemPrefab(item);
            if (ip != null) reqs.Add(new Piece.Requirement { m_resItem = ip.GetComponent<ItemDrop>(), m_amount = amount, m_recover = true });
            else Plugin.Log.LogWarning("[board] recipe item not found: " + item);
        }

        internal static bool IsBoard(Ship s) { return s != null && s.GetComponent<BoardView>() != null; }

        private static GameObject Build(ZNetScene scene)
        {
            if (!Data.Loaded) { Plugin.Log.LogWarning("[board] no board data: the board is not added."); return null; }
            GameObject raft = scene.GetPrefab("Raft");
            if (raft == null) { Plugin.Log.LogWarning("[board] the game's raft was not found: no board."); return null; }
            GameObject holder = new GameObject("Wavekeeper_Holder");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            GameObject root = Object.Instantiate(raft, holder.transform, false);
            root.name = PrefabName;
            Ship ship = root.GetComponent<Ship>();
            if (Plugin.DetailedLog.Value) Dump(root.transform, "");

            // the raft's looks and its solid parts go; its float box, its trigger and its effects stay
            int visLayer = -1;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                // everything that draws the raft: logs, sail, and its ropes (line renderers); effects stay
                if (r is ParticleSystemRenderer) continue;
                if (visLayer < 0 && r is MeshRenderer) visLayer = r.gameObject.layer;
                r.enabled = false;
            }
            foreach (LODGroup g in root.GetComponentsInChildren<LODGroup>(true)) g.enabled = false;
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                if (c != ship.m_floatCollider && !c.isTrigger) c.enabled = false;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.ToLowerInvariant().Contains("ladder")) t.gameObject.SetActive(false);

            // our board
            Transform model = new GameObject("wk_model").transform;
            model.SetParent(root.transform, false);
            model.localPosition = new Vector3(0f, ModelY, 0f);
            Bounds hull;
            BoardModel.Build(model, visLayer < 0 ? root.layer : visLayer, out hull);

            // solid hull, floating box and the "on board" trigger sized to the board
            GameObject hullGo = new GameObject("wk_hull");
            hullGo.layer = root.layer;
            hullGo.transform.SetParent(root.transform, false);
            BoxCollider hc = hullGo.AddComponent<BoxCollider>();
            hc.center = hull.center + new Vector3(0f, ModelY, 0f);
            hc.size = hull.size;
            HullCentre = hc.center;
            HullSize = hc.size;
            if (ship.m_floatCollider != null)
            {
                BoxCollider fc = ship.m_floatCollider;
                Vector3 c = fc.transform.InverseTransformPoint(root.transform.TransformPoint(hc.center));
                fc.center = new Vector3(c.x, fc.center.y, c.z);
                // wider than the board: the floating is pushed up at the box's corners, so a wide box keeps it upright
                fc.size = new Vector3(Mathf.Max(FloatWidth, hull.size.x), fc.size.y, hull.size.z);
            }
            foreach (Collider c in root.GetComponents<Collider>())
            {
                BoxCollider b = c as BoxCollider;
                if (b == null || !b.isTrigger || b == ship.m_floatCollider) continue;
                b.center = new Vector3(hull.center.x, ModelY + 1.3f, hull.center.z);
                b.size = new Vector3(Mathf.Max(1.6f, hull.size.x + 0.8f), 3f, hull.size.z + 0.6f);
            }

            // one rider, standing where the editor put him; the whole board is what you point at to ride
            ShipControlls sc = ship.m_shipControlls != null ? ship.m_shipControlls : root.GetComponentInChildren<ShipControlls>(true);
            if (sc != null)
            {
                // the helm spot moves to the middle of the board: the game lets go of a rider too far from it
                sc.transform.position = root.transform.TransformPoint(hc.center);
                Transform ap = sc.m_attachPoint != null ? sc.m_attachPoint : new GameObject("wk_attach").transform;
                ap.SetParent(model, false);
                ap.localPosition = Data.Stand;
                ap.localRotation = Quaternion.Euler(0f, Data.Yaw, 0f);
                sc.m_attachPoint = ap;
                sc.m_hoverText = "Windsurf Board";
                sc.m_maxUseRange = Mathf.Max(sc.m_maxUseRange, 4f);   // reach the wishbone from the water
                // the spot to press E: the wishbone, between the two hands (it tilts with the sail)
                Transform rig = model.Find("wk_rig");
                if (rig != null)
                {
                    Vector3 gl = Data.GripL - rig.localPosition, gr = Data.GripR - rig.localPosition;
                    GameObject hov = new GameObject("wk_use");
                    hov.layer = sc.gameObject.layer;
                    hov.transform.SetParent(rig, false);
                    hov.transform.localPosition = (gl + gr) * 0.5f;
                    BoxCollider hb = hov.AddComponent<BoxCollider>();
                    Vector3 span = gr - gl;
                    hb.size = new Vector3(Mathf.Abs(span.x) + 0.35f, Mathf.Abs(span.y) + 0.35f, Mathf.Abs(span.z) + 0.6f);
                    hov.AddComponent<BoardUse>();
                    Plugin.Debug("[board] use spot on the wishbone at " + hov.transform.localPosition + " size " + hb.size + ", layer " + LayerMask.LayerToName(hov.layer));
                }
                // and the whole mast (the user, 2026-11-30: aiming anywhere on it rides too)
                foreach (Transform t in model)
                {
                    if (!t.name.StartsWith("wk_mast_")) continue;
                    MeshFilter mf = t.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    Bounds mb = mf.sharedMesh.bounds;
                    GameObject mu = new GameObject("wk_use_mast");
                    mu.layer = sc.gameObject.layer;
                    mu.transform.SetParent(t, false);
                    mu.transform.localPosition = mb.center;
                    BoxCollider mc = mu.AddComponent<BoxCollider>();
                    Vector3 sz = mb.size, ls = t.localScale;
                    // at least 0.3 m thick in the world, whatever the piece's stretch
                    sz.x = Mathf.Max(sz.x, 0.3f / Mathf.Max(0.01f, Mathf.Abs(ls.x)));
                    sz.y = Mathf.Max(sz.y, 0.3f / Mathf.Max(0.01f, Mathf.Abs(ls.y)));
                    sz.z = Mathf.Max(sz.z, 0.3f / Mathf.Max(0.01f, Mathf.Abs(ls.z)));
                    mc.size = sz;
                    mu.AddComponent<BoardUse>();
                    Plugin.Debug("[board] use spot on the mast " + t.name + " size " + sz);
                }
                Plugin.Debug("[board] rider spot " + Data.Stand + " facing " + Data.Yaw);
            }
            else Plugin.Log.LogWarning("[board] the raft has no helm: nobody can ride the board.");

            // sails faster than the raft
            ship.m_sailForceFactor *= SailForce;
            ship.m_stearForce *= Steer;
            ship.m_rudderSpeed *= RudderSpeed;
            ship.m_dampingForward *= ForwardDamping;
            BaseDampForward = ship.m_dampingForward;
            BaseDampSide = ship.m_dampingSideway;
            Plugin.Debug("[board] sail force " + ship.m_sailForceFactor + ", steer " + ship.m_stearForce + ", rudder speed " + ship.m_rudderSpeed
                + ", damping fwd " + ship.m_dampingForward + " side " + ship.m_dampingSideway + ", hull " + hull.size.ToString("0.00"));

            // wear and breaking show our board, not the raft's hidden logs (it broke into raft logs)
            WearNTear wnt = root.GetComponent<WearNTear>();
            // jumps land hard: the board takes no damage from bumps and landings (the raft's impact damage)
            foreach (ImpactEffect ie in root.GetComponentsInChildren<ImpactEffect>(true)) ie.m_damageToSelf = false;
            ship.m_waterImpactDamage = 0f;   // the ship's own "hit the water hard" damage (10 per landing)
            if (wnt != null)
            {
                wnt.m_new = model.gameObject; wnt.m_worn = model.gameObject; wnt.m_broken = model.gameObject; wnt.m_wet = null;
                wnt.m_fragmentRoots = new GameObject[] { model.gameObject };
            }

            Piece piece = root.GetComponent<Piece>();
            if (piece != null)
            {
                piece.m_canBeRemoved = true;   // small enough to take apart with the hammer (ships can't)
                piece.m_name = "Windsurf Board";
                piece.m_description = "A board with a sail, for one. Faster than a raft, carries nothing. Stand on it and hold the wishbone.";
            }
            root.AddComponent<BoardView>();
            return root;
        }

        private static void Dump(Transform t, string pad)
        {
            List<string> parts = new List<string>();
            foreach (Component c in t.GetComponents<Component>())
            {
                if (c == null || c is Transform) continue;
                string s = c.GetType().Name;
                BoxCollider b = c as BoxCollider;
                if (b != null) s += "(" + (b.isTrigger ? "trigger " : "") + "c" + b.center.ToString("0.00") + " s" + b.size.ToString("0.00") + ")";
                parts.Add(s);
            }
            Plugin.Log.LogInfo("[raft] " + pad + t.name + " [" + LayerMask.LayerToName(t.gameObject.layer) + "] p" + t.localPosition.ToString("0.00") + " " + string.Join(", ", parts.ToArray()));
            foreach (Transform k in t) Dump(k, pad + "  ");
        }

        // ------------------------------------------------------------ riding without standing on it first

        // The helm only answers someone standing on the ship; a board is ridden from the water's edge or swimming.
        [HarmonyPatch(typeof(ShipControlls), "Interact"), HarmonyPrefix]
        private static bool Interact(ShipControlls __instance, Humanoid character, bool repeat, ref bool __result, Ship ___m_ship, ZNetView ___m_nview)
        {
            if (!IsBoard(___m_ship)) return true;
            __result = false;
            if (repeat || ___m_nview == null || !___m_nview.IsValid()) return false;
            Player p = character as Player;
            // close to the board itself (the raft's helm spot is somewhere else)
            if (p == null || Vector3.Distance(p.transform.position, ___m_ship.transform.position) > 4.5f || p.IsEncumbered()) return false;
            ___m_nview.InvokeRPC("RequestControl", p.GetPlayerID());
            Plugin.Debug("[ride] asked the board's owner to ride (" + Vector3.Distance(p.transform.position, ___m_ship.transform.position).ToString("0.0") + " m away)");
            __result = true;
            return false;
        }

        // Letting go of the board stops it (a ship keeps sailing at the speed it was left at; a board without a rider falls).
        [HarmonyPatch(typeof(Player), "StopDoodadControl"), HarmonyPrefix]
        private static void LetGo(Player __instance)
        {
            Ship board = __instance == Player.m_localPlayer ? __instance.GetControlledShip() : null;
            if (board == null || !IsBoard(board)) return;
            ZNetView nv = board.GetComponent<ZNetView>();
            if (nv != null && nv.IsValid()) { nv.InvokeRPC("Stop"); nv.InvokeRPC("Rudder", 0f); }
            Crest.Clear();
            Tricks.Reset(nv);
            TrickShow.Clear();
            Drift.Cancel(nv);
            Plugin.Debug("[ride] let go of the board");
        }

        // Jumping (or dodging) on the board doesn't throw you off it: the game lets go of a ship's helm on a jump.
        [HarmonyPatch(typeof(Player), "SetControls"), HarmonyPrefix]
        private static void KeepOnJump(Player __instance, ref bool jump, ref bool dodge)
        {
            if (!jump && !dodge) return;
            Ship s = __instance.GetControlledShip();
            if (s != null && IsBoard(s)) { jump = false; dodge = false; }
        }

        // No items or food while riding (the user, 2026-11-30): both hands are on the board.
        [HarmonyPatch(typeof(Humanoid), "UseItem"), HarmonyPrefix]
        private static bool NoItems(Humanoid __instance)
        {
            Player p = __instance as Player;
            if (p == null || p != Player.m_localPlayer) return true;
            Ship s = p.GetControlledShip();
            if (s == null || !IsBoard(s)) return true;
            if (MessageHud.instance != null) MessageHud.instance.ShowMessage(MessageHud.MessageType.Center, "Not while surfing");
            Plugin.Debug("[ride] item use blocked while surfing");
            return false;
        }

        // Riding the waves: on the water a board keeps a good speed for each stage even with poor wind
        // (it's a quick way to travel); good wind still adds the ship's own sail push on top.
        internal static readonly float[] WaveSpeed = { 0f, 0f, 5f, 7f, 9f };    // Stop, Back, Slow, Half, Full (m/s); Full is also the top speed (the user, 2026-11-29: 9, not 11; Half 7, further from Full)
        private const float WaveAccel = 3f;                                     // m/s each second, up to that speed
        private const float BackSpeed = 2.5f, BackAccel = 8f;                  // reverse: m/s, and how hard it pulls
        private const float Brake = 2.5f;                                      // Stop: m/s taken off each second
        private static float _nextSpeedLog;

        // The ship's water drag takes up to 1 m/s off each physics step and grows with speed squared: it held the board
        // near 7 m/s whatever we pushed. Below its wave speed the board has no forward drag (so it really gets there);
        // at or above it the normal drag is back (the wind alone can't run away with it).
        internal static float BaseDampForward = 0.003f, BaseDampSide = 0.01f;
        // how the rush points turn into speed: the full 200 points (8X) = +70% speed, Full 9 -> 15.3 m/s (the user, 2026-11-29)
        private const float RushToSpeed = 0.7f / 2f;
        private const float OverBrake = 4f;   // above the top speed (good wind, a landing kick) m/s taken off each second

        [HarmonyPatch(typeof(Ship), "CustomFixedUpdate"), HarmonyPrefix]
        private static void WaveDrag(Ship __instance, Rigidbody ___m_body, ZNetView ___m_nview)
        {
            if (___m_body == null || !IsBoard(__instance)) return;
            float target = WaveTarget(__instance);
            Vector3 fwd = __instance.transform.forward; fwd.y = 0f; fwd.Normalize();
            float v = Vector3.Dot(___m_body.linearVelocity, fwd);
            __instance.m_dampingForward = (target > 0f && v < target) || Drift.Bursting(__instance) ? 0f : BaseDampForward;   // a drift burst isn't eaten by the drag
            __instance.m_dampingSideway = BaseDampSide * Drift.SideGripFor(__instance);   // a drift slides sideways
        }

        // riding in another board's wake: +25% (BoardWake), checked a few times a second
        private static float _slipAt = -1f;
        private static bool _slip;
        private static Ship _slipShip;
        internal static float Slip(Ship ship)
        {
            if (ship != _slipShip || Time.time >= _slipAt)
            {
                bool was = _slip && ship == _slipShip;
                _slipShip = ship; _slipAt = Time.time + 0.2f;
                _slip = BoardWake.InSlip(ship);
                if (_slip != was) Plugin.Debug("[wake] " + (_slip ? "in a slipstream: +25%" : "out of the slipstream"));
            }
            return _slip ? 1f + BoardWake.SlipBoost : 1f;
        }

        internal static float WaveTarget(Ship ship)
        {
            int stage = (int)ship.GetSpeedSetting();
            if (stage < 2 || stage >= WaveSpeed.Length) return 0f;
            // the wind's angle cuts only the base speed; the wave rush comes on top whole (the user, 2026-11-30: upwind
            // the 8X rush seemed lost)
            return WaveSpeed[stage] * (Wind(ship) + Surf.BonusFor(ship) * RushToSpeed) * Slip(ship) * (1f + Drift.BoostFor(ship));
        }

        // The wind's angle (the user, 2026-11-30): a side wind is the fastest, a tailwind a bit slower, upwind slow.
        // Share of the wave speed by the angle between where the board points and where the wind blows to:
        // 0 deg (wind from behind) 80%, 60..110 deg (from the side) 100%, 180 deg (head on) 55% (was 40%: far too slow, the user, 2026-11-30).
        // Moder's power (the wind always from behind) counts as the ideal wind. The wind trails turn gold at 100% (BoardWind).
        private const float TailShare = 0.8f, HeadShare = 0.55f, SideFrom = 60f, SideTo = 110f;
        internal static float WindShare(Ship ship)
        {
            if (ship == null || EnvMan.instance == null) return 1f;
            if (ship.IsWindControllActive()) return 1f;
            Vector3 f = ship.transform.forward; f.y = 0f;
            Vector3 w = EnvMan.instance.GetWindDir(); w.y = 0f;
            if (f.sqrMagnitude < 0.0001f || w.sqrMagnitude < 0.0001f) return 1f;
            float a = Vector3.Angle(f, w);
            if (a < SideFrom) return Mathf.Lerp(TailShare, 1f, Mathf.SmoothStep(0f, 1f, a / SideFrom));
            if (a <= SideTo) return 1f;
            return Mathf.Lerp(1f, HeadShare, Mathf.SmoothStep(0f, 1f, (a - SideTo) / (180f - SideTo)));
        }

        // eased, so turning into or out of the wind doesn't jerk the speed; cached per board
        private static readonly System.Collections.Generic.Dictionary<Ship, Vector2> _wind = new System.Collections.Generic.Dictionary<Ship, Vector2>();   // x share, y when
        private static float _nextWindLog;
        internal static float Wind(Ship ship)
        {
            if (ship == null) return 1f;
            float t = Time.time;
            Vector2 st;
            if (!_wind.TryGetValue(ship, out st)) st = new Vector2(WindShare(ship), t);
            if (st.y == t && _wind.ContainsKey(ship)) return st.x;          // already moved this step
            float want = WindShare(ship);
            float now = Mathf.MoveTowards(st.x, want, 0.5f * Mathf.Max(0f, t - st.y));   // 50% per second at most
            _wind[ship] = new Vector2(now, t);
            if (Plugin.DetailedLog.Value && Time.time >= _nextWindLog && Player.m_localPlayer != null && Player.m_localPlayer.GetControlledShip() == ship)
            {
                _nextWindLog = Time.time + 2f;
                Plugin.Debug("[wind] angle share " + (want * 100f).ToString("0") + "% (eased " + (now * 100f).ToString("0") + "%)" + (ship.IsWindControllActive() ? ", Moder's wind" : ""));
            }
            return now;
        }

        [HarmonyPatch(typeof(Ship), "CustomFixedUpdate"), HarmonyPostfix]
        private static void RideWaves(Ship __instance, float fixedDeltaTime, Rigidbody ___m_body, ZNetView ___m_nview)
        {
            if (___m_body == null || ___m_nview == null || !___m_nview.IsValid() || !___m_nview.IsOwner() || !IsBoard(__instance)) return;
            Steady(__instance, ___m_body);
            CapYaw(__instance, ___m_body);
            if (Drift.Active(__instance) && !Drift.Steering(__instance))
            {
                // drifting without A/D: the board stops turning (it slid on in circles before)
                Vector3 av = ___m_body.angularVelocity;
                av.y = Mathf.MoveTowards(av.y, 0f, Drift.StopYaw * Mathf.Deg2Rad * fixedDeltaTime);
                ___m_body.angularVelocity = av;
            }
            Surf.Fly(__instance, ___m_body, fixedDeltaTime);
            Hold(__instance, ___m_body, fixedDeltaTime);
            int stage = (int)__instance.GetSpeedSetting();
            float water = Floating.GetLiquidLevel(__instance.transform.position, 1f, LiquidType.Water);
            Vector3 fwd = __instance.transform.forward; fwd.y = 0f; fwd.Normalize();
            float v = Vector3.Dot(___m_body.linearVelocity, fwd);
            // the user, 2026-11-29: reverse did nothing (the raft's back paddle is weak, stops while you steer, and a
            // ship stuck on the shore gets no push at all), and the board crept forward with no command
            if (stage == 0 || stage == 1)
            {
                if (__instance.transform.position.y > water + 1.5f || Surf.InAir) return;   // high and dry, or in a jump
                if (stage == 1)
                {
                    // reverse: back off at a walking pace, also off a beach (strong enough to slide it off the sand)
                    if (v > -BackSpeed) ___m_body.AddForce(fwd * Mathf.Max(-BackSpeed - v, -BackAccel * fixedDeltaTime), ForceMode.VelocityChange);
                }
                else
                {
                    // stop: brake to a standstill (letting go sets Stop too)
                    Vector3 hv = ___m_body.linearVelocity; hv.y = 0f;
                    float sp = hv.magnitude;
                    if (sp > 0.01f) ___m_body.AddForce(-hv / sp * Mathf.Min(sp, Brake * fixedDeltaTime), ForceMode.VelocityChange);
                }
                return;
            }
            if (stage >= WaveSpeed.Length) return;
            // only afloat: the water is around the board's bottom
            if (__instance.transform.position.y > water + 1f) return;
            float target = WaveTarget(__instance);   // with a landed jump's wave rush
            if (Plugin.DetailedLog.Value && Time.time >= _nextSpeedLog && Surf.BonusFor(__instance) >= 0f && Player.m_localPlayer != null && Player.m_localPlayer.GetControlledShip() == __instance)
            {
                _nextSpeedLog = Time.time + 2f;
                Vector3 hv = ___m_body.linearVelocity; hv.y = 0f;
                Plugin.Debug("[speed] " + hv.magnitude.ToString("0.0") + " m/s (forward " + Vector3.Dot(___m_body.linearVelocity, __instance.transform.forward).ToString("0.0")
                    + "), wave target " + target.ToString("0.0") + ", stage " + stage + ", bonus +" + (Surf.BonusFor(__instance) * 100f).ToString("0") + "%, wind " + (EnvMan.instance != null ? EnvMan.instance.GetWindIntensity().ToString("0.00") : "?"));
            }
            // the top speed: Full's wave speed with the rush, whatever the wind
            float top = WaveSpeed[WaveSpeed.Length - 1] * (Wind(__instance) + Surf.BonusFor(__instance) * RushToSpeed) * Slip(__instance) * (1f + Drift.BoostFor(__instance));
            Vector3 flat = ___m_body.linearVelocity; flat.y = 0f;
            float fs = flat.magnitude;
            if (fs > top && !Surf.InAir && !Drift.Bursting(__instance))
            {
                ___m_body.AddForce(-flat / fs * Mathf.Min(fs - top, OverBrake * fixedDeltaTime), ForceMode.VelocityChange);
                return;
            }
            if (v >= target) return;
            // the bigger the rush, the harder it pulls (3 m/s each second, up to 9 at +200%)
            float accel = WaveAccel * (1f + Surf.BonusFor(__instance) + 3f * Drift.BoostFor(__instance));   // a drift burst pulls hard
            float dv = Mathf.Min(target - v, accel * fixedDeltaTime);
            ___m_body.AddForce(fwd * dv, ForceMode.VelocityChange);
        }

        // Riding height (the user, 2026-12-01: sometimes it floated high, sometimes it sank). Out of a jump, a spring keeps
        // the board's origin at its usual height over the water under it (waves included), and calms its bobbing up and
        // down against the water. The usual height is learned slowly from the board itself, kept within HoldMin..HoldMax.
        private const float HoldSpring = 25f, HoldCalm = 7f, HoldMaxAcc = 30f, HoldMin = -0.25f, HoldMax = 0.35f, HoldLearn = 0.2f;
        private static readonly Dictionary<Ship, float> _usual = new Dictionary<Ship, float>();
        private static float _nextHoldLog;

        private static void Hold(Ship ship, Rigidbody body, float dt)
        {
            if (Surf.InAir) return;
            Vector3 at = ship.transform.position;
            float water = Floating.GetLiquidLevel(at, 1f, LiquidType.Water);
            float height = at.y - water;
            if (height > 1.5f || height < -1.5f) return;   // off a wave's top, or beached
            float usual;
            if (!_usual.TryGetValue(ship, out usual)) usual = Mathf.Clamp(height, HoldMin, HoldMax);
            usual = Mathf.Clamp(Mathf.MoveTowards(usual, height, HoldLearn * dt), HoldMin, HoldMax);
            _usual[ship] = usual;
            // how fast the water under the board rises or falls (a wave going by)
            float waterAhead = Floating.GetLiquidLevel(at + body.linearVelocity * 0.1f, 1f, LiquidType.Water);
            float waterVy = (waterAhead - water) / 0.1f;
            float acc = (usual - height) * HoldSpring - (body.linearVelocity.y - waterVy) * HoldCalm;
            acc = Mathf.Clamp(acc, -HoldMaxAcc, HoldMaxAcc);
            body.AddForce(Vector3.up * acc, ForceMode.Acceleration);
            if (Plugin.DetailedLog.Value && Time.time >= _nextHoldLog && Player.m_localPlayer != null && Player.m_localPlayer.GetControlledShip() == ship)
            {
                _nextHoldLog = Time.time + 2f;
                Plugin.Debug("[float] height " + height.ToString("0.00") + " m over the water, usual " + usual.ToString("0.00") + ", push " + acc.ToString("0.0"));
            }
        }

        // A narrow board rolls a lot on the waves: a hand that keeps it from tipping over sideways (pitch stays free on
        // the water so it rides the waves; in the air it is levelled a little too, so it lands flat).
        private const float RollHold = 12f, RollCalm = 4f, AirLevel = 3f;

        private static void Steady(Ship ship, Rigidbody body)
        {
            Transform t = ship.transform;
            Vector3 fix = Vector3.Cross(t.up, Vector3.up);           // turning this way brings the board upright
            Vector3 fwd = t.forward;
            Vector3 roll = fwd * Vector3.Dot(fix, fwd);
            Vector3 spin = fwd * Vector3.Dot(body.angularVelocity, fwd);
            Vector3 acc = roll * RollHold - spin * RollCalm;
            if (Surf.InAir) acc += (fix - roll) * AirLevel;
            body.AddTorque(acc, ForceMode.Acceleration);
        }

        // Steering a board is direct: hold A/D and it turns that way, let go and it goes straight
        // (the ship's rudder builds up slowly and stays where it was left). Speed stages (W/S) stay as on a ship.
        // The user, 2026-11-30: the turn was far too strong; now the rudder leans over in RudderEase seconds instead
        // of at once (and back to straight as fast), the steer force is the raft's own, and the turn rate is capped.
        private const float RudderEase = 0.45f;   // seconds from straight to full lock
        private const float SendEvery = 0.1f;     // how often a leaning rudder is sent to the board's owner
        private const float MaxYaw = 45f;          // degrees per second at most, however fast the board goes (was 70: still too fast, the user, 2026-12-01)

        // In the air W/S/A/D are the tricks (Tricks): they don't change the sail or steer then.
        [HarmonyPatch(typeof(Ship), "ApplyControlls"), HarmonyPrefix]
        private static void AirKeys(Ship __instance, ref Vector3 dir)
        {
            if (!IsBoard(__instance) || Player.m_localPlayer == null || Player.m_localPlayer.GetControlledShip() != __instance) return;
            if (Surf.InAir) { dir = Vector3.zero; _gearLock = true; return; }
            // The user, 2026-12-01: W/S held from a flip changed the sail stage on landing (3 down to 1 or 2). The stage
            // can't change for GearCalm seconds after landing nor while charging a jump, and a W/S still held from then
            // must be let go before it counts again.
            bool calm = Time.time - Surf.LandAt < GearCalm || Surf.Charging;
            if (calm) _gearLock = true;
            else if (_gearLock && Mathf.Abs(dir.z) < 0.5f) _gearLock = false;
            if (_gearLock) dir.z = 0f;
        }
        private const float GearCalm = 0.5f;
        private static bool _gearLock;

        [HarmonyPatch(typeof(Ship), "ApplyControlls"), HarmonyPostfix]
        private static void DirectSteer(Ship __instance, Vector3 dir, ref float ___m_rudderValue, ref float ___m_sendRudderTime, ZNetView ___m_nview)
        {
            if (!IsBoard(__instance)) return;
            float want = Drift.Steer(__instance, Mathf.Clamp(dir.x, -1f, 1f));
            if (Mathf.Approximately(want, ___m_rudderValue)) return;
            // drifting, letting go of A/D straightens the rudder at once (the user, 2026-12-01)
            ___m_rudderValue = Drift.Active(__instance) && want == 0f ? 0f : Mathf.MoveTowards(___m_rudderValue, want, Time.deltaTime / RudderEase);
            bool there = Mathf.Approximately(want, ___m_rudderValue);
            // tell the board's owner, a few times a second while the rudder leans, and at once when it gets there
            if (___m_nview != null && ___m_nview.IsValid() && (there || Time.time - ___m_sendRudderTime >= SendEvery))
            {
                ___m_sendRudderTime = Time.time;
                ___m_nview.InvokeRPC("Rudder", ___m_rudderValue);
            }
        }

        private static void CapYaw(Ship ship, Rigidbody body)
        {
            Vector3 av = body.angularVelocity;
            float max = (Drift.Active(ship) ? Drift.MaxYaw : MaxYaw) * Mathf.Deg2Rad;
            if (Mathf.Abs(av.y) <= max) return;
            av.y = Mathf.Sign(av.y) * max;
            body.angularVelocity = av;
        }

        // ... and keeps whoever rides it, even before the ship's own trigger has seen them come aboard
        [HarmonyPatch(typeof(Ship), "IsPlayerInBoat", new System.Type[] { typeof(long) }), HarmonyPostfix]
        private static void InBoatId(Ship __instance, long playerID, ref bool __result)
        {
            if (__result || !IsBoard(__instance)) return;
            Player p = Player.GetPlayer(playerID);
            if (p != null && Vector3.Distance(p.transform.position, __instance.transform.position) < 6f) __result = true;
        }

        [HarmonyPatch(typeof(Ship), "IsPlayerInBoat", new System.Type[] { typeof(Player) }), HarmonyPostfix]
        private static void InBoatPlayer(Ship __instance, Player player, ref bool __result)
        {
            if (__result || player == null || !IsBoard(__instance)) return;
            if (Vector3.Distance(player.transform.position, __instance.transform.position) < 6f) __result = true;
        }
    }
}
