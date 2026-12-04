// PlaytestKeys: shortcuts for trying out a boss, activity or sea event without
// sailing a whole run. Only in the Unity editor and in development builds; a
// release build ignores them. Start a run, then:
//
//   F1 / F2 / F3   that zone's boss: jumps to Lantern Bay / Glow Reef /
//                  Sunset Channel, a few seconds before the zone's end
//   Shift+F1-F3    the same for Orca Strait / Storm Reach / Aurora Deep
//   F4             the zone's next sea event (alternates between its two)
//   F5             the next activity's beacon ahead (cycles through the four)
//   F6             skip to a few seconds before this zone's end
//   F7             refill the light
//   F8             show this list on screen

using UnityEngine;
using UnityEngine.InputSystem;

namespace StarlitTides
{
    public class PlaytestKeys : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            if (FindAnyObjectByType<PlaytestKeys>() != null) return;
            GameObject go = new GameObject("Playtest Keys");
            DontDestroyOnLoad(go);
            go.AddComponent<PlaytestKeys>();
        }

        int nextEvent, nextActivity;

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
                SeaEventDirector.Instance.DebugStart(voyage.Current.name, nextEvent++ % 2);
            }
            else if (kb.f5Key.wasPressedThisFrame && ActivityDirector.Instance != null)
            {
                ActivityDirector.Instance.DebugOffer(nextActivity++ % 4);
            }
            else if (kb.f6Key.wasPressedThisFrame)
            {
                voyage.DebugSkipToEnd(5f);
                Say("Skipped to the end of " + voyage.Current.name);
            }
            else if (kb.f7Key.wasPressedThisFrame && game.lightMeter != null)
            {
                game.lightMeter.Add(1f);
                Say("Light refilled");
            }
            else if (kb.f8Key.wasPressedThisFrame)
            {
                Say("F1-F3 boss (Shift: zones 4-6)  F4 sea event  F5 activity  F6 zone end  F7 light");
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
