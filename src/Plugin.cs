using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Wavekeeper
{
    // Wavekeeper: a windsurf board for Valheim. Plan agreed with the user in PLANO.md (2026-11-29).
    [BepInPlugin(GUID, NAME, VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        public const string GUID = "felih.Wavekeeper";
        public const string NAME = "Wavekeeper";
        public const string VERSION = "0.2.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> DetailedLog;

        private void Awake()
        {
            Log = Logger;
            DetailedLog = Config.Bind("9 - Debug", "DetailedLog", false, "Writes board details to the BepInEx log. With it on, F8 in a world saves the game's model parts for the board editor.");
            Data.Load(System.IO.Path.GetDirectoryName(Info.Location));
            Harmony h = new Harmony(GUID);
            h.PatchAll(typeof(Plugin).Assembly);
            int n = 0;
            foreach (var m in h.GetPatchedMethods()) n++;
            Log.LogInfo(NAME + " " + VERSION + " loaded (" + n + " patched methods)");
        }

        private void Update()
        {
            Exporter.Update();
            BoardCamera.Tune();
        }

        private void OnGUI()
        {
            Surf.DrawBar();
            BoardCamera.DrawTune();
        }

        internal static void Debug(string s) { if (DetailedLog.Value) Log.LogInfo(s); }
    }
}
