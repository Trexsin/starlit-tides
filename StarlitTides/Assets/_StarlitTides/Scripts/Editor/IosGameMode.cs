// IosGameMode: tells iOS this app is a game, in the Info.plist of every iOS build.
//
// iOS 18 and newer then run it in Game Mode: other apps' background work is held back while it plays,
// which leaves more of the phone's power and heat budget to the game.

#if UNITY_EDITOR && UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace StarlitTides.EditorTools
{
    public static class IosGameMode
    {
        [PostProcessBuild(100)]
        static void AddKeys(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string file = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(file);
            plist.root.SetString("LSApplicationCategoryType", "public.app-category.games");
            plist.root.SetBoolean("GCSupportsGameMode", true);   // iOS 18
            plist.root.SetBoolean("LSSupportsGameMode", true);   // iOS 26 and newer
            plist.WriteToFile(file);
        }
    }
}
#endif
