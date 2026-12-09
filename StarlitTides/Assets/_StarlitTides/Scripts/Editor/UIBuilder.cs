// UIBuilder: builds the whole user interface and quality settings.
// Menu: Starlit Tides > Scene > UI
//
// Creates:
//   - TextMeshPro font assets from Cinzel (titles) and Quicksand (HUD, text)
//   - the HUD (circular light meter, score, combo, Starburst timer, pop-ups)
//   - Main Menu, How to Play, Settings, Pause and Game Over screens + fades
//   - the menu camera that orbits the bay, with depth of field
//   - Low / Medium / High quality levels (three URP assets) and the SettingsManager
// It also switches off the temporary DebugHUD.
// Running it again rebuilds "== STARLIT UI ==".

#if UNITY_EDITOR
using System.IO;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace StarlitTides.EditorTools
{
    public static class UIBuilder
    {
        const string RootName = "== STARLIT UI ==";
        const string UiFolder = "Assets/_StarlitTides/UI";
        const string Generated = "Assets/_StarlitTides/Generated/UI";
        const string TmpPackage = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";

        // Palette
        static readonly Color Gold = new Color(1f, 0.82f, 0.5f);
        static readonly Color Cyan = new Color(0.55f, 0.92f, 1f);
        static readonly Color TextColor = new Color(0.85f, 0.93f, 1f);
        static readonly Color Muted = new Color(0.56f, 0.64f, 0.78f);
        static readonly Color PanelColor = new Color(0.02f, 0.04f, 0.1f, 0.82f);

        static TMP_FontAsset titleFont, bodyFont;
        static Material titleGlow;
        static Sprite rounded, ringSprite, glowSprite, gradientSprite;
        static DefaultControls.Resources uiResources;
        static UIManager ui;

        [MenuItem("Starlit Tides/Scene/UI", priority = 35)]
        public static void BuildMenu()
        {
            if (Object.FindAnyObjectByType<HighScoreManager>() == null)
            {
                EditorUtility.DisplayDialog("Starlit Tides", "Build the extras first (Starlit Tides > Scene > Extras).", "OK");
                return;
            }
            if (!EnsureTextMeshPro()) return;
            bool ok = Application.isBatchMode || EditorUtility.DisplayDialog("Build Starlit Tides UI",
                "Builds the menus, HUD, settings, quality levels and menu camera.\n\n'" + RootName + "' will be rebuilt if it already exists.",
                "Build", "Cancel");
            if (ok) Build();
        }

        // TextMeshPro needs its "Essential Resources" in the project (default settings and shaders).
        public static bool EnsureTextMeshPro()
        {
            if (Resources.Load<TMP_Settings>("TMP Settings") != null) return true;
            AssetDatabase.ImportPackage(TmpPackage, false);
            AssetDatabase.Refresh();
            if (Resources.Load<TMP_Settings>("TMP Settings") != null) return true;
            if (!Application.isBatchMode)
                EditorUtility.DisplayDialog("Starlit Tides", "TextMeshPro resources are being imported.\nWhen Unity finishes, run Scene > UI again.", "OK");
            Debug.LogWarning("[Starlit Tides] Importing TMP Essential Resources - run the UI builder again afterwards.");
            return false;
        }

        public static void Build()
        {
            MakeFolder(Generated);
            GameObject old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            GameObject root = new GameObject(RootName);

            LoadResources();
            SetupQualityLevels();

            // Managers
            root.AddComponent<SettingsManager>();
            ui = root.AddComponent<UIManager>();
            MakeEventSystem(root.transform);

            // Canvases: HUD below, menus above, the fade on top of everything.
            Canvas hud = MakeCanvas("HUD Canvas", root.transform, 5);
            Canvas menus = MakeCanvas("Menu Canvas", root.transform, 10);
            Canvas fadeCanvas = MakeCanvas("Fade Canvas", root.transform, 100);

            ui.hudCanvas = hud;
            BuildHud(hud.transform);
            ui.menuScreen = BuildMainMenu(menus.transform);
            ui.howToPlayScreen = BuildHowToPlay(menus.transform);
            ui.settingsScreen = BuildSettings(menus.transform);
            ui.pauseScreen = BuildPause(menus.transform);
            ui.gameOverScreen = BuildGameOver(menus.transform);
            ui.fader = BuildFader(fadeCanvas.transform);

            BuildMenuCamera(root.transform);
            WireUpScene(hud);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log("[Starlit Tides] UI built. Press Play: the main menu appears with the camera circling the bay.");
        }

        // ==============================================================
        // Assets: fonts, sprites
        // ==============================================================
        static void MakeFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            MakeFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static void LoadResources()
        {
            titleFont = MakeFontAsset("Cinzel", 110);
            bodyFont = MakeFontAsset("Quicksand", 90);

            // A glowing copy of the title font material (TextMeshPro's built-in glow effect).
            titleGlow = new Material(titleFont.material);
            titleGlow.name = "Cinzel Glow";
            titleGlow.EnableKeyword("GLOW_ON");
            titleGlow.SetColor("_GlowColor", new Color(1f, 0.7f, 0.3f, 0.55f));
            titleGlow.SetFloat("_GlowOuter", 0.7f);
            titleGlow.SetFloat("_GlowInner", 0.1f);
            titleGlow.SetFloat("_GlowPower", 0.6f);
            titleGlow.SetFloat("_GlowOffset", 0f);
            SaveAsset(titleGlow, Generated + "/M_CinzelGlow.mat");

            rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            uiResources = new DefaultControls.Resources();
            uiResources.standard = rounded;
            uiResources.background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            uiResources.inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd");
            uiResources.knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            uiResources.checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd");

            ringSprite = MakeSprite("T_Ring", 256, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                return Mathf.Clamp01((d - 0.78f) / 0.02f) * Mathf.Clamp01((0.98f - d) / 0.02f);   // a crisp ring
            });
            glowSprite = MakeSprite("T_RingGlow", 256, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                float fadeOut = Mathf.Clamp01((1f - d) / 0.2f);                                  // reach zero before the edge
                return Mathf.Exp(-Mathf.Pow((d - 0.7f) / 0.18f, 2f)) * fadeOut;                  // soft halo
            });
            gradientSprite = MakeSprite("T_SideGradient", 64, (x, y) => Mathf.Pow(Mathf.Clamp01(0.5f - x * 0.5f), 1.5f));
        }

        static TMP_FontAsset MakeFontAsset(string name, int pointSize)
        {
            string path = Generated + "/" + name + " SDF.asset";
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;

            Font font = AssetDatabase.LoadAssetAtPath<Font>(UiFolder + "/Fonts/" + name + ".ttf");
            if (font == null) throw new System.Exception("[Starlit Tides] Font " + name + ".ttf missing in " + UiFolder + "/Fonts");

            // Dynamic SDF font: glyphs are added to the atlas when first used.
            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, pointSize, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            asset.name = name + " SDF";
            AssetDatabase.CreateAsset(asset, path);
            asset.atlasTextures[0].name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            asset.TryAddCharacters(" !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~•…");
            EditorUtility.SetDirty(asset);
            return asset;
        }

        // Makes a white sprite whose alpha comes from a function of (x, y) in -1..1.
        static Sprite MakeSprite(string name, int size, System.Func<float, float, float> alpha)
        {
            string path = Generated + "/" + name + ".png";
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(u, v))));
                }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            EditorAssetUtil.ImportTexture(path, importer =>
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;   // Unity 6 defaults new sprites to "Multiple"
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
            });
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new System.Exception("[Starlit Tides] Sprite did not import: " + path);
            return sprite;
        }

        static T SaveAsset<T>(T asset, string path) where T : Object
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        // ==============================================================
        // Small UI helpers
        // ==============================================================
        static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        static RectTransform Stretch(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static TextMeshProUGUI Label(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color,
                                     TextAlignmentOptions align, Vector2 anchor, Vector2 position, Vector2 box)
        {
            RectTransform rt = Rect(name, parent, anchor, position, box);
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }

        static Image Picture(string name, Transform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rt = Rect(name, parent, anchor, position, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static Image Panel(string name, Transform parent, Vector2 size)
        {
            Image img = Picture(name, parent, rounded, PanelColor, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            img.type = Image.Type.Sliced;
            return img;
        }

        static CanvasGroup Screen(string name, Transform parent)
        {
            RectTransform rt = Stretch(name, parent);
            CanvasGroup group = rt.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            return group;
        }

        // A dark translucent full-screen layer behind pause / game over.
        static void Dim(Transform parent, float alpha)
        {
            Image img = Stretch("Dim", parent).gameObject.AddComponent<Image>();
            img.color = new Color(0.01f, 0.02f, 0.05f, alpha);
        }

        static Button MakeButton(string label, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, UnityAction action, float fontSize = 36f)
        {
            RectTransform rt = Rect(label + " Button", parent, anchor, position, size);
            Image bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;   // the button's colour states below do the tinting
            Button button = rt.gameObject.AddComponent<Button>();
            // Dark "glass" so the label stays readable over the bright sea;
            // it warms to a deep gold when hovered or selected.
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.04f, 0.09f, 0.18f, 0.8f);
            colors.highlightedColor = new Color(0.24f, 0.18f, 0.07f, 0.92f);
            colors.selectedColor = new Color(0.24f, 0.18f, 0.07f, 0.92f);
            colors.pressedColor = new Color(0.38f, 0.28f, 0.1f, 0.95f);
            colors.disabledColor = new Color(0.04f, 0.09f, 0.18f, 0.4f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            // A thin cyan edge.
            Outline edge = rt.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0.55f, 0.92f, 1f, 0.35f);
            edge.effectDistance = new Vector2(1.5f, -1.5f);

            TextMeshProUGUI text = Label("Label", rt, label, titleFont, fontSize, TextColor, TextAlignmentOptions.Center,
                                         new Vector2(0.5f, 0.5f), Vector2.zero, size);
            text.characterSpacing = 6f;
            rt.gameObject.AddComponent<ButtonFeedback>();
            if (action != null) UnityEventTools.AddPersistentListener(button.onClick, action);   // saved with the scene
            return button;
        }

        // The URP template's SSAO costs GPU time and is invisible in this glow-lit night
        // scene, so it is removed from the renderer. Only deactivating it is not enough:
        // the build strips SSAO's shaders, the inactive feature still tries to load
        // them, and the render pipeline fails to start ("Blitter is already
        // initialized" every frame).
        public static void RemoveSsao(ScriptableRendererData data)
        {
            for (int i = data.rendererFeatures.Count - 1; i >= 0; i--)
                if (data.rendererFeatures[i] is ScreenSpaceAmbientOcclusion) RemoveFeatureAt(data, i);
        }

        /// <summary>Removes one renderer feature (list entry, feature map entry and sub-asset).</summary>
        static void RemoveFeatureAt(ScriptableRendererData data, int index)
        {
            SerializedObject so = new SerializedObject(data);
            SerializedProperty features = so.FindProperty("m_RendererFeatures");
            SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
            Object f = features.GetArrayElementAtIndex(index).objectReferenceValue;
            features.GetArrayElementAtIndex(index).objectReferenceValue = null;
            features.DeleteArrayElementAtIndex(index);
            if (map != null && index < map.arraySize) map.DeleteArrayElementAtIndex(index);
            so.ApplyModifiedPropertiesWithoutUndo();
            if (f != null)
            {
                Debug.Log("[Starlit Tides] Removed the renderer feature '" + f.name + "' from " + data.name + ".");
                AssetDatabase.RemoveObjectFromAsset(f);
                Object.DestroyImmediate(f, true);
            }
            EditorUtility.SetDirty(data);
        }

        // A dropdown in the menu style: dark glass, gold caption, a scrolling list
        // of big readable rows (TMP's default is sized for 14 pt text).
        static TMP_Dropdown MakeDropdown(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            TMP_DefaultControls.Resources res = new TMP_DefaultControls.Resources();
            res.standard = rounded;
            res.background = uiResources.background;
            res.inputField = uiResources.inputField;
            res.knob = uiResources.knob;
            res.checkmark = uiResources.checkmark;
            res.dropdown = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd");
            res.mask = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UIMask.psd");
            GameObject go = TMP_DefaultControls.CreateDropdown(res);
            go.name = name + " Dropdown";
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;

            TMP_Dropdown dd = go.GetComponent<TMP_Dropdown>();
            Image bg = go.GetComponent<Image>();
            bg.sprite = rounded;
            bg.type = Image.Type.Sliced;
            ColorBlock colors = dd.colors;
            colors.normalColor = new Color(0.04f, 0.09f, 0.18f, 0.85f);
            colors.highlightedColor = new Color(0.24f, 0.18f, 0.07f, 0.92f);
            colors.selectedColor = new Color(0.24f, 0.18f, 0.07f, 0.92f);
            colors.pressedColor = new Color(0.38f, 0.28f, 0.1f, 0.95f);
            colors.disabledColor = new Color(0.04f, 0.09f, 0.18f, 0.4f);
            dd.colors = colors;
            Outline edge = go.AddComponent<Outline>();
            edge.effectColor = new Color(0.55f, 0.92f, 1f, 0.35f);
            edge.effectDistance = new Vector2(1.5f, -1.5f);

            TextMeshProUGUI caption = (TextMeshProUGUI)dd.captionText;
            caption.font = titleFont; caption.fontSize = 24; caption.color = Gold;
            caption.alignment = TextAlignmentOptions.Center;
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            RectTransform arrow = (RectTransform)go.transform.Find("Arrow");
            if (arrow != null) { arrow.sizeDelta = new Vector2(28, 28); arrow.GetComponent<Image>().color = Gold; }

            // The pop-up list: taller rows, readable text, dark glass.
            RectTransform template = dd.template;
            template.sizeDelta = new Vector2(0, 330);
            template.GetComponent<Image>().color = new Color(0.03f, 0.07f, 0.15f, 1f);   // opaque: the values behind must not show through
            Transform item = template.Find("Viewport/Content/Item");
            RectTransform content = (RectTransform)template.Find("Viewport/Content");
            content.sizeDelta = new Vector2(0, 50);
            ((RectTransform)item).sizeDelta = new Vector2(0, 50);
            Image itemBg = item.Find("Item Background").GetComponent<Image>();
            itemBg.color = new Color(1f, 1f, 1f, 1f);
            Toggle itemToggle = item.GetComponent<Toggle>();
            ColorBlock itemColors = itemToggle.colors;
            itemColors.normalColor = new Color(0.04f, 0.09f, 0.18f, 0f);
            itemColors.highlightedColor = new Color(0.3f, 0.22f, 0.08f, 0.95f);
            itemColors.selectedColor = new Color(0.3f, 0.22f, 0.08f, 0.95f);
            itemColors.pressedColor = new Color(0.4f, 0.3f, 0.1f, 1f);
            itemToggle.colors = itemColors;
            TextMeshProUGUI itemLabel = (TextMeshProUGUI)dd.itemText;
            itemLabel.font = bodyFont; itemLabel.fontSize = 24; itemLabel.color = TextColor;
            itemLabel.textWrappingMode = TextWrappingModes.NoWrap;
            Image check = item.Find("Item Checkmark").GetComponent<Image>();
            check.color = Gold;
            ((RectTransform)check.transform).sizeDelta = new Vector2(26, 26);
            Scrollbar bar = template.GetComponentInChildren<Scrollbar>(true);
            if (bar != null) { ((RectTransform)bar.transform).sizeDelta = new Vector2(14, 0); bar.GetComponent<Image>().color = new Color(0.1f, 0.2f, 0.32f, 0.8f); }

            dd.ClearOptions();
            dd.AddOptions(new System.Collections.Generic.List<string> { "Native" });
            ButtonFeedback feedback = go.AddComponent<ButtonFeedback>();
            feedback.normalColor = Gold;   // (it tints the caption)
            return dd;
        }

        static Slider MakeSlider(string label, Transform parent, float y, float x = 0f)
        {
            Label(label + " Label", parent, label, bodyFont, 30, TextColor, TextAlignmentOptions.Left, new Vector2(0.5f, 0.5f), new Vector2(x - 220, y), new Vector2(300, 50));
            GameObject go = DefaultControls.CreateSlider(uiResources);
            go.name = label + " Slider";
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x + 150, y);
            rt.sizeDelta = new Vector2(380, 24);
            Slider slider = go.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            // Recolour: dark track, cyan fill, gold knob.
            foreach (Image img in go.GetComponentsInChildren<Image>())
            {
                if (img.name == "Background") img.color = new Color(1f, 1f, 1f, 0.12f);
                if (img.name == "Fill") img.color = Cyan;
                if (img.name == "Handle") img.color = Gold;
            }
            return slider;
        }

        static Toggle MakeToggle(string label, Transform parent, float y, float x = -40f, float width = 520f, int fontSize = 30)
        {
            GameObject go = DefaultControls.CreateToggle(uiResources);
            go.name = label + " Toggle";
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(width, 44);

            // Swap the default legacy label for a TextMeshPro one.
            Text legacy = go.GetComponentInChildren<Text>();
            if (legacy != null) Object.DestroyImmediate(legacy.gameObject);
            Label("Label", rt, label, bodyFont, fontSize, TextColor, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(50, 0), new Vector2(width - 60, 44));

            Transform background = go.transform.Find("Background");
            if (background != null)
            {
                RectTransform bg = (RectTransform)background;
                bg.sizeDelta = new Vector2(34, 34);
                bg.anchoredPosition = new Vector2(17, -22);   // centred on the 44px row
                background.GetComponent<Image>().color = new Color(0.04f, 0.09f, 0.18f, 0.9f);
                Outline boxEdge = background.gameObject.AddComponent<Outline>();
                boxEdge.effectColor = new Color(0.55f, 0.92f, 1f, 0.6f);
                boxEdge.effectDistance = new Vector2(1.5f, -1.5f);
                RectTransform check = (RectTransform)background.Find("Checkmark");
                if (check != null)
                {
                    // A filled cyan square reads better than the built-in (dark grey) tick.
                    check.sizeDelta = new Vector2(20, 20);
                    Image checkImage = check.GetComponent<Image>();
                    checkImage.sprite = rounded;
                    checkImage.type = Image.Type.Sliced;
                    checkImage.color = Cyan;
                }
            }
            return go.GetComponent<Toggle>();
        }

        // ==============================================================
        // Canvas + event system
        // ==============================================================
        static Canvas MakeCanvas(string name, Transform parent, int order)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        static void MakeEventSystem(Transform parent)
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            GameObject go = new GameObject("EventSystem");
            go.transform.SetParent(parent, false);
            go.AddComponent<EventSystem>();
            // The new Input System's UI module: mouse, keyboard arrows/Enter and gamepad all work.
            InputSystemUIInputModule module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        // ==============================================================
        // HUD
        // ==============================================================
        static void BuildHud(Transform canvas)
        {
            HudView hud = canvas.gameObject.AddComponent<HudView>();
            hud.lightMeter = Object.FindAnyObjectByType<LightMeter>();

            // Circular light meter, top-left.
            Vector2 topLeft = new Vector2(0f, 1f);
            RectTransform meter = Rect("Light Meter", canvas, topLeft, new Vector2(60, -50), new Vector2(170, 170));
            hud.meterGlow = Picture("Glow", meter, glowSprite, Cyan, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(250, 250));
            Picture("Track", meter, ringSprite, new Color(1f, 1f, 1f, 0.12f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170, 170));
            Image fill = Picture("Fill", meter, ringSprite, Cyan, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170, 170));
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.fillClockwise = false;
            hud.meterFill = fill;
            hud.meterText = Label("Percent", meter, "100", bodyFont, 46, TextColor, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(160, 60));
            Label("Caption", meter, "LIGHT", titleFont, 18, Muted, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0, -34), new Vector2(160, 30)).characterSpacing = 8f;
            // What a collision cost (HudView flashes it in and fades it out).
            hud.damageText = Label("Damage", meter, "", titleFont, 30, new Color(1f, 0.45f, 0.42f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0, -122), new Vector2(320, 44));
            hud.damageText.color = new Color(1f, 0.45f, 0.42f, 0f);

            // Score, top-right.
            Vector2 topRight = new Vector2(1f, 1f);
            hud.scoreText = Label("Score", canvas, "0", bodyFont, 66, TextColor, TextAlignmentOptions.Right, topRight, new Vector2(-60, -40), new Vector2(600, 80));
            hud.bestText = Label("Best", canvas, "BEST 0", titleFont, 22, Muted, TextAlignmentOptions.Right, topRight, new Vector2(-62, -120), new Vector2(600, 34));
            hud.bestText.characterSpacing = 6f;

            // Combo, top-centre.
            Vector2 top = new Vector2(0.5f, 1f);
            RectTransform comboRoot = Rect("Combo", canvas, top, new Vector2(0, -40), new Vector2(600, 90));
            hud.comboGroup = comboRoot.gameObject.AddComponent<CanvasGroup>();
            hud.comboGroup.alpha = 0f;
            hud.comboText = Label("Text", comboRoot, "x1.0", titleFont, 44, Gold, TextAlignmentOptions.Center, top, Vector2.zero, new Vector2(600, 60));
            hud.comboText.fontSharedMaterial = titleGlow;
            Picture("Bar Track", comboRoot, rounded, new Color(1f, 1f, 1f, 0.15f), top, new Vector2(0, -66), new Vector2(260, 6));
            Image comboBar = Picture("Bar", comboRoot, rounded, Gold, top, new Vector2(0, -66), new Vector2(260, 6));
            comboBar.type = Image.Type.Filled;
            comboBar.fillMethod = Image.FillMethod.Horizontal;
            hud.comboBar = comboBar;

            // Starburst timer, under the combo.
            RectTransform starRoot = Rect("Starburst", canvas, top, new Vector2(0, -140), new Vector2(600, 70));
            hud.starburstGroup = starRoot.gameObject.AddComponent<CanvasGroup>();
            hud.starburstGroup.alpha = 0f;
            Label("Text", starRoot, "STARBURST  x2", titleFont, 30, new Color(1f, 0.85f, 0.45f), TextAlignmentOptions.Center, top, Vector2.zero, new Vector2(600, 40)).characterSpacing = 6f;
            Image starBar = Picture("Bar", starRoot, rounded, new Color(1f, 0.8f, 0.35f), top, new Vector2(0, -48), new Vector2(320, 6));
            starBar.type = Image.Type.Filled;
            starBar.fillMethod = Image.FillMethod.Horizontal;
            hud.starburstBar = starBar;

            // Pop-ups, info line and FPS.
            hud.popupText = Label("Popup", canvas, "", titleFont, 50, TextColor, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(1400, 80));
            hud.popupText.fontSharedMaterial = titleGlow;
            // The voyage zone banner ("ZONE 3 / SUNSET CHANNEL").
            hud.zoneTitle = Label("Zone Title", canvas, "", titleFont, 44, Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0, 385), new Vector2(1600, 150));
            hud.zoneTitle.fontSharedMaterial = titleGlow;
            hud.zoneTitle.alpha = 0f;
            hud.zoneSubtitle = Label("Zone Subtitle", canvas, "", bodyFont, 30, TextColor, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0, 292), new Vector2(1400, 50));
            hud.zoneSubtitle.alpha = 0f;
            Image infoBack = Picture("Info Backing", canvas, rounded, new Color(0.02f, 0.04f, 0.1f, 0.55f), new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(560, 40));
            infoBack.type = Image.Type.Sliced;
            hud.infoText = Label("Info", canvas, "", bodyFont, 22, TextColor, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(1200, 34));
            hud.fpsText = Label("FPS", canvas, "", bodyFont, 22, Muted, TextAlignmentOptions.Left, new Vector2(0f, 0f), new Vector2(30, 30), new Vector2(200, 34));
        }

        // ==============================================================
        // Screens
        // ==============================================================
        static CanvasGroup BuildMainMenu(Transform canvas)
        {
            CanvasGroup screen = Screen("Main Menu", canvas);
            Transform t = screen.transform;

            // A soft dark gradient on the left so the title stays readable over the bright bay.
            Image shade = Stretch("Shade", t).gameObject.AddComponent<Image>();
            shade.sprite = gradientSprite;
            shade.color = new Color(0.01f, 0.02f, 0.06f, 0.7f);
            shade.raycastTarget = false;

            Vector2 left = new Vector2(0f, 0.5f);
            TextMeshProUGUI title = Label("Title", t, "STARLIT TIDES", titleFont, 112, new Color(1f, 0.9f, 0.72f), TextAlignmentOptions.Left, left, new Vector2(150, 250), new Vector2(1200, 150));
            title.fontSharedMaterial = titleGlow;
            title.characterSpacing = 4f;
            Label("Subtitle", t, "a bioluminescent night voyage", bodyFont, 32, Cyan, TextAlignmentOptions.Left, left, new Vector2(158, 150), new Vector2(1000, 50)).characterSpacing = 4f;

            Vector2 size = new Vector2(420, 70);
            ui.menuFirst = MakeButton("PLAY", t, left, new Vector2(150, 30), size, ui.Play, 40);
            MakeButton("HOW TO PLAY", t, left, new Vector2(150, -60), size, ui.OpenHowToPlay);
            MakeButton("SETTINGS", t, left, new Vector2(150, -150), size, ui.OpenSettings);
            MakeButton("QUIT", t, left, new Vector2(150, -240), size, ui.Quit);

            Label("Credits", t, "Fonts: Cinzel & Quicksand (SIL Open Font License)  •  Made with Unity 6 URP",
                  bodyFont, 18, Muted, TextAlignmentOptions.Right, new Vector2(1f, 0f), new Vector2(-40, 24), new Vector2(1000, 30));
            return screen;
        }

        static CanvasGroup BuildHowToPlay(Transform canvas)
        {
            CanvasGroup screen = Screen("How To Play", canvas);
            Transform t = screen.transform;
            Dim(t, 0.4f);
            Panel("Panel", t, new Vector2(1280, 820));
            Vector2 c = new Vector2(0.5f, 0.5f);
            Label("Title", t, "HOW TO PLAY", titleFont, 60, Gold, TextAlignmentOptions.Center, c, new Vector2(0, 330), new Vector2(1000, 80)).fontSharedMaterial = titleGlow;

            Label("Controls", t,
                "<color=#FFD27A>CONTROLS</color>\n" +
                "WASD / Arrows / left stick    steer\n" +
                "Space / A    dash (brief invincibility)\n" +
                "Esc / Start    pause\n" +
                "P / Select    photo mode\n\n" +
                "<color=#FFD27A>THE GOAL</color>\n" +
                "Your paper boat's light slowly fades. Collect the glowing plankton orbs to keep it alive. Sail out through six zones, from Lantern Bay to the Aurora Deep: each one is faster, and has its own sea life. When the light runs out, the tide goes dark.",
                bodyFont, 28, TextColor, TextAlignmentOptions.TopLeft, c, new Vector2(-300, -10), new Vector2(560, 560));

            Label("Features", t,
                "<color=#FFD27A>READ THE SEA</color>\n" +
                "• <color=#7FE8FF>Jellyfish blooms</color> drift with the current: follow the gap\n" +
                "• <color=#7FE8FF>Turtles</color> only block you when they surface to breathe\n" +
                "• <color=#7FE8FF>Dolphins</color> are harmless mid-leap, solid between leaps\n" +
                "• <color=#7FE8FF>Orcas</color>: fins along the edge, then the pod charges across\n" +
                "• A <color=#7FE8FF>ring of bubbles</color>? A humpback is about to lunge up: get out!\n" +
                "• Orb <color=#FFD27A>combos</color>, near misses and the <color=#FFD27A>golden star</color> score big",
                bodyFont, 28, TextColor, TextAlignmentOptions.TopLeft, c, new Vector2(320, -10), new Vector2(600, 560));

            ui.howToPlayFirst = MakeButton("BACK", t, c, new Vector2(0, -350), new Vector2(320, 64), ui.BackToMenu);
            return screen;
        }

        static CanvasGroup BuildSettings(Transform canvas)
        {
            // Two columns: General and Graphics.
            CanvasGroup screen = Screen("Settings", canvas);
            Transform t = screen.transform;
            Dim(t, 0.4f);
            Panel("Panel", t, new Vector2(1620, 960));
            Vector2 c = new Vector2(0.5f, 0.5f);
            Label("Title", t, "SETTINGS", titleFont, 56, Gold, TextAlignmentOptions.Center, c, new Vector2(0, 410), new Vector2(800, 76)).fontSharedMaterial = titleGlow;

            SettingsView view = t.gameObject.AddComponent<SettingsView>();
            ui.settingsView = view;
            const float L = -400f, R = 400f;   // the two columns' centres

            // ---- GENERAL ----
            Label("General Header", t, "GENERAL", titleFont, 26, Cyan, TextAlignmentOptions.Center, c, new Vector2(L, 335), new Vector2(700, 40));
            view.masterSlider = MakeSlider("Master volume", t, 270, L);
            view.musicSlider = MakeSlider("Music", t, 205, L);
            view.sfxSlider = MakeSlider("Effects", t, 140, L);
            const float tx = L - 50f, tw = 640f;   // toggles: the box lines up with the labels above
            view.fullscreenToggle = MakeToggle("Fullscreen", t, 70, tx, tw, 28);
            view.fpsToggle = MakeToggle("Show FPS counter", t, 15, tx, tw, 28);
            view.introToggle = MakeToggle("Play the intro cinematic", t, -40, tx, tw, 28);
            view.batterySaverToggle = MakeToggle("Battery saver when unplugged (30 fps)", t, -95, tx, tw, 28);
            view.menuFpsToggle = MakeToggle("30 fps in menus (cooler)", t, -150, tx, tw, 28);
            view.adaptiveToggle = MakeToggle("Lower 3D resolution if the game slows", t, -205, tx, tw, 28);
            view.autoAccelToggle = MakeToggle("Auto-accelerate (back to slow down)", t, -260, tx, tw, 28);
            Label("Hint", t, "Keyboard: WASD / arrows, Space dash, Esc pause, P photo mode\nGamepad supported",
                  bodyFont, 20, Muted, TextAlignmentOptions.Center, c, new Vector2(L, -314), new Vector2(720, 52));

            // ---- GRAPHICS ----
            Label("Graphics Header", t, "GRAPHICS", titleFont, 26, Cyan, TextAlignmentOptions.Center, c, new Vector2(R, 335), new Vector2(700, 40));
            Label("Quality Label", t, "Quality preset", bodyFont, 28, TextColor, TextAlignmentOptions.Left, c, new Vector2(R - 200, 270), new Vector2(300, 50));
            view.qualityLeft = MakeButton("<", t, c, new Vector2(R + 20, 270), new Vector2(56, 48), null, 28);
            view.qualityText = Label("Quality", t, "HIGH", titleFont, 28, Gold, TextAlignmentOptions.Center, c, new Vector2(R + 170, 270), new Vector2(220, 50));
            view.qualityRight = MakeButton(">", t, c, new Vector2(R + 320, 270), new Vector2(56, 48), null, 28);

            view.resolutionDropdown = SettingsRow("Display resolution", t, R, 205);
            view.renderDropdown = SettingsRow("3D resolution", t, R, 145);
            view.antiAliasingDropdown = SettingsRow("Anti-aliasing", t, R, 85);
            view.shadowsDropdown = SettingsRow("Shadows", t, R, 25);
            view.reflectionsDropdown = SettingsRow("Reflections", t, R, -35);
            view.colorDepthDropdown = SettingsRow("Colour depth", t, R, -95);
            view.frameRateDropdown = SettingsRow("Frame rate", t, R, -155);
            view.resolutionDetail = Label("Resolution Detail", t, "", bodyFont, 19, Muted, TextAlignmentOptions.Center, c, new Vector2(R, -205), new Vector2(760, 30));
            view.autoDetectButton = MakeButton("AUTO-DETECT BEST SETTINGS", t, c, new Vector2(R, -268), new Vector2(520, 54), null, 24);
            Label("Graphics Hint", t, "Lower settings run cooler and save battery. The preset resets shadows and reflections.",
                  bodyFont, 18, Muted, TextAlignmentOptions.Center, c, new Vector2(R, -322), new Vector2(760, 30));

            // Changes wait for APPLY; BACK drops anything not applied (SettingsView).
            view.applyStatus = Label("Apply Status", t, "", bodyFont, 21, Gold, TextAlignmentOptions.Center, c, new Vector2(0, -358), new Vector2(1200, 32));
            view.applyButton = MakeButton("APPLY", t, c, new Vector2(-180, -405), new Vector2(320, 60), null);
            ui.settingsFirst = MakeButton("BACK", t, c, new Vector2(180, -405), new Vector2(320, 60), ui.CloseSettings);
            return screen;
        }

        // One graphics row: a label on the left of the column, a dropdown on the right.
        static TMP_Dropdown SettingsRow(string label, Transform parent, float columnX, float y)
        {
            Vector2 c = new Vector2(0.5f, 0.5f);
            Label(label + " Label", parent, label, bodyFont, 28, TextColor, TextAlignmentOptions.Left, c, new Vector2(columnX - 200, y), new Vector2(300, 50));
            TMP_Dropdown dd = MakeDropdown(label, parent, c, new Vector2(columnX + 170, y), new Vector2(360, 48));
            dd.template.sizeDelta = new Vector2(0, 270);
            return dd;
        }

        static CanvasGroup BuildPause(Transform canvas)
        {
            CanvasGroup screen = Screen("Pause", canvas);
            Transform t = screen.transform;
            Dim(t, 0.6f);
            Vector2 c = new Vector2(0.5f, 0.5f);
            Label("Title", t, "PAUSED", titleFont, 96, new Color(1f, 0.9f, 0.72f), TextAlignmentOptions.Center, c, new Vector2(0, 230), new Vector2(900, 130)).fontSharedMaterial = titleGlow;
            Vector2 size = new Vector2(400, 70);
            ui.pauseFirst = MakeButton("RESUME", t, c, new Vector2(0, 60), size, ui.Resume, 40);
            MakeButton("SETTINGS", t, c, new Vector2(0, -30), size, ui.OpenSettings);
            MakeButton("MAIN MENU", t, c, new Vector2(0, -120), size, ui.MainMenu);
            Label("Hint", t, "Press P for photo mode", bodyFont, 24, Muted, TextAlignmentOptions.Center, c, new Vector2(0, -220), new Vector2(800, 40));
            return screen;
        }

        static CanvasGroup BuildGameOver(Transform canvas)
        {
            CanvasGroup screen = Screen("Game Over", canvas);
            Transform t = screen.transform;
            Dim(t, 0.55f);
            Vector2 c = new Vector2(0.5f, 0.5f);
            GameOverView view = t.gameObject.AddComponent<GameOverView>();
            ui.gameOverView = view;

            Label("Title", t, "The tide has gone dark...", titleFont, 72, new Color(1f, 0.9f, 0.72f), TextAlignmentOptions.Center, c, new Vector2(0, 380), new Vector2(1600, 100)).fontSharedMaterial = titleGlow;
            view.newBestText = Label("New Best", t, "NEW HIGH SCORE!", titleFont, 36, Gold, TextAlignmentOptions.Center, c, new Vector2(0, 305), new Vector2(800, 50));
            view.newBestText.fontSharedMaterial = titleGlow;

            // Left: this run.
            Image left = Panel("Stats Panel", t, new Vector2(700, 560));
            ((RectTransform)left.transform).anchoredPosition = new Vector2(-380, -10);
            view.statsText = Label("Stats", left.transform, "", bodyFont, 34, TextColor, TextAlignmentOptions.TopLeft, new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(600, 300));
            Label("Name Label", left.transform, "Your name for the world leaderboard", bodyFont, 24, Muted, TextAlignmentOptions.Left, new Vector2(0.5f, 0f), new Vector2(0, 165), new Vector2(600, 34));

            TMP_DefaultControls.Resources tmpResources = new TMP_DefaultControls.Resources();
            tmpResources.standard = rounded;
            tmpResources.inputField = uiResources.inputField;
            GameObject input = TMP_DefaultControls.CreateInputField(tmpResources);
            input.name = "Name Input";
            input.transform.SetParent(left.transform, false);
            RectTransform inputRt = (RectTransform)input.transform;
            inputRt.anchorMin = inputRt.anchorMax = inputRt.pivot = new Vector2(0.5f, 0f);
            inputRt.anchoredPosition = new Vector2(-110, 95);
            inputRt.sizeDelta = new Vector2(380, 56);
            input.GetComponent<Image>().color = new Color(0.04f, 0.09f, 0.18f, 0.85f);
            Outline inputEdge = input.AddComponent<Outline>();
            inputEdge.effectColor = new Color(0.55f, 0.92f, 1f, 0.35f);
            inputEdge.effectDistance = new Vector2(1.5f, -1.5f);
            TMP_InputField field = input.GetComponent<TMP_InputField>();
            field.characterLimit = 16;
            field.textComponent.font = bodyFont;
            field.textComponent.fontSize = 28;
            field.textComponent.color = TextColor;
            TextMeshProUGUI placeholder = (TextMeshProUGUI)field.placeholder;
            placeholder.font = bodyFont;
            placeholder.fontSize = 28;
            placeholder.text = "Enter name...";
            view.nameInput = field;
            view.submitButton = MakeButton("SUBMIT", left.transform, new Vector2(0.5f, 0f), new Vector2(200, 95), new Vector2(200, 56), null, 28);
            view.statusText = Label("Status", left.transform, "", bodyFont, 24, TextColor, TextAlignmentOptions.Left, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(600, 34));

            // Right: world top 10.
            Image right = Panel("Leaderboard Panel", t, new Vector2(560, 560));
            ((RectTransform)right.transform).anchoredPosition = new Vector2(330, -10);
            Label("Top Title", right.transform, "WORLD TOP 10", titleFont, 36, Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(500, 50));
            view.topScoresText = Label("Top Scores", right.transform, "", bodyFont, 28, TextColor, TextAlignmentOptions.TopLeft, new Vector2(0.5f, 1f), new Vector2(0, -95), new Vector2(460, 440));

            ui.gameOverFirst = MakeButton("RETRY", t, c, new Vector2(-180, -380), new Vector2(320, 70), ui.Retry, 40);
            MakeButton("MAIN MENU", t, c, new Vector2(180, -380), new Vector2(320, 70), ui.MainMenu);
            return screen;
        }

        static ScreenFader BuildFader(Transform canvas)
        {
            RectTransform rt = Stretch("Fade", canvas);
            Image black = rt.gameObject.AddComponent<Image>();
            black.color = Color.black;
            black.raycastTarget = false;
            rt.gameObject.AddComponent<CanvasGroup>();
            return rt.gameObject.AddComponent<ScreenFader>();
        }

        // ==============================================================
        // Menu camera + scene wiring
        // ==============================================================
        static void BuildMenuCamera(Transform root)
        {
            GameObject go = new GameObject("CM Menu Camera");
            go.transform.SetParent(root, false);
            CinemachineCamera cam = go.AddComponent<CinemachineCamera>();
            LensSettings lens = LensSettings.Default;
            lens.FieldOfView = 50f;
            lens.FarClipPlane = 3000f;
            cam.Lens = lens;
            MenuCamera orbit = go.AddComponent<MenuCamera>();
            // The bay was turned so the boat sails out to sea (WorldLayout): turn the orbit with it.
            orbit.orbitCentre = WorldLayout.ToWorld(orbit.orbitCentre);
            orbit.lookAt = WorldLayout.ToWorld(orbit.lookAt);
            orbit.baseAngle += WorldLayout.Yaw;

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            SaveAsset(profile, Generated + "/PP_MenuDepthOfField.asset");
            DepthOfField dof = profile.Add<DepthOfField>(true);
            dof.name = "DepthOfField";
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(70f);
            dof.gaussianEnd.Override(300f);
            dof.gaussianMaxRadius.Override(1f);
            AssetDatabase.AddObjectToAsset(dof, profile);
            Vignette vignette = profile.Add<Vignette>(true);
            vignette.name = "Vignette";
            vignette.intensity.Override(0.25f);
            AssetDatabase.AddObjectToAsset(vignette, profile);
            EditorUtility.SetDirty(profile);

            Volume volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 15f;
            volume.weight = 1f;
            volume.sharedProfile = profile;
            orbit.menuVolume = volume;
        }

        static void WireUpScene(Canvas hud)
        {
            // The UI now controls when the game and intro start.
            GameManager game = Object.FindAnyObjectByType<GameManager>();
            game.autoStartGameplay = false;
            EditorUtility.SetDirty(game);
            IntroCinematic intro = Object.FindAnyObjectByType<IntroCinematic>();
            if (intro != null) { intro.playOnStart = false; EditorUtility.SetDirty(intro); }

            // Retire the temporary debug HUD.
            DebugHUD debug = Object.FindAnyObjectByType<DebugHUD>();
            if (debug != null) { debug.enabled = false; EditorUtility.SetDirty(debug); }

            // Photo mode hides the real HUD now.
            PhotoMode photo = Object.FindAnyObjectByType<PhotoMode>();
            if (photo != null) { photo.hideWhileActive = new Behaviour[] { hud }; EditorUtility.SetDirty(photo); }
        }

        // ==============================================================
        // Quality levels: Low / Medium / High, each with its own URP asset
        // ==============================================================
        public static void SetupQualityLevels()
        {
            const string folder = "Assets/_StarlitTides/Settings/URP";
            MakeFolder(folder);
            UniversalRenderPipelineAsset template = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (template == null) { Debug.LogWarning("[Starlit Tides] No URP asset found, quality levels skipped."); return; }
            string templatePath = AssetDatabase.GetAssetPath(template);

            string[] names = { "Low", "Medium", "High" };
            UniversalRenderPipelineAsset[] assets = new UniversalRenderPipelineAsset[3];
            for (int i = 0; i < 3; i++)
            {
                string path = folder + "/URP_" + names[i] + ".asset";
                if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path) == null && path != templatePath)
                    AssetDatabase.CopyAsset(templatePath, path);
                UniversalRenderPipelineAsset a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                a.supportsCameraDepthTexture = true;     // the ocean needs these two
                a.supportsCameraOpaqueTexture = true;
                a.supportsHDR = true;                    // bloom needs HDR
                // Sharpness first: native resolution on Medium/High, and Low upscales
                // with FSR (which sharpens) instead of plain bilinear blur.
                // (In the game DisplayManager overrides the render scale with the
                // player's Resolution setting; these are the editor defaults.)
                a.renderScale = i == 0 ? 0.85f : 1f;
                a.upscalingFilter = i == 0 ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Auto;
                a.fsrOverrideSharpness = true;
                a.fsrSharpness = 0.9f;
                a.msaaSampleCount = 1;   // SMAA on the camera by default (MSAA buffers cost ~50 MB and bandwidth on laptops)
                // 32-bit HDR everywhere to save memory and heat on laptops (the camera dithers
                // to hide banding), and lighter shadows (they barely show in this night scene).
                a.hdrColorBufferPrecision = HDRColorBufferPrecision._32Bits;
                a.mainLightShadowmapResolution = i == 0 ? 512 : i == 1 ? 1024 : 2048;
                a.shadowDistance = i == 0 ? 35f : i == 1 ? 50f : 70f;
                a.shadowCascadeCount = i == 0 ? 1 : i == 1 ? 1 : 2;
                SerializedObject so = new SerializedObject(a);
                SerializedProperty soft = so.FindProperty("m_SoftShadowsSupported");
                if (soft != null) soft.boolValue = i > 0;
                SerializedProperty softQuality = so.FindProperty("m_SoftShadowQuality");
                if (softQuality != null) softQuality.intValue = i == 2 ? 3 : 2;   // High / Medium
                // Full-resolution copy of the scene for the ocean's refraction (no 2x blur).
                SerializedProperty downsample = so.FindProperty("m_OpaqueDownsampling");
                if (downsample != null) downsample.intValue = i == 0 ? 1 : 0;
                so.ApplyModifiedPropertiesWithoutUndo();
                AddSharpenPass(a);
                EditorUtility.SetDirty(a);
                assets[i] = a;
            }

            // Quality levels live in ProjectSettings/QualitySettings.asset; edit it like any serialized asset.
            Object qualityAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
            SerializedObject quality = new SerializedObject(qualityAsset);
            SerializedProperty levels = quality.FindProperty("m_QualitySettings");
            while (levels.arraySize < 3) levels.InsertArrayElementAtIndex(levels.arraySize - 1);
            while (levels.arraySize > 3) levels.DeleteArrayElementAtIndex(levels.arraySize - 1);
            for (int i = 0; i < 3; i++)
            {
                SerializedProperty level = levels.GetArrayElementAtIndex(i);
                level.FindPropertyRelative("name").stringValue = names[i];
                level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = assets[i];
                SetIfExists(level, "vSyncCount", 1);
                SetIfExists(level, "antiAliasing", 0);
                SetIfExists(level, "anisotropicTextures", i == 0 ? 1 : 2);   // forced on for Medium/High
                SetIfExists(level, "particleRaycastBudget", i == 0 ? 64 : i == 1 ? 256 : 1024);
                SetIfExists(level, "realtimeReflectionProbes", 1);
                SetFloatIfExists(level, "lodBias", i == 0 ? 0.7f : i == 1 ? 1f : 1.5f);
                SerializedProperty excluded = level.FindPropertyRelative("excludedTargetPlatforms");
                if (excluded != null) excluded.ClearArray();
            }
            // High is the default: the game is built to look its best (Low/Medium stay in Settings).
            SerializedProperty defaults = quality.FindProperty("m_PerPlatformDefaultQuality");
            if (defaults != null)
                for (int i = 0; i < defaults.arraySize; i++)
                    defaults.GetArrayElementAtIndex(i).FindPropertyRelative("second").intValue = 2;
            quality.FindProperty("m_CurrentQuality").intValue = 2;   // High while editing
            quality.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        // Adds the contrast-adaptive sharpening pass (StarlitSharpen.shader) to the
        // renderer as a StarlitFullScreenFeature, after post-processing.
        // SettingsManager sets its strength per quality level.
        static void AddSharpenPass(UniversalRenderPipelineAsset asset)
        {
            // The atmosphere (fog, moon scattering, god rays) goes in BEFORE post-processing
            // so bloom and tonemapping treat it like real light; sharpening comes last.
            AddFullScreenPass(asset, "Starlit Atmosphere", "Hidden/StarlitTides/Atmosphere", "M_Atmosphere",
                StarlitFullScreenFeature.Kind.Atmosphere, RenderPassEvent.BeforeRenderingPostProcessing);
            AddFullScreenPass(asset, "Starlit Sharpen", "Hidden/StarlitTides/Sharpen", "M_Sharpen",
                StarlitFullScreenFeature.Kind.Sharpen, RenderPassEvent.AfterRenderingPostProcessing);
        }

        // Adds (or updates) one StarlitFullScreenFeature. A URP "Full Screen Pass"
        // feature of the same name is replaced: it copies the whole picture before
        // drawing, multisampled when MSAA is on.
        static void AddFullScreenPass(UniversalRenderPipelineAsset asset, string featureName, string shaderName, string materialName,
                                      StarlitFullScreenFeature.Kind kind, RenderPassEvent injection)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) { Debug.LogWarning("[Starlit Tides] " + shaderName + " missing, " + featureName + " skipped."); return; }
            string matPath = Generated + "/" + materialName + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (material == null)
            {
                material = new Material(shader) { name = materialName };
                AssetDatabase.CreateAsset(material, matPath);
            }

            SerializedProperty list = new SerializedObject(asset).FindProperty("m_RendererDataList");
            for (int r = 0; r < list.arraySize; r++)
            {
                ScriptableRendererData data = list.GetArrayElementAtIndex(r).objectReferenceValue as ScriptableRendererData;
                if (data == null) continue;
                bool exists = false;
                for (int i = data.rendererFeatures.Count - 1; i >= 0; i--)
                {
                    ScriptableRendererFeature f = data.rendererFeatures[i];
                    if (f == null || f.name != featureName) continue;
                    if (f is StarlitFullScreenFeature own)
                    {
                        exists = true;
                        own.kind = kind;
                        own.passMaterial = material;
                        own.injectionPoint = injection;
                        EditorUtility.SetDirty(own);
                    }
                    else RemoveFeatureAt(data, i);
                }
                RemoveSsao(data);
                if (exists) continue;

                StarlitFullScreenFeature feature = ScriptableObject.CreateInstance<StarlitFullScreenFeature>();
                feature.name = featureName;
                feature.kind = kind;
                feature.passMaterial = material;
                feature.injectionPoint = injection;
                AssetDatabase.AddObjectToAsset(feature, data);
                data.rendererFeatures.Add(feature);

                SerializedObject dataSo = new SerializedObject(data);
                SerializedProperty map = dataSo.FindProperty("m_RendererFeatureMap");
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string guid, out long localId);
                map.arraySize = data.rendererFeatures.Count;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                dataSo.ApplyModifiedPropertiesWithoutUndo();
                data.SetDirty();
                EditorUtility.SetDirty(data);
            }
        }

        static void SetIfExists(SerializedProperty parent, string name, int value)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p != null) p.intValue = value;
        }

        static void SetFloatIfExists(SerializedProperty parent, string name, float value)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p != null) p.floatValue = value;
        }
    }
}
#endif
