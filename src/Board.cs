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
        internal static Vector3 HullCentre;
        private const float SailForce = 2.2f, Steer = 1.6f, RudderSpeed = 1.6f, ForwardDamping = 0.6f;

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
                Plugin.Debug("[board] rider spot " + Data.Stand + " facing " + Data.Yaw);
            }
            else Plugin.Log.LogWarning("[board] the raft has no helm: nobody can ride the board.");

            // sails faster than the raft
            ship.m_sailForceFactor *= SailForce;
            ship.m_stearForce *= Steer;
            ship.m_rudderSpeed *= RudderSpeed;
            ship.m_dampingForward *= ForwardDamping;
            BaseDampForward = ship.m_dampingForward;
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

        // Riding the waves: on the water a board keeps a good speed for each stage even with poor wind
        // (it's a quick way to travel); good wind still adds the ship's own sail push on top.
        internal static readonly float[] WaveSpeed = { 0f, 0f, 5f, 8f, 11f };   // Stop, Back, Slow, Half, Full (m/s)
        private const float WaveAccel = 3f;                                     // m/s each second, up to that speed
        private static float _nextSpeedLog;

        // The ship's water drag takes up to 1 m/s off each physics step and grows with speed squared: it held the board
        // near 7 m/s whatever we pushed. Below its wave speed the board has no forward drag (so it really gets there);
        // at or above it the normal drag is back (the wind alone can't run away with it).
        internal static float BaseDampForward = 0.003f;
        // how the rush % turns into speed: the full +200% takes Full from 11 to 15 m/s (the Longship tops out near 9.5)
        private const float RushToSpeed = (15f / 11f - 1f) / 2f;

        [HarmonyPatch(typeof(Ship), "CustomFixedUpdate"), HarmonyPrefix]
        private static void WaveDrag(Ship __instance, Rigidbody ___m_body, ZNetView ___m_nview)
        {
            if (___m_body == null || !IsBoard(__instance)) return;
            float target = WaveTarget(__instance);
            Vector3 fwd = __instance.transform.forward; fwd.y = 0f; fwd.Normalize();
            float v = Vector3.Dot(___m_body.linearVelocity, fwd);
            __instance.m_dampingForward = target > 0f && v < target ? 0f : BaseDampForward;
        }

        internal static float WaveTarget(Ship ship)
        {
            int stage = (int)ship.GetSpeedSetting();
            if (stage < 2 || stage >= WaveSpeed.Length) return 0f;
            return WaveSpeed[stage] * (1f + Surf.BonusFor(ship) * RushToSpeed);
        }

        [HarmonyPatch(typeof(Ship), "CustomFixedUpdate"), HarmonyPostfix]
        private static void RideWaves(Ship __instance, float fixedDeltaTime, Rigidbody ___m_body, ZNetView ___m_nview)
        {
            if (___m_body == null || ___m_nview == null || !___m_nview.IsValid() || !___m_nview.IsOwner() || !IsBoard(__instance)) return;
            Steady(__instance, ___m_body);
            Surf.Fly(__instance, ___m_body, fixedDeltaTime);
            int stage = (int)__instance.GetSpeedSetting();
            if (stage < 2 || stage >= WaveSpeed.Length) return;   // letting go sets Stop, so a stage means someone rides
            // only afloat: the water is around the board's bottom
            float water = Floating.GetLiquidLevel(__instance.transform.position, 1f, LiquidType.Water);
            if (__instance.transform.position.y > water + 1f) return;
            Vector3 fwd = __instance.transform.forward; fwd.y = 0f; fwd.Normalize();
            float v = Vector3.Dot(___m_body.linearVelocity, fwd);
            float target = WaveTarget(__instance);   // with a landed jump's wave rush
            if (Plugin.DetailedLog.Value && Time.time >= _nextSpeedLog && Surf.BonusFor(__instance) >= 0f && Player.m_localPlayer != null && Player.m_localPlayer.GetControlledShip() == __instance)
            {
                _nextSpeedLog = Time.time + 2f;
                Vector3 hv = ___m_body.linearVelocity; hv.y = 0f;
                Plugin.Debug("[speed] " + hv.magnitude.ToString("0.0") + " m/s (forward " + Vector3.Dot(___m_body.linearVelocity, __instance.transform.forward).ToString("0.0")
                    + "), wave target " + target.ToString("0.0") + ", stage " + stage + ", bonus +" + (Surf.BonusFor(__instance) * 100f).ToString("0") + "%, wind " + (EnvMan.instance != null ? EnvMan.instance.GetWindIntensity().ToString("0.00") : "?"));
            }
            if (v >= target) return;
            // the bigger the rush, the harder it pulls (3 m/s each second, up to 9 at +200%)
            float accel = WaveAccel * (1f + Surf.BonusFor(__instance));
            float dv = Mathf.Min(target - v, accel * fixedDeltaTime);
            ___m_body.AddForce(fwd * dv, ForceMode.VelocityChange);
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
        [HarmonyPatch(typeof(Ship), "ApplyControlls"), HarmonyPostfix]
        private static void DirectSteer(Ship __instance, Vector3 dir, ref float ___m_rudderValue, ref float ___m_sendRudderTime, ZNetView ___m_nview)
        {
            if (!IsBoard(__instance)) return;
            float want = Mathf.Clamp(dir.x, -1f, 1f);
            if (Mathf.Approximately(want, ___m_rudderValue)) return;
            ___m_rudderValue = want;
            // tell the board's owner right away, so the turn starts and stops with the key
            if (___m_nview != null && ___m_nview.IsValid())
            {
                ___m_sendRudderTime = Time.time;
                ___m_nview.InvokeRPC("Rudder", want);
            }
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
