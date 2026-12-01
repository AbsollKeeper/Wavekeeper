using System.Collections.Generic;
using UnityEngine;

namespace Wavekeeper
{
    // The shaking cape (the user, 2026-11-30), found with a frame-by-frame log and a video:
    //  - the player's root wobbled about 2 cm every frame against the board (the player's body is smoothed between
    //    physics steps on its own beat, the board on another): while riding the body is not smoothed and the root is put
    //    on the board's rider spot every frame, in Update, before the camera and the cloth look at it;
    //  - the cape switched between two shapes from frame to frame: the player's animator runs on the physics clock, so
    //    on physics frames the cloth saw the game's own pose and on the others our riding pose (BoardView, LateUpdate).
    //    While riding the animator runs every frame instead, so our pose always comes last.
    // Back to normal on getting off.
    internal static class RiderRoot
    {
        private class Was { public RigidbodyInterpolation Smooth; public Animator Anim; public AnimatorUpdateMode Mode; }
        private static readonly Dictionary<Player, Was> On = new Dictionary<Player, Was>();
        private static readonly List<Player> Gone = new List<Player>();

        internal static void Follow(List<Player> riders, Transform spot)
        {
            foreach (Player p in riders)
            {
                if (!On.ContainsKey(p))
                {
                    Rigidbody rb = p.GetComponent<Rigidbody>();
                    Animator an = p.GetComponentInChildren<Animator>();
                    Was w = new Was { Smooth = rb != null ? rb.interpolation : RigidbodyInterpolation.None, Anim = an, Mode = an != null ? an.updateMode : AnimatorUpdateMode.Normal };
                    On[p] = w;
                    if (rb != null) rb.interpolation = RigidbodyInterpolation.None;
                    if (an != null) an.updateMode = AnimatorUpdateMode.Normal;
                    Plugin.Debug("[ride] " + p.GetPlayerName() + " held on the board every frame (body smoothing " + w.Smooth + " -> off, animator " + w.Mode + " -> every frame)");
                }
                p.transform.SetPositionAndRotation(spot.position, spot.rotation);
            }
            Gone.Clear();
            foreach (KeyValuePair<Player, Was> kv in On)
            {
                Player p = kv.Key;
                if (p != null && riders.Contains(p)) continue;
                if (p != null && p.IsAttached() && p.GetAttachPoint() != null && p.GetAttachPoint() != spot) continue;   // on another board
                Gone.Add(p);
            }
            foreach (Player p in Gone)
            {
                Was w = On[p];
                if (p != null)
                {
                    Rigidbody rb = p.GetComponent<Rigidbody>();
                    if (rb != null) rb.interpolation = w.Smooth;
                    if (w.Anim != null) w.Anim.updateMode = w.Mode;
                    Plugin.Debug("[ride] " + p.GetPlayerName() + " off the board: body smoothing and animator back");
                }
                On.Remove(p);
            }
        }
    }
}
