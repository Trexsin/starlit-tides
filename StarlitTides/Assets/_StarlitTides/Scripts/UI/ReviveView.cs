// ReviveView: the question when the light goes out for the first time in a run.
//
//   REVIVE        the zone starts again with a full lantern (GameManager.Revive)
//   END VOYAGE    the run is over: recorded, then the Game Over screen
//
// Revive is selected first. The buttons stay locked for the first half second, so a dash
// pressed as the boat went down doesn't answer. Works with the mouse, touch, the arrows and
// Enter, and a gamepad. Built in code on its own canvas the first time it is needed.

using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StarlitTides
{
    public class ReviveView : MonoBehaviour
    {
        public static ReviveView Instance { get; private set; }

        [Tooltip("Real seconds before a button can be pressed.")]
        public float inputLock = 0.6f;

        class Choice
        {
            public Button button;
            public CardSlotView view;
            public Image glow, edge;
            public Color tone;
            public float lift;
        }

        Canvas canvas;
        CanvasGroup screen;
        TextMeshProUGUI place;
        Image flame;
        Choice revive, end;
        Action onRevive, onEnd;
        float openedAt;

        public bool IsOpen { get { return canvas != null && canvas.enabled; } }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Open(string zone, Action revived, Action ended)
        {
            if (canvas == null) Build();
            onRevive = revived;
            onEnd = ended;
            place.text = "Set sail again from the start of <color=#FFD27A>" + zone + "</color> with a full lantern";
            revive.lift = end.lift = 0f;
            openedAt = Time.unscaledTime;
            screen.alpha = 0f;
            screen.interactable = false;
            screen.blocksRaycasts = true;
            canvas.enabled = true;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void Answer(Action then)
        {
            if (!IsOpen || !screen.interactable) return;
            screen.interactable = false;
            screen.blocksRaycasts = false;
            canvas.enabled = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(AudioManager.Ui.Click);
            if (then != null) then();
        }

        void Update()
        {
            if (!IsOpen) return;
            float now = Time.unscaledTime, age = now - openedAt;
            screen.alpha = Mathf.Clamp01(age / 0.35f);
            if (age >= inputLock) screen.interactable = true;
            // Keep something selected for keyboard / gamepad players.
            EventSystem es = EventSystem.current;
            if (screen.interactable && es != null && es.currentSelectedGameObject == null) es.SetSelectedGameObject(revive.button.gameObject);

            float breath = 0.5f + 0.5f * Mathf.Sin(now * 2.2f);
            flame.color = UiKit.Alpha(UiKit.Gold, 0.1f + 0.08f * breath);
            Light(revive, breath);
            Light(end, breath);
        }

        void Light(Choice c, float breath)
        {
            c.lift = Mathf.MoveTowards(c.lift, screen.interactable && c.view.Selected ? 1f : 0f, Time.unscaledDeltaTime * 7f);
            float lift = UiKit.EaseOut(c.lift);
            c.button.transform.localScale = Vector3.one * (1f + 0.04f * lift);
            c.glow.color = UiKit.Alpha(c.tone, 0.05f * breath + 0.3f * lift);
            c.edge.color = UiKit.Alpha(Color.Lerp(c.tone, Color.white, 0.25f * lift), Mathf.Lerp(0.45f, 1f, lift));
        }

        // ------------------------------------------------------------------ building

        void Build()
        {
            GameObject go = new GameObject("Revive", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;   // (like the card picks: never up together)
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            TouchControls.Fit(scaler);
            screen = go.AddComponent<CanvasGroup>();
            Transform root = go.transform;
            Vector2 centre = new Vector2(0.5f, 0.5f);

            Image dim = UiKit.Image("Dim", root, null, new Color(0.01f, 0.015f, 0.045f, 0.72f), centre, Vector2.zero, new Vector2(6000, 4000));
            dim.raycastTarget = true;
            flame = UiKit.Image("Flame", root, UiKit.Glow, Color.clear, centre, new Vector2(0, 60), new Vector2(1500, 900));

            TextMeshProUGUI heading = UiKit.Text("Heading", root, "YOUR LIGHT WENT OUT", true, 64, UiKit.Gold, TextAlignmentOptions.Center, centre, new Vector2(0, 190), new Vector2(1600, 92), 10f);
            if (UiKit.TitleGlow != null) heading.fontSharedMaterial = UiKit.TitleGlow;
            UiKit.Image("Ornament", root, UiKit.FadeSide, UiKit.Alpha(UiKit.Gold, 0.7f), centre, new Vector2(0, 132), new Vector2(520, 2));
            UiKit.Image("Gem", root, UiKit.Diamond, UiKit.Gold, centre, new Vector2(0, 132), new Vector2(12, 12));
            place = UiKit.Text("Place", root, "", false, 30, UiKit.Ink, TextAlignmentOptions.Center, centre, new Vector2(0, 82), new Vector2(1500, 46), 1f);
            UiKit.Text("Keep", root, "You keep your cards, level and score. Only once a voyage", false, 22, UiKit.Muted, TextAlignmentOptions.Center, centre, new Vector2(0, 38), new Vector2(1500, 36), 1f);

            revive = BuildChoice(root, "REVIVE", UiKit.Gold, new Vector2(0, -56), new Vector2(460, 84), 34f, () => Answer(onRevive));
            end = BuildChoice(root, "END VOYAGE", UiKit.Muted, new Vector2(0, -156), new Vector2(340, 62), 22f, () => Answer(onEnd));
            Link(revive.button, end.button);
            Link(end.button, revive.button);
            canvas.enabled = false;
        }

        static void Link(Button from, Button to)
        {
            from.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = to, selectOnDown = to };
        }

        static Choice BuildChoice(Transform parent, string text, Color tone, Vector2 at, Vector2 size, float fontSize, UnityEngine.Events.UnityAction click)
        {
            Vector2 centre = new Vector2(0.5f, 0.5f);
            Choice c = new Choice { tone = tone };
            RectTransform root = UiKit.Rect(text, parent, centre, at, size);
            c.glow = UiKit.Image("Glow", root, UiKit.Glow, Color.clear, centre, Vector2.zero, size + new Vector2(180f, 120f));
            Image back = UiKit.Image("Back", root, UiKit.Pill, new Color(0.02f, 0.03f, 0.08f, 0.92f), centre, Vector2.zero, size, true, 0.6f);
            back.raycastTarget = true;
            c.edge = UiKit.Image("Edge", root, UiKit.OutlineThin, tone, centre, Vector2.zero, size, true, 0.5f);
            UiKit.Text("Label", root, text, true, fontSize, tone, TextAlignmentOptions.Center, centre, Vector2.zero, size, 5f);
            c.button = root.gameObject.AddComponent<Button>();
            c.button.transition = Selectable.Transition.None;   // (Light does it)
            c.button.targetGraphic = back;
            c.button.onClick.AddListener(click);
            c.view = root.gameObject.AddComponent<CardSlotView>();
            return c;
        }
    }
}
