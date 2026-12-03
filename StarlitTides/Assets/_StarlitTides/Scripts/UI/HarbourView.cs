// HarbourView: the harbour button on the main menu and the upgrades panel it opens.
//
// Built in code at runtime on its own overlay canvas, with the HUD's fonts and
// sprites (like CardPickView). Mouse: click a row to buy. Keyboard: H opens,
// 1-5 buy, Esc closes. Gamepad: up/down + A to buy, B to close. The menu
// screen underneath stops taking input while the panel is open.

using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarlitTides
{
    public class HarbourView : MonoBehaviour
    {
        public static HarbourView Instance { get; private set; }

        static readonly Color Gold = new Color(1f, 0.82f, 0.5f);
        static readonly Color PearlColor = new Color(0.95f, 0.9f, 1f);
        static readonly Color TextColor = new Color(0.85f, 0.93f, 1f);
        static readonly Color Muted = new Color(0.56f, 0.64f, 0.78f);
        static readonly Color PanelColor = new Color(0.03f, 0.05f, 0.12f, 0.96f);
        static readonly Color RowColor = new Color(0.07f, 0.1f, 0.2f, 0.95f);
        static readonly Color RowHover = new Color(0.12f, 0.17f, 0.32f, 0.98f);

        class Row
        {
            public Harbour.Upgrade upgrade;
            public Button button;
            public Image panel;
            public TextMeshProUGUI title, description, cost;
        }

        Canvas canvas;
        GameObject corner, panelRoot;
        TextMeshProUGUI cornerText, pearlsText;
        Row[] rows;
        TMP_FontAsset titleFont, bodyFont;
        Sprite rounded;
        UIManager ui;
        bool open;

        public bool IsOpen { get { return open; } }

        void Awake() { Instance = this; }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            if (ui == null) ui = FindAnyObjectByType<UIManager>();
            bool onMenu = ui != null && ui.Current == UIManager.Screen.Menu;
            if (canvas == null) { if (!onMenu) return; Build(); }

            if (open && !onMenu) Close();
            corner.SetActive(onMenu && !open);
            if (!onMenu) return;

            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            if (!open)
            {
                if (k != null && k.hKey.wasPressedThisFrame) Open();
                return;
            }

            if ((k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame)) { Close(); return; }
            if (k != null)
            {
                for (int i = 0; i < rows.Length && i < 9; i++)
                    if (k[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) Buy(i);
            }
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            for (int i = 0; i < rows.Length; i++)
                rows[i].panel.color = rows[i].button.gameObject == selected ? RowHover : RowColor;
        }

        public void Open()
        {
            if (canvas == null) Build();
            open = true;
            panelRoot.SetActive(true);
            SetMenuInput(false);
            Refresh();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(rows[0].button.gameObject);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayClick();
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            panelRoot.SetActive(false);
            SetMenuInput(true);
            if (ui != null && ui.menuFirst != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(ui.menuFirst.gameObject);
        }

        void SetMenuInput(bool on)
        {
            if (ui == null || ui.menuScreen == null) return;
            ui.menuScreen.interactable = on;
            ui.menuScreen.blocksRaycasts = on;
        }

        void Buy(int index)
        {
            if (!open || index < 0 || index >= rows.Length) return;
            bool bought = Harbour.Buy(rows[index].upgrade);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayClick();
            if (!bought) rows[index].cost.color = new Color(1f, 0.45f, 0.45f);
            else Refresh();
        }

        void Refresh()
        {
            int total = Pearls.Total;
            cornerText.text = "HARBOUR  <size=70%><color=#8FA3C7>(H)</color></size>\n<size=70%><color=#F2E6FF>" + total + (total == 1 ? " pearl" : " pearls") + "</color></size>";
            pearlsText.text = total + (total == 1 ? " pearl" : " pearls");
            foreach (Row r in rows)
            {
                int level = Harbour.Level(r.upgrade), cost = Harbour.NextCost(r.upgrade);
                r.title.text = r.upgrade.name.ToUpper() + "  <color=#8FA3C7><size=75%>" + (r.upgrade.MaxLevel > 1 ? level + " / " + r.upgrade.MaxLevel : level > 0 ? "OWNED" : "") + "</size></color>";
                if (cost < 0)
                {
                    r.description.text = r.upgrade.describe(level);
                    r.cost.text = "MAX";
                    r.cost.color = Muted;
                }
                else
                {
                    r.description.text = level > 0 ? r.upgrade.describe(level) + "  <color=#8FA3C7>></color>  " + r.upgrade.describe(level + 1) : r.upgrade.describe(level + 1);
                    r.cost.text = cost + (cost == 1 ? " pearl" : " pearls");
                    r.cost.color = total >= cost ? PearlColor : Muted;
                }
            }
        }

        void OnEnable() { Pearls.OnChanged += HandlePearls; }
        void OnDisable() { Pearls.OnChanged -= HandlePearls; }
        void HandlePearls() { if (canvas != null) Refresh(); }

        // ------------------------------------------------------------------ building

        void FindStyle()
        {
            HudView hud = HudView.Instance != null ? HudView.Instance : FindAnyObjectByType<HudView>();
            if (hud != null)
            {
                if (hud.bestText != null) titleFont = hud.bestText.font;
                if (hud.scoreText != null) bodyFont = hud.scoreText.font;
                if (hud.comboBar != null) rounded = hud.comboBar.sprite;
            }
            if (titleFont == null) titleFont = TMP_Settings.defaultFontAsset;
            if (bodyFont == null) bodyFont = titleFont;
        }

        void Build()
        {
            FindStyle();
            GameObject go = new GameObject("Harbour Canvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            // Corner button (top right of the menu).
            Vector2 topRight = new Vector2(1f, 1f);
            RectTransform cornerRt = CardPickView.Rect("Harbour Button", go.transform, topRight, new Vector2(-40, -40), new Vector2(300, 96));
            corner = cornerRt.gameObject;
            Image cornerBg = corner.AddComponent<Image>();
            cornerBg.sprite = rounded;
            cornerBg.type = Image.Type.Sliced;
            cornerBg.color = new Color(0.03f, 0.05f, 0.12f, 0.75f);
            Button cornerButton = corner.AddComponent<Button>();
            cornerButton.targetGraphic = cornerBg;
            cornerButton.navigation = new Navigation { mode = Navigation.Mode.None };
            cornerButton.onClick.AddListener(Open);
            cornerText = CardPickView.Label("Text", cornerRt, "", titleFont, 34, Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(280, 90));

            // The panel.
            panelRoot = CardPickView.Stretch("Harbour Panel", go.transform).gameObject;
            Image dim = panelRoot.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.05f, 0.75f);

            Vector2 centre = new Vector2(0.5f, 0.5f);
            Image panel = CardPickView.Picture("Panel", panelRoot.transform, rounded, PanelColor, centre, Vector2.zero, new Vector2(1000, 820));
            panel.type = Image.Type.Sliced;
            panel.raycastTarget = true;

            CardPickView.Label("Heading", panelRoot.transform, "THE HARBOUR", titleFont, 64, Gold, TextAlignmentOptions.Center, centre, new Vector2(0, 340), new Vector2(900, 80)).characterSpacing = 8f;
            CardPickView.Label("Sub", panelRoot.transform, "Pearls from your voyages buy lasting upgrades", bodyFont, 28, TextColor, TextAlignmentOptions.Center, centre, new Vector2(0, 282), new Vector2(900, 40));
            pearlsText = CardPickView.Label("Pearls", panelRoot.transform, "", titleFont, 36, PearlColor, TextAlignmentOptions.Center, centre, new Vector2(0, 236), new Vector2(900, 46));

            rows = new Row[Harbour.All.Length];
            for (int i = 0; i < rows.Length; i++) rows[i] = BuildRow(panelRoot.transform, i, Harbour.All[i]);
            for (int i = 0; i < rows.Length; i++)
            {
                Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
                nav.selectOnUp = rows[(i + rows.Length - 1) % rows.Length].button;
                nav.selectOnDown = rows[(i + 1) % rows.Length].button;
                rows[i].button.navigation = nav;
            }

            CardPickView.Label("Hint", panelRoot.transform, "Click or press 1-" + rows.Length + " to buy    \u2022    Esc to leave", bodyFont, 24, Muted, TextAlignmentOptions.Center, centre, new Vector2(0, -372), new Vector2(900, 36));

            RectTransform closeRt = CardPickView.Rect("Close", panelRoot.transform, centre, new Vector2(450, 360), new Vector2(64, 64));
            Image closeBg = closeRt.gameObject.AddComponent<Image>();
            closeBg.sprite = rounded;
            closeBg.type = Image.Type.Sliced;
            closeBg.color = RowColor;
            Button close = closeRt.gameObject.AddComponent<Button>();
            close.targetGraphic = closeBg;
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            close.onClick.AddListener(Close);
            CardPickView.Label("X", closeRt, "X", titleFont, 34, TextColor, TextAlignmentOptions.Center, centre, Vector2.zero, new Vector2(64, 64));

            panelRoot.SetActive(false);
            Refresh();
        }

        Row BuildRow(Transform parent, int index, Harbour.Upgrade upgrade)
        {
            Row r = new Row { upgrade = upgrade };
            Vector2 centre = new Vector2(0.5f, 0.5f);
            RectTransform rt = CardPickView.Rect("Upgrade " + (index + 1), parent, centre, new Vector2(0, 150 - index * 100), new Vector2(900, 88));
            r.panel = rt.gameObject.AddComponent<Image>();
            r.panel.sprite = rounded;
            r.panel.type = Image.Type.Sliced;
            r.panel.color = RowColor;
            r.button = rt.gameObject.AddComponent<Button>();
            r.button.transition = Selectable.Transition.None;
            r.button.targetGraphic = r.panel;
            int captured = index;
            r.button.onClick.AddListener(() => Buy(captured));

            Vector2 left = new Vector2(0f, 0.5f), right = new Vector2(1f, 0.5f);
            CardPickView.Label("Key", rt, (index + 1).ToString(), bodyFont, 26, Muted, TextAlignmentOptions.Center, left, new Vector2(18, 0), new Vector2(40, 80));
            r.title = CardPickView.Label("Title", rt, "", titleFont, 30, Gold, TextAlignmentOptions.Left, left, new Vector2(70, 16), new Vector2(620, 40));
            r.description = CardPickView.Label("Description", rt, "", bodyFont, 24, TextColor, TextAlignmentOptions.Left, left, new Vector2(70, -20), new Vector2(620, 36));
            r.cost = CardPickView.Label("Cost", rt, "", titleFont, 28, PearlColor, TextAlignmentOptions.Right, right, new Vector2(-24, 0), new Vector2(180, 80));
            return r;
        }
    }
}
