using UnityEngine;

namespace Wavekeeper
{
    // What you point at to ride the board (on the wishbone): the game only offers E on a part that is itself
    // hoverable, so this passes E on to the board's helm.
    internal class BoardUse : MonoBehaviour, Hoverable, Interactable
    {
        // found on the placed board itself (a plain field set on the prefab is not copied to the placed copies)
        private ShipControlls Helm;

        private void Awake()
        {
            Ship ship = GetComponentInParent<Ship>();
            Helm = ship != null ? ship.m_shipControlls : null;
            if (Helm == null) Helm = transform.root.GetComponentInChildren<ShipControlls>(true);
        }
        private float _lastLog;

        public string GetHoverText()
        {
            if (Plugin.DetailedLog.Value && Time.time - _lastLog > 2f) { _lastLog = Time.time; Plugin.Debug("[use] pointing at the wishbone"); }
            return Localization.instance.Localize("[<color=yellow><b>$KEY_Use</b></color>] Let's surf!");
        }
        public string GetHoverName() { return "Windsurf Board"; }
        public float GetHoverOffset() { return 0f; }
        public bool UseItem(Humanoid user, ItemDrop.ItemData item) { return false; }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            bool ok = Helm != null && Helm.Interact(user, hold, alt);
            Plugin.Debug("[use] E on the wishbone (hold " + hold + "): " + (ok ? "asked to ride" : "refused"));
            return ok;
        }
    }
}
