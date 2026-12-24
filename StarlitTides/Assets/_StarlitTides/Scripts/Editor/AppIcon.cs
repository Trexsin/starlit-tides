// AppIcon: puts the app icon into the player settings, every size of it.
//   Starlit Tides > Set App Icon
// The pictures in Assets/_StarlitTides/AppIcon are painted by tools/app_icon/bake.py. Each size has its
// own picture (small ones have a thicker line), so nothing is scaled down by Unity where it can be helped.

#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace StarlitTides.EditorTools
{
    public static class AppIcon
    {
        const string Folder = "Assets/_StarlitTides/AppIcon";

        [MenuItem("Starlit Tides/Set App Icon", priority = 60)]
        public static void Apply()
        {
            AssetDatabase.Refresh();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder })) Import(AssetDatabase.GUIDToAssetPath(guid));

            // macOS and Windows share the desktop icon.
            int[] sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application);
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, sizes.Select(s => Nearest("desktop_", s)).ToArray(), IconKind.Application);

            Platform(NamedBuildTarget.iOS, icon => new[] { Nearest("ios_", icon.width) });
            Platform(NamedBuildTarget.Android, icon => icon.maxLayerCount > 1
                ? new[] { Nearest("android_back_", icon.width), Nearest("android_front_", icon.width) }
                : new[] { Load("android_legacy") });

            AssetDatabase.SaveAssets();
            Debug.Log("[Starlit Tides] App icon set.");
        }

        static void Platform(NamedBuildTarget target, System.Func<PlatformIcon, Texture2D[]> pick)
        {
            foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(target))
            {
                PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(target, kind);
                foreach (PlatformIcon icon in icons) icon.SetTextures(pick(icon));
                PlayerSettings.SetPlatformIcons(target, kind, icons);
                Debug.Log("[Starlit Tides] " + target.TargetName + " icons, " + kind + ": " + string.Join(", ", icons.Select(i => i.width + "px " + string.Join("+", i.GetTextures().Select(t => t != null ? t.name : "none")))));
            }
        }

        // Icons need their exact pixels: no compression, no power-of-two scaling, no mipmaps.
        static void Import(string path)
        {
            TextureImporter t = (TextureImporter)AssetImporter.GetAtPath(path);
            t.textureType = TextureImporterType.Default;
            t.npotScale = TextureImporterNPOTScale.None;
            t.mipmapEnabled = false;
            t.alphaIsTransparency = true;
            t.wrapMode = TextureWrapMode.Clamp;
            t.maxTextureSize = 1024;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.SaveAndReimport();
        }

        static Texture2D Load(string name)
        {
            Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/" + name + ".png");
            if (t == null) Debug.LogError("[Starlit Tides] App icon picture missing: " + name + ". Run tools/app_icon/bake.py.");
            return t;
        }

        // The picture painted at this size, or else the next larger one.
        static Texture2D Nearest(string prefix, int size)
        {
            int best = AssetDatabase.FindAssets("t:Texture2D", new[] { Folder })
                .Select(g => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)))
                .Where(n => n.StartsWith(prefix)).Select(n => int.Parse(n.Substring(prefix.Length)))
                .OrderBy(s => s >= size ? s - size : 100000 - s).First();
            return Load(prefix + best);
        }
    }
}
#endif
