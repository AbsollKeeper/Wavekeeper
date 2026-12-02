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
        public const string VERSION = "0.3.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> DetailedLog;
        internal static ConfigEntry<KeyboardShortcut> RecordsKey;
        internal static ConfigEntry<float> RecordsScale;

        private void Awake()
        {
            Log = Logger;
            RecordsKey = Config.Bind("2 - Records", "Key", new KeyboardShortcut(KeyCode.I), "Opens Wave Records, the trick leaderboard. When another of our mods (Recipe Book, Tidekeeper) uses the same key, the key opens a wheel to pick one.");
            RecordsScale = Config.Bind("2 - Records", "Scale", 1f, new ConfigDescription("Size of the Wave Records window.", new AcceptableValueRange<float>(0.6f, 2f)));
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
            Records.Update();
            KeepWheel.Update();
        }

        private void OnGUI()
        {
            Surf.DrawBar();
            TrickShow.Draw();
            Records.Draw();
            KeepWheel.Draw();
            BoardCamera.DrawTune();
        }

        internal static void Debug(string s) { if (DetailedLog.Value) Log.LogInfo(s); }
    }
}
