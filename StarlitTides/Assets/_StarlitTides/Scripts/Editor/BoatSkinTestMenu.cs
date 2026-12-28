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

        // Voyages set no records while forms given here are in use. Form I puts everything back to zero.
        [MenuItem("Starlit Tides/Tools/Boat Skins/Every Skin at Form I", priority = 90)]
        static void Form1() { Forms(1); }
        [MenuItem("Starlit Tides/Tools/Boat Skins/Every Skin at Form II", priority = 91)]
        static void Form2() { Forms(2); }
        [MenuItem("Starlit Tides/Tools/Boat Skins/Every Skin at Form III", priority = 92)]
        static void Form3() { Forms(3); }

        static void Forms(int form)
        {
            foreach (BoatSkin s in BoatSkins.All) SkinForms.DebugSetForm(s, form);
            UnityEngine.Debug.Log("[BoatSkins] every skin that grows is at form " + form);
        }
    }
}
