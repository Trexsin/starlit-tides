// PlaytestKeys: shortcuts for trying out a boss, activity or sea event without
// sailing a whole run. Only in the Unity editor and in development builds: this file
// isn't compiled into a release build at all. A run that used one (F8 and F11 apart)
// sets no records and can't be posted (RunGuard). Start a run, then:
//
//   F1 / F2 / F3   that zone's boss: jumps to Lantern Bay / Glow Reef /
//                  Sunset Channel, a few seconds before the zone's end
//   Shift+F1-F3    the same for Orca Strait / Storm Reach / Aurora Deep
//   F4             the zone's next sea event (its own, then the seven roaming ones)
//   F5             the next activity's beacon ahead (cycles through the four)
//   F6             skip to a few seconds before this zone's end
//   F7             refill the light
//   F8             show this list on screen
//   F9             jump to Kraken Hollow (the seventh zone); Shift+F9 the Kraken boss
//   F10            the next octopus encounter now (Ringlets, Deep Reacher,
//                  Inkjets, Mimics, Dumbos, in turn); Shift+F10 the newcomers (moon terns,
//                  moon wells, flying fish, frozen ship, oarfish, glass squid, smokers)
//   F11            wear the next boat skin or form, Shift+F11 the previous one (owned or
//                  not, the look only; nothing is saved, the next run starts in the equipped skin)
//
// To try the Shipyard itself with every skin owned, use the editor menu
// Starlit Tides > Tools > Boat Skins (Own All / Reset Ownership), and to sail with a form's
// ability, Boat Skins > Every Skin at Form II / Form III before the run.

#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.InputSystem;

namespace StarlitTides
{
    public class PlaytestKeys : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<PlaytestKeys>() != null) return;
            GameObject go = new GameObject("Playtest Keys");
            DontDestroyOnLoad(go);
            go.AddComponent<PlaytestKeys>();
        }

        int nextEvent, nextActivity, nextOctopus, nextNewcomer, wornSkin = -1;

        void Update()
        {
            Keyboard kb = Keyboard.current;
            GameManager game = GameManager.Instance;
            VoyageDirector voyage = VoyageDirector.Instance;
            if (kb == null || game == null || voyage == null || !game.IsPlaying) return;

            int deep = kb.shiftKey.isPressed ? 3 : 0;
            if (kb.f1Key.wasPressedThisFrame) Boss(voyage, deep);
            else if (kb.f2Key.wasPressedThisFrame) Boss(voyage, deep + 1);
            else if (kb.f3Key.wasPressedThisFrame) Boss(voyage, deep + 2);
            else if (kb.f4Key.wasPressedThisFrame && SeaEventDirector.Instance != null)
            {
                RunGuard.MarkPractice();
                SeaEventDirector.Instance.DebugStart(voyage.Current.name, nextEvent++);
            }
            else if (kb.f5Key.wasPressedThisFrame && ActivityDirector.Instance != null)
            {
                RunGuard.MarkPractice();
                ActivityDirector.Instance.DebugOffer(nextActivity++ % 4);
            }
            else if (kb.f6Key.wasPressedThisFrame)
            {
                voyage.DebugSkipToEnd(5f);
                Say("Skipped to the end of " + voyage.Current.name);
            }
            else if (kb.f7Key.wasPressedThisFrame && game.lightMeter != null)
            {
                RunGuard.MarkPractice();
                game.lightMeter.Add(1f);
                Say("Light refilled");
            }
            else if (kb.f8Key.wasPressedThisFrame)
            {
                Say("F1-F3 boss (Shift: zones 4-6)  F4 sea event  F5 activity  F6 zone end  F7 light  F9 Kraken Hollow (Shift: Kraken)  F10 octopus (Shift: newcomers)  F11 boat skin (Shift: back)");
            }
            else if (kb.f10Key.wasPressedThisFrame && EncounterDirector.Instance != null)
            {
                EncounterKind kind = kb.shiftKey.isPressed ? EncounterKind.MoonTerns + nextNewcomer++ % 7 : EncounterKind.Ringlets + nextOctopus++ % 5;
                RunGuard.MarkPractice();
                EncounterDirector.Instance.DebugStart(kind);
                Say(kind.ToString());
            }
            else if (kb.f11Key.wasPressedThisFrame)
            {
                var looks = new System.Collections.Generic.List<(BoatSkin skin, int form)>();
                foreach (BoatSkin s in BoatSkins.All)
                    for (int f = 1; f <= (SkinForms.Of(s) != null ? SkinForms.Highest : 1); f++) looks.Add((s, f));
                int n = looks.Count;
                if (wornSkin < 0) wornSkin = looks.IndexOf((BoatSkins.Equipped, SkinForms.Look(BoatSkins.Equipped)));
                wornSkin = ((wornSkin + (kb.shiftKey.isPressed ? -1 : 1)) % n + n) % n;
                BoatSkin skin = looks[wornSkin].skin;
                BoatSkins.Wear(skin, looks[wornSkin].form);
                Say((wornSkin + 1) + "/" + n + "  " + skin.name + (looks[wornSkin].form > 1 ? ", form " + looks[wornSkin].form : "") + "  (" + Rarities.Name(skin.rarity) + ")");
            }
            else if (kb.f9Key.wasPressedThisFrame)
            {
                int kraken = System.Array.FindIndex(voyage.zones, z => z.name == "Kraken Hollow");
                if (kraken >= 0 && kb.shiftKey.isPressed) { Boss(voyage, kraken); }
                else if (kraken >= 0)
                {
                    if (BossDirector.Instance != null) BossDirector.Instance.DebugArm();
                    voyage.DebugJumpToZone(kraken);
                    Say("Jumped to " + voyage.Current.name);
                }
            }
        }

        static void Boss(VoyageDirector voyage, int zone)
        {
            if (BossDirector.Instance != null) BossDirector.Instance.DebugArm();
            if (voyage.ZoneIndex != zone || voyage.Stage != zone) voyage.DebugJumpToZone(zone);
            voyage.DebugSkipToEnd(4f);
            Say("Boss ahead in " + voyage.Current.name);
        }

        static void Say(string text)
        {
            if (HudView.Instance != null) HudView.Instance.Popup("<color=#9FB4D0>PLAYTEST</color>  " + text);
        }
    }
}
#endif
