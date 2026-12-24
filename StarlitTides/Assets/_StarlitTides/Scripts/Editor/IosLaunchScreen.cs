// IosLaunchScreen: the still picture iOS shows for a second or two while the game starts, before
// LoadingScreen can draw. iOS allows only a picture fixed at build time here, nothing that moves.
//
// It is the opening moment of the Moonrise loading screen. When Moonrise is the one picked, the picture
// simply comes alive; any other loading screen fades in over it. It has no words, because the name sits
// in a different place on each loading screen.
//
// Starlit Tides > Build > Repaint iOS Launch Picture makes the two pictures in Editor/LaunchScreen again:
// do that after changing Moonrise. Every iOS build then puts them into the Xcode project, in place of the
// plain grey ones Unity writes there.

#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace StarlitTides.EditorTools
{
    public static class IosLaunchScreen
    {
        const string Folder = "Assets/_StarlitTides/Scripts/Editor/LaunchScreen/";
        const int UiLayer = 5;

        [PostProcessBuild(101)]
        static void Place(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            // Unity's launch storyboard uses the "Portrait" picture whichever way the phone is held.
            Place("iphone.png", Path.Combine(path, "LaunchScreen-iPhonePortrait.png"));
            Place("ipad.png", Path.Combine(path, "LaunchScreen-iPad.png"));
        }

        static void Place(string picture, string file)
        {
            if (File.Exists(file)) File.Copy(Folder + picture, file, true);
            else Debug.LogWarning("[Starlit Tides] " + file + " is not there any more: iOS will show Unity's grey launch screen.");
        }

        // iOS fills the screen with the picture and cuts off what sticks out, so there is one for each shape.
        // Much larger pictures would pass the memory iOS allows a launch screen (about 25 MB unpacked).
        [MenuItem("Starlit Tides/Build/Repaint iOS Launch Picture", priority = 70)]
        public static void Repaint()
        {
            Directory.CreateDirectory(Folder);
            Shoot("iphone.png", 2868, 1320);
            Shoot("ipad.png", 2388, 1668);
            AssetDatabase.Refresh();
        }

        static void Shoot(string name, int width, int height)
        {
            var picture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var eye = new GameObject("Launch Picture Camera") { hideFlags = HideFlags.DontSave };
            eye.transform.position = new Vector3(0f, 5000f, 0f);
            Camera cam = eye.AddComponent<Camera>();
            cam.targetTexture = picture;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = 1 << UiLayer;
            cam.allowHDR = false;
            cam.farClipPlane = 20f;
            eye.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;

            var page = new GameObject("Launch Picture", typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
            Canvas canvas = page.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 10f;
            Canvas.ForceUpdateCanvases();
            LoadingArt art = LoadingArt.Make(0, page.transform);   // Moonrise
            art.HideWords();
            foreach (Transform t in page.GetComponentsInChildren<Transform>()) t.gameObject.layer = UiLayer;
            art.Draw(0f, 0f);
            Canvas.ForceUpdateCanvases();
            cam.Render();

            RenderTexture.active = picture;
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Folder + name, pixels.EncodeToPNG());

            Object.DestroyImmediate(page);
            Object.DestroyImmediate(eye);
            Object.DestroyImmediate(pixels);
            Object.DestroyImmediate(picture);
        }
    }
}
#endif
