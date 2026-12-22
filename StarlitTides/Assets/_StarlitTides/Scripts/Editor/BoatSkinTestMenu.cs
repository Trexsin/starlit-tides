// Editor menu for testing the boat skins in the Shipyard: own every skin (the Kraken-locked
// Wanderer included) or reset to only the free Wayfarer. Works in and out of play mode; the
// harbour and the boat update straight away. In a run, F11 / Shift+F11 cycle the worn skin.

using UnityEditor;

namespace StarlitTides.EditorTools
{
    public static class BoatSkinTestMenu
    {
        [MenuItem("Starlit Tides/Tools/Boat Skins/Own All Skins", priority = 80)]
        static void OwnAll() { BoatSkins.DebugSetAllOwned(true); UnityEngine.Debug.Log("[BoatSkins] every skin owned"); }

        [MenuItem("Starlit Tides/Tools/Boat Skins/Reset Ownership", priority = 81)]
        static void Reset() { BoatSkins.DebugSetAllOwned(false); UnityEngine.Debug.Log("[BoatSkins] back to the Wayfarer only"); }
    }
}
