// HarbourView: the harbour button on the main menu and the screen it opens.
//
// Three tabs:
//   UPGRADES       the three harbour wings (Lantern, Sails, Fortune) as columns of
//                  upgrade nodes, tier-locked by pearls invested (Harbour)
//   CAPTAIN'S LOG  one-off goals that pay pearls when claimed (VoyageLog)
//   TIDE PACT      the three vows and the Daily Voyage switch
//
// Built in code at runtime on its own overlay canvas with UiKit's sprites and
// the HUD's fonts, in the style of the card screen: a night-glass frame, gold
// ornaments, colour per wing, soft glows on the selected node.
//
// Mouse: hover + click. Keyboard: H opens, arrows + Enter, Q / E (or Tab)
// switch tabs, 1-3 vows and D daily on the pact tab, R refunds (press twice),
// Esc closes. Gamepad: X / Square opens, d-pad + A, LB / RB tabs, B closes.
// The menu screen underneath stops taking input while it is open.

using System.Collections.Generic;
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
        static readonly Color Pearl = new Color(0.95f, 0.9f, 1f);
        static readonly Color Ink = new Color(0.86f, 0.92f, 1f);
        static readonly Color Muted = new Color(0.56f, 0.64f, 0.78f);
        static readonly Color Coral = new Color(1f, 0.55f, 0.45f);
        static readonly Color Deep = new Color(0.02f, 0.03f, 0.07f, 0.92f);
        static readonly Color NodeColor = new Color(0.06f, 0.085f, 0.17f, 0.92f);
        static readonly Color NodeLocked = new Color(0.035f, 0.045f, 0.09f, 0.85f);
        static readonly Color[] WingColor = { new Color(1f, 0.8f, 0.45f), new Color(0.5f, 0.88f, 1f), new Color(0.96f, 0.64f, 0.92f) };
        static readonly string[] Roman = { "I", "II", "III", "IV", "V" };
        static readonly string[] TabNames = { "UPGRADES", "CAPTAIN'S LOG", "TIDE PACT" };

        const int LogRows = 12;

        class Node
        {
            public Harbour.Upgrade up;
            public RectTransform rt;
            public Button button;
            public Image aura, bg, edge, ring, chip, chipEdge, chipDot;
            public Image[] pips;
            public TextMeshProUGUI numeral, title, desc, cost;
            public Color costBase;
            public float punch, shake;
        }

        class LogRow
        {
            public VoyageLog.Goal goal;
            public RectTransform rt;
            public Button button;
            public CanvasGroup group;
            public Image aura, bg, edge, star, fill, chip, chipDot;
            public TextMeshProUGUI title, line, progress, reward;
            public float punch;
        }

        class Switch
        {
            public Button button;
            public Image aura, bg, edge, pill, emblem;
            public TextMeshProUGUI title, line, state;
        }

        Canvas canvas;
        GameObject corner, panelRoot, refundButton;
        RectTransform content, purseIcon, badge;
        CanvasGroup group;
        Image spot, cornerGlow, rankFill, logBadge, refundEdge;
        TextMeshProUGUI cornerSub, badgeText, pearlsText, rankText, rankNote, detail, hint, logSummary, pactNote, pactSummary, logBadgeText, refundText;
        readonly List<Node> nodes = new List<Node>();
        readonly List<Image> wingFill = new List<Image>();
        readonly List<TextMeshProUGUI> wingLevels = new List<TextMeshProUGUI>();
        readonly LogRow[] logRows = new LogRow[LogRows];
        readonly Switch[] vows = new Switch[3];
        Switch daily;
        GameObject[] tabRoots = new GameObject[3];
        Image[] tabBg = new Image[3], tabEdge = new Image[3];
        TextMeshProUGUI[] tabText = new TextMeshProUGUI[3];
        UIManager ui;
        bool open;
        int tab;
        float openTime, pursePunch, refundArmedUntil;
        GameObject lastSelected;

        public bool IsOpen { get { return open; } }

        void Awake() { Instance = this; }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnEnable() { Pearls.OnChanged += HandleChanged; VoyageLog.OnChanged += HandleChanged; }
        void OnDisable() { Pearls.OnChanged -= HandleChanged; VoyageLog.OnChanged -= HandleChanged; }
        void HandleChanged() { if (canvas != null) Refresh(); }

        // ------------------------------------------------------------------ update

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
                AnimateCorner();
                if ((k != null && k.hKey.wasPressedThisFrame) || (g != null && g.buttonWest.wasPressedThisFrame)) Open();
                return;
            }

            if ((k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame)) { Close(); return; }
            bool back = (k != null && (k.qKey.wasPressedThisFrame || (k.tabKey.wasPressedThisFrame && k.shiftKey.isPressed))) || (g != null && g.leftShoulder.wasPressedThisFrame);
            bool next = (k != null && (k.eKey.wasPressedThisFrame || (k.tabKey.wasPressedThisFrame && !k.shiftKey.isPressed))) || (g != null && g.rightShoulder.wasPressedThisFrame);
            if (back) SetTab((tab + 2) % 3, true);
            else if (next) SetTab((tab + 1) % 3, true);

            if (k != null && tab == 2)
            {
                for (int i = 0; i < 3; i++)
                    if (k[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) ToggleVow(i);
                if (k.dKey.wasPressedThisFrame) ToggleDaily();
            }
            if (k != null && tab == 0 && k.rKey.wasPressedThisFrame) Refund();

            Animate();
        }

        public void Open()
        {
            if (canvas == null) Build();
            open = true;
            openTime = Time.unscaledTime;
            panelRoot.SetActive(true);
            SetMenuInput(false);
            // Something waiting in the log: show it first.
            SetTab(VoyageLog.Claimable > 0 ? 1 : tab, false);
            Refresh();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayClick();
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            refundArmedUntil = 0f;
            panelRoot.SetActive(false);
            SetMenuInput(true);
            if (ui != null && ui.menuFirst != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(ui.menuFirst.gameObject);
            Refresh();
        }

        void SetMenuInput(bool on)
        {
            if (ui == null || ui.menuScreen == null) return;
            ui.menuScreen.interactable = on;
            ui.menuScreen.blocksRaycasts = on;
        }

        void SetTab(int index, bool sound)
        {
            tab = Mathf.Clamp(index, 0, 2);
            for (int i = 0; i < 3; i++)
            {
                bool on = i == tab;
                tabRoots[i].SetActive(on);
                tabBg[i].color = on ? new Color(Gold.r, Gold.g, Gold.b, 0.92f) : new Color(0.02f, 0.03f, 0.08f, 0.7f);
                tabEdge[i].color = UiKit.Alpha(Gold, on ? 0f : 0.35f);
                tabText[i].color = on ? new Color(0.06f, 0.05f, 0.1f) : Muted;
            }
            refundButton.SetActive(tab == 0);
            refundArmedUntil = 0f;
            UpdateHint();
            SelectFirst();
            lastSelected = null;
            if (sound && AudioManager.Instance != null) AudioManager.Instance.PlayClick();
        }

        void SelectFirst()
        {
            if (EventSystem.current == null) return;
            GameObject first = null;
            if (tab == 0) first = nodes.Count > 0 ? nodes[0].button.gameObject : null;
            else if (tab == 1) first = logRows[0] != null && logRows[0].rt.gameObject.activeSelf ? logRows[0].button.gameObject : null;
            else first = vows[0].button.gameObject;
            EventSystem.current.SetSelectedGameObject(first);
        }

        void UpdateHint()
        {
            string tabs = Gamepad.current != null ? "LB / RB" : "Q / E";
            if (tab == 0) hint.text = Kb(tabs) + " tabs     " + Kb("ENTER") + " buy     " + Kb("R") + " refund all     " + Kb("ESC") + " leave";
            else if (tab == 1) hint.text = Kb(tabs) + " tabs     " + Kb("ENTER") + " claim     " + Kb("ESC") + " leave";
            else hint.text = Kb(tabs) + " tabs     " + Kb("1  2  3") + " vows     " + Kb("D") + " daily voyage     " + Kb("ESC") + " leave";
        }

        static string Kb(string k) { return "<color=#FFD27A>" + k + "</color>"; }

        // ------------------------------------------------------------------ actions

        void Buy(Node n)
        {
            if (!open) return;
            bool bought = Harbour.Buy(n.up);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayClick();
            if (bought) { n.punch = 1f; pursePunch = 1f; refundArmedUntil = 0f; Refresh(); }
            else n.shake = 1f;
        }

        void Claim(LogRow r)
        {
            if (!open || r.goal == null) return;
            int got = VoyageLog.Claim(r.goal);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayClick();
            if (got > 0) { pursePunch = 1f; r.punch = 1f; }
        }

        void ToggleVow(int index)
        {
            if (!open) return;
            TidePact.Toggle(TidePact.All[index]);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayClick();
            Refresh();
        }

        void ToggleDaily()
        {
            if (!open) return;
            DailyVoyage.Enabled = !DailyVoyage.Enabled;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayClick();
            Refresh();
        }

        void Refund()
        {
            if (!open || Harbour.Invested <= 0) return;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayClick();
            if (Time.unscaledTime > refundArmedUntil) { refundArmedUntil = Time.unscaledTime + 3f; Refresh(); return; }
            refundArmedUntil = 0f;
            Harbour.RefundAll();
            pursePunch = 1f;
            Refresh();
        }

        // ------------------------------------------------------------------ refresh

        void Refresh()
        {
            if (canvas == null) return;
            int total = Pearls.Total, invested = Harbour.Invested, rank = Harbour.Rank, pact = TidePact.Level;
            int ready = Harbour.Affordable + VoyageLog.Claimable;

            // Corner button.
            string setup = (DailyVoyage.Enabled ? "  <color=#FFD27A>DAILY</color>" : "") + (pact > 0 ? "  <color=#FF8C73>PACT " + pact + "</color>" : "");
            cornerSub.text = total + (total == 1 ? " pearl" : " pearls") + setup;
            badge.gameObject.SetActive(ready > 0);
            badgeText.text = ready.ToString();

            // Header.
            pearlsText.text = total.ToString();
            rankText.text = Harbour.RankNames[rank - 1].ToUpper() + "   <color=#8FA3C7>·   RANK " + Roman[rank - 1] + "</color>";
            int gateTop = Harbour.TierGate[Harbour.TierGate.Length - 1], all = Harbour.TotalCost;
            if (invested < gateTop)
            {
                int nextGate = Harbour.TierGate[rank];
                rankFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(8f, 760f * invested / gateTop), 8f);
                rankNote.text = invested + " pearls invested   <color=#8FA3C7>·</color>   <color=#F2E6FF>" + (nextGate - invested) + " more</color> opens tier " + Roman[rank];
            }
            else
            {
                rankFill.rectTransform.sizeDelta = new Vector2(760f, 8f);
                rankNote.text = invested >= all ? "<color=#FFD27A>HARBOUR MASTER</color>   every upgrade is yours"
                                                : "Every tier is open   <color=#8FA3C7>·</color>   " + invested + " / " + all + " toward Harbour Master";
            }

            // Upgrades.
            int[] levels = new int[3], maxes = new int[3];
            foreach (Node n in nodes) RefreshNode(n, total, levels, maxes);
            for (int w = 0; w < 3; w++)
            {
                wingLevels[w].text = levels[w] + " / " + maxes[w];
                wingFill[w].rectTransform.sizeDelta = new Vector2(Mathf.Max(6f, 470f * levels[w] / Mathf.Max(1, maxes[w])), 4f);
            }
            bool armed = Time.unscaledTime < refundArmedUntil;
            refundText.text = armed ? "CONFIRM REFUND" : "REFUND ALL";
            refundText.color = armed ? Coral : (invested > 0 ? Muted : UiKit.Alpha(Muted, 0.4f));
            refundEdge.color = UiKit.Alpha(armed ? Coral : Muted, armed ? 0.8f : 0.3f);

            // Captain's log: claimable first, then the nearest unfinished goals, then the claimed ones.
            List<VoyageLog.Goal> order = new List<VoyageLog.Goal>();
            foreach (VoyageLog.Goal g in VoyageLog.All) if (VoyageLog.CanClaim(g)) order.Add(g);
            foreach (VoyageLog.Goal g in VoyageLog.All) if (!VoyageLog.IsDone(g)) order.Add(g);
            foreach (VoyageLog.Goal g in VoyageLog.All) if (VoyageLog.IsClaimed(g)) order.Add(g);
            for (int i = 0; i < logRows.Length; i++)
            {
                LogRow r = logRows[i];
                r.goal = i < order.Count ? order[i] : null;
                r.rt.gameObject.SetActive(r.goal != null);
                if (r.goal != null) RefreshLogRow(r);
            }
            int claimable = VoyageLog.Claimable;
            logSummary.text = VoyageLog.ClaimedCount + " of " + VoyageLog.All.Length + " entries logged   <color=#8FA3C7>·</color>   every goal pays pearls once"
                              + (claimable > 0 ? "   <color=#FFD27A>·   " + claimable + " ready to claim</color>" : "");
            logBadge.gameObject.SetActive(claimable > 0);
            logBadgeText.text = claimable.ToString();

            // Tide pact + daily.
            for (int i = 0; i < 3; i++)
            {
                TidePact.Vow v = TidePact.All[i];
                bool on = TidePact.IsOn(v);
                Switch t = vows[i];
                t.title.text = v.name.ToUpper();
                t.line.text = v.line;
                t.state.text = on ? "SWORN" : "UNSWORN";
                t.state.color = on ? new Color(0.1f, 0.03f, 0.03f) : Muted;
                t.pill.color = on ? Coral : new Color(0.02f, 0.03f, 0.07f, 0.9f);
                t.emblem.color = on ? Coral : UiKit.Alpha(Muted, 0.6f);
                t.title.color = on ? Coral : Ink;
            }
            pactSummary.text = pact == 0 ? "<color=#8FA3C7>No vows sworn   ·   a gentle sea</color>"
                                         : "PACT " + pact + "   <color=#8FA3C7>·</color>   score ×" + (1f + TidePact.RewardPerVow * pact).ToString("0.##") + "   <color=#8FA3C7>·</color>   pearls ×" + (1f + TidePact.RewardPerVow * pact).ToString("0.##");
            bool d = DailyVoyage.Enabled;
            daily.title.text = "DAILY VOYAGE" + (d ? "   <size=70%><color=#8FA3C7>" + DailyVoyage.Label(DailyVoyage.TodaySeed) + "</color></size>" : "");
            daily.line.text = "Today's sea, the same for everyone. Harbour upgrades rest; vows still count.";
            daily.state.text = d ? "ON" : "OFF";
            daily.state.color = d ? new Color(0.1f, 0.07f, 0.02f) : Muted;
            daily.pill.color = d ? Gold : new Color(0.02f, 0.03f, 0.07f, 0.9f);
            daily.emblem.color = d ? Gold : UiKit.Alpha(Muted, 0.6f);
            daily.title.color = d ? Gold : Ink;

            lastSelected = null;   // detail line rebuilds
        }

        void RefreshNode(Node n, int total, int[] levels, int[] maxes)
        {
            Harbour.Upgrade u = n.up;
            int w = (int)u.wing, level = Harbour.Level(u), cost = Harbour.NextCost(u);
            bool isOpen = Harbour.IsOpen(u);
            Color wing = WingColor[w];
            levels[w] += level;
            maxes[w] += u.MaxLevel;

            n.title.text = u.name;
            n.title.color = isOpen ? (level > 0 ? wing : Ink) : UiKit.Alpha(Muted, 0.7f);
            n.desc.text = u.describe(Mathf.Clamp(level + (cost >= 0 ? 1 : 0), 1, u.MaxLevel));
            n.desc.color = isOpen ? UiKit.Alpha(Ink, 0.78f) : UiKit.Alpha(Muted, 0.55f);
            n.ring.color = UiKit.Alpha(wing, isOpen ? (level > 0 ? 1f : 0.55f) : 0.2f);
            if (n.numeral != null) n.numeral.color = isOpen ? wing : UiKit.Alpha(Muted, 0.5f);
            for (int i = 0; i < n.pips.Length; i++)
                n.pips[i].color = i < level ? wing : UiKit.Alpha(Muted, isOpen ? 0.35f : 0.18f);

            if (cost < 0)
            {
                n.cost.text = "MAX";
                n.cost.color = wing;
                n.chipDot.enabled = false;
                n.chipEdge.color = UiKit.Alpha(wing, 0.6f);
            }
            else if (!isOpen)
            {
                n.cost.text = "<size=75%>RANK " + Roman[u.tier - 1] + "</size>";
                n.cost.color = UiKit.Alpha(Muted, 0.7f);
                n.chipDot.enabled = false;
                n.chipEdge.color = UiKit.Alpha(Muted, 0.2f);
            }
            else
            {
                bool afford = total >= cost;
                n.cost.text = cost.ToString();
                n.cost.color = afford ? Pearl : UiKit.Alpha(Muted, 0.8f);
                n.chipDot.enabled = true;
                n.chipDot.color = afford ? Pearl : UiKit.Alpha(Muted, 0.6f);
                n.chipEdge.color = UiKit.Alpha(Pearl, afford ? 0.7f : 0.18f);
            }
            n.costBase = n.cost.color;
        }

        void RefreshLogRow(LogRow r)
        {
            VoyageLog.Goal g = r.goal;
            bool claimable = VoyageLog.CanClaim(g), claimed = VoyageLog.IsClaimed(g);
            int p = VoyageLog.Progress(g);
            r.title.text = g.title;
            r.line.text = g.line;
            r.group.alpha = claimed ? 0.45f : 1f;
            r.title.color = claimable ? Gold : Ink;
            r.star.color = claimable ? Gold : claimed ? Pearl : UiKit.Alpha(Muted, 0.45f);
            r.progress.text = claimed ? "" : p + " / " + g.target;
            r.fill.rectTransform.sizeDelta = new Vector2(Mathf.Max(4f, 180f * p / Mathf.Max(1, g.target)), 6f);
            r.fill.color = claimable ? Gold : UiKit.Alpha(Pearl, 0.75f);
            r.fill.transform.parent.gameObject.SetActive(!claimed);
            if (claimable)
            {
                r.reward.text = "CLAIM  +" + g.reward;
                r.reward.color = new Color(0.08f, 0.06f, 0.1f);
                r.chip.color = Gold;
                r.chipDot.enabled = false;
            }
            else if (claimed)
            {
                r.reward.text = "LOGGED";
                r.reward.color = Muted;
                r.chip.color = new Color(0.02f, 0.03f, 0.07f, 0.6f);
                r.chipDot.enabled = false;
            }
            else
            {
                r.reward.text = "+" + g.reward;
                r.reward.color = Pearl;
                r.chip.color = new Color(0.02f, 0.03f, 0.07f, 0.9f);
                r.chipDot.enabled = true;
            }
        }

        // ------------------------------------------------------------------ animation

        void AnimateCorner()
        {
            float t = Time.unscaledTime;
            cornerGlow.color = UiKit.Alpha(Gold, 0.07f + 0.04f * Mathf.Sin(t * 1.6f));
            if (badge.gameObject.activeSelf)
            {
                float s = 1f + 0.08f * Mathf.Max(0f, Mathf.Sin(t * 3.2f));
                badge.localScale = new Vector3(s, s, 1f);
            }
        }

        void Animate()
        {
            float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;

            // Opening: fade in and settle.
            float o = UiKit.EaseOut((t - openTime) / 0.3f);
            group.alpha = o;
            // Fit the frame on narrow or short screens (4:3, small windows).
            Vector2 room = ((RectTransform)canvas.transform).rect.size;
            float fit = Mathf.Min(1f, room.x / 1800f, room.y / 1040f);
            content.localScale = new Vector3(fit, fit, 1f);
            content.anchoredPosition = new Vector2(0f, -24f * (1f - o));
            spot.color = UiKit.Alpha(Gold, 0.07f + 0.025f * Mathf.Sin(t * 0.9f));

            pursePunch = Mathf.MoveTowards(pursePunch, 0f, dt * 3f);
            float ps = 1f + 0.35f * pursePunch * pursePunch;
            purseIcon.localScale = new Vector3(ps, ps, 1f);

            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3f);

            foreach (Node n in nodes)
            {
                bool sel = n.button.gameObject == selected, isOpen = Harbour.IsOpen(n.up);
                Color wing = WingColor[(int)n.up.wing];
                n.bg.color = sel ? Color.Lerp(isOpen ? NodeColor : NodeLocked, new Color(wing.r * 0.3f, wing.g * 0.3f, wing.b * 0.35f, 0.95f), 0.5f) : (isOpen ? NodeColor : NodeLocked);
                n.edge.color = UiKit.Alpha(wing, sel ? 0.95f : (isOpen ? 0.22f : 0.08f));
                n.aura.color = UiKit.Alpha(wing, sel ? 0.13f + 0.05f * pulse : 0f);
                n.punch = Mathf.MoveTowards(n.punch, 0f, dt * 4f);
                n.shake = Mathf.MoveTowards(n.shake, 0f, dt * 3f);
                float s = 1f + 0.06f * Mathf.Sin(n.punch * Mathf.PI) + (sel ? 0.015f : 0f);
                n.rt.localScale = new Vector3(s, s, 1f);
                n.chip.rectTransform.anchoredPosition = new Vector2(-14f + Mathf.Sin(n.shake * 40f) * 6f * n.shake, -14f);
                n.cost.color = Color.Lerp(n.costBase, Coral, n.shake);
            }

            foreach (LogRow r in logRows)
            {
                if (r == null || r.goal == null) continue;
                bool sel = r.button.gameObject == selected, claimable = VoyageLog.CanClaim(r.goal);
                r.bg.color = sel ? new Color(0.1f, 0.12f, 0.24f, 0.95f) : NodeColor;
                r.edge.color = claimable ? UiKit.Alpha(Gold, 0.55f + 0.4f * pulse) : UiKit.Alpha(Gold, sel ? 0.8f : 0.14f);
                r.aura.color = UiKit.Alpha(Gold, claimable ? 0.06f + 0.08f * pulse : (sel ? 0.08f : 0f));
                r.punch = Mathf.MoveTowards(r.punch, 0f, dt * 4f);
                float s = 1f + 0.05f * Mathf.Sin(r.punch * Mathf.PI) + (sel ? 0.01f : 0f);
                r.rt.localScale = new Vector3(s, s, 1f);
            }

            for (int i = 0; i < 3; i++) AnimateToggle(vows[i], TidePact.IsOn(TidePact.All[i]), Coral, selected, pulse);
            AnimateToggle(daily, DailyVoyage.Enabled, Gold, selected, pulse);

            if (refundArmedUntil > 0f && t > refundArmedUntil) { refundArmedUntil = 0f; Refresh(); }
            if (selected != lastSelected) { lastSelected = selected; UpdateDetail(selected); }
        }

        void AnimateToggle(Switch tg, bool on, Color c, GameObject selected, float pulse)
        {
            bool sel = tg.button.gameObject == selected;
            tg.bg.color = on ? new Color(c.r * 0.24f, c.g * 0.12f, c.b * 0.12f + 0.04f, 0.95f) : (sel ? new Color(0.09f, 0.11f, 0.22f, 0.95f) : NodeColor);
            tg.edge.color = UiKit.Alpha(c, sel ? 0.95f : (on ? 0.55f : 0.16f));
            tg.aura.color = UiKit.Alpha(c, (on ? 0.08f : 0f) + (sel ? 0.06f + 0.05f * pulse : 0f));
            float s = sel ? 1.015f : 1f;
            tg.button.transform.localScale = new Vector3(s, s, 1f);
        }

        void UpdateDetail(GameObject selected)
        {
            detail.text = "";
            if (selected == null) return;
            foreach (Node n in nodes)
            {
                if (n.button.gameObject != selected) continue;
                Harbour.Upgrade u = n.up;
                int level = Harbour.Level(u), cost = Harbour.NextCost(u);
                string head = "<color=#" + ColorUtility.ToHtmlStringRGB(WingColor[(int)u.wing]) + ">" + u.name.ToUpper() + "</color>   <color=#8FA3C7>" + level + " / " + u.MaxLevel + "</color>   ";
                if (!Harbour.IsOpen(u))
                    detail.text = head + "<color=#8FA3C7>Opens once " + Harbour.TierGate[u.tier - 1] + " pearls are invested in the harbour (" + Harbour.Invested + " so far)</color>";
                else if (cost < 0)
                    detail.text = head + u.describe(level) + "   <color=#8FA3C7>·  complete</color>";
                else if (level == 0)
                    detail.text = head + u.describe(1) + "   <color=#8FA3C7>·</color>   <color=#F2E6FF>" + cost + " pearls</color>";
                else
                    detail.text = head + u.describe(level) + "  <color=#FFD27A>→</color>  " + u.describe(level + 1) + "   <color=#8FA3C7>·</color>   <color=#F2E6FF>" + cost + " pearls</color>";
                return;
            }
            foreach (LogRow r in logRows)
            {
                if (r == null || r.goal == null || r.button.gameObject != selected) continue;
                VoyageLog.Goal g = r.goal;
                detail.text = "<color=#FFD27A>" + g.title.ToUpper() + "</color>   " + g.line + "   <color=#8FA3C7>·</color>   "
                              + (VoyageLog.IsClaimed(g) ? "<color=#8FA3C7>logged</color>" : VoyageLog.CanClaim(g) ? "<color=#FFD27A>ready: +" + g.reward + " pearls</color>" : "<color=#F2E6FF>pays " + g.reward + " pearls</color>");
                return;
            }
        }

        // ------------------------------------------------------------------ building

        static readonly Vector2 C = new Vector2(0.5f, 0.5f), L = new Vector2(0f, 0.5f), R = new Vector2(1f, 0.5f);

        void Build()
        {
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

            BuildCorner(go.transform);

            panelRoot = UiKit.Stretch("Harbour Panel", go.transform).gameObject;
            group = panelRoot.AddComponent<CanvasGroup>();
            Image dim = panelRoot.AddComponent<Image>();
            dim.color = new Color(0.005f, 0.01f, 0.03f, 0.8f);
            UiKit.Image("Shade Top", panelRoot.transform, UiKit.FadeDown, new Color(0f, 0.01f, 0.04f, 0.6f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(4000, 420));
            UiKit.Image("Shade Bottom", panelRoot.transform, UiKit.FadeUp, new Color(0f, 0.01f, 0.04f, 0.6f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000, 360));

            content = UiKit.Rect("Content", panelRoot.transform, C, Vector2.zero, new Vector2(1760, 1000));
            spot = UiKit.Image("Spot", content, UiKit.Glow, UiKit.Alpha(Gold, 0.08f), C, new Vector2(0, 420), new Vector2(1500, 560));
            Image frame = UiKit.Image("Frame", content, UiKit.Rounded, new Color(0.02f, 0.03f, 0.075f, 0.94f), C, Vector2.zero, new Vector2(1760, 1000), true);
            frame.raycastTarget = true;
            UiKit.Image("Frame Edge", content, UiKit.Outline, UiKit.Alpha(Gold, 0.3f), C, Vector2.zero, new Vector2(1760, 1000), true);
            UiKit.Image("Frame Inner", content, UiKit.OutlineThin, UiKit.Alpha(Gold, 0.1f), C, Vector2.zero, new Vector2(1736, 976), true);

            BuildHeader();
            BuildTabs();
            tabRoots[0] = UiKit.Rect("Upgrades", content, C, Vector2.zero, new Vector2(1760, 1000)).gameObject;
            tabRoots[1] = UiKit.Rect("Log", content, C, Vector2.zero, new Vector2(1760, 1000)).gameObject;
            tabRoots[2] = UiKit.Rect("Pact", content, C, Vector2.zero, new Vector2(1760, 1000)).gameObject;
            BuildUpgrades(tabRoots[0].transform);
            BuildLog(tabRoots[1].transform);
            BuildPact(tabRoots[2].transform);
            BuildFooter();

            panelRoot.SetActive(false);
            SetTab(0, false);
            Refresh();
        }

        void BuildCorner(Transform parent)
        {
            Vector2 topRight = new Vector2(1f, 1f);
            RectTransform rt = UiKit.Rect("Harbour Button", parent, topRight, new Vector2(-40, -40), new Vector2(340, 112));
            corner = rt.gameObject;
            cornerGlow = UiKit.Image("Glow", rt, UiKit.Glow, UiKit.Alpha(Gold, 0.08f), C, Vector2.zero, new Vector2(520, 260));
            Image bg = UiKit.Image("Back", rt, UiKit.Rounded, new Color(0.02f, 0.03f, 0.08f, 0.8f), C, Vector2.zero, new Vector2(340, 112), true);
            bg.raycastTarget = true;
            UiKit.Image("Edge", rt, UiKit.OutlineThin, UiKit.Alpha(Gold, 0.5f), C, Vector2.zero, new Vector2(340, 112), true);
            Button button = corner.AddComponent<Button>();
            button.targetGraphic = bg;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(Open);

            UiKit.Image("Emblem Glow", rt, UiKit.Glow, UiKit.Alpha(Gold, 0.25f), L, new Vector2(2, 0), new Vector2(104, 104));
            UiKit.Image("Emblem Ring", rt, UiKit.RingThin, UiKit.Alpha(Gold, 0.8f), L, new Vector2(22, 0), new Vector2(62, 62));
            UiKit.Image("Emblem", rt, UiKit.Star5, Gold, L, new Vector2(36, 1), new Vector2(34, 34));
            TextMeshProUGUI title = UiKit.Text("Title", rt, "HARBOUR", true, 30, Gold, TextAlignmentOptions.Left, L, new Vector2(102, 16), new Vector2(200, 38), 6f);
            UiKit.Shadow(title);
            UiKit.Image("Pearl", rt, UiKit.Circle, Pearl, L, new Vector2(104, -18), new Vector2(14, 14));
            cornerSub = UiKit.Text("Sub", rt, "", false, 21, Pearl, TextAlignmentOptions.Left, L, new Vector2(126, -18), new Vector2(200, 30));
            cornerSub.textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.Text("Key", rt, Gamepad.current != null ? "X" : "H", true, 18, UiKit.Alpha(Muted, 0.8f), TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(-14, -10), new Vector2(60, 26));

            badge = UiKit.Rect("Badge", rt, new Vector2(0f, 1f), new Vector2(-12, 12), new Vector2(36, 36));
            UiKit.Image("Glow", badge, UiKit.Glow, UiKit.Alpha(Gold, 0.6f), C, Vector2.zero, new Vector2(80, 80));
            UiKit.Image("Dot", badge, UiKit.Circle, Gold, C, Vector2.zero, new Vector2(36, 36));
            badgeText = UiKit.Text("Count", badge, "", true, 20, new Color(0.08f, 0.06f, 0.1f), TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(36, 36));
        }

        void BuildHeader()
        {
            TextMeshProUGUI title = UiKit.Text("Heading", content, "THE HARBOUR", true, 60, Gold, TextAlignmentOptions.Center, C, new Vector2(0, 436), new Vector2(900, 80), 14f);
            if (UiKit.TitleGlow != null) title.fontSharedMaterial = UiKit.TitleGlow;
            UiKit.Image("Ornament L", content, UiKit.FadeSide, UiKit.Alpha(Gold, 0.6f), C, new Vector2(-370, 436), new Vector2(240, 2));
            UiKit.Image("Ornament R", content, UiKit.FadeSide, UiKit.Alpha(Gold, 0.6f), C, new Vector2(370, 436), new Vector2(240, 2));
            UiKit.Image("Gem L", content, UiKit.Diamond, Gold, C, new Vector2(-240, 436), new Vector2(12, 12));
            UiKit.Image("Gem R", content, UiKit.Diamond, Gold, C, new Vector2(240, 436), new Vector2(12, 12));
            rankText = UiKit.Text("Rank", content, "", true, 22, UiKit.Alpha(Gold, 0.85f), TextAlignmentOptions.Center, C, new Vector2(0, 386), new Vector2(900, 32), 5f);

            // Rank bar with a gem at each tier gate.
            RectTransform track = UiKit.Image("Rank Track", content, UiKit.Pill, new Color(0.01f, 0.02f, 0.05f, 0.9f), C, new Vector2(0, 350), new Vector2(760, 8), true, 4f).rectTransform;
            rankFill = UiKit.Image("Fill", track, UiKit.Pill, Gold, L, Vector2.zero, new Vector2(8, 8), true, 4f);
            int top = Harbour.TierGate[Harbour.TierGate.Length - 1];
            for (int t = 1; t < Harbour.TierGate.Length; t++)
            {
                float x = 760f * Harbour.TierGate[t] / top;
                UiKit.Image("Gate " + (t + 1), track, UiKit.Diamond, Gold, L, new Vector2(x - 8, 0), new Vector2(16, 16));
                UiKit.Text("Gate Label " + (t + 1), track, Roman[t], true, 14, UiKit.Alpha(Gold, 0.7f), TextAlignmentOptions.Center, L, new Vector2(x - 20, 18), new Vector2(40, 20));
            }
            rankNote = UiKit.Text("Rank Note", content, "", false, 19, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 322), new Vector2(1000, 28));

            // Purse.
            purseIcon = UiKit.Rect("Purse Icon", content, C, new Vector2(612, 438), new Vector2(40, 40));
            UiKit.Image("Glow", purseIcon, UiKit.Glow, UiKit.Alpha(Pearl, 0.45f), C, Vector2.zero, new Vector2(100, 100));
            UiKit.Image("Pearl", purseIcon, UiKit.Circle, Pearl, C, Vector2.zero, new Vector2(40, 40));
            UiKit.Image("Shine", purseIcon, UiKit.Circle, new Color(1f, 1f, 1f, 0.9f), C, new Vector2(-8, 8), new Vector2(11, 11));
            pearlsText = UiKit.Text("Pearls", content, "", true, 42, Pearl, TextAlignmentOptions.Left, C, new Vector2(746, 440), new Vector2(220, 56));
            UiKit.Shadow(pearlsText);
            UiKit.Text("Pearls Caption", content, "PEARLS", true, 15, Muted, TextAlignmentOptions.Left, C, new Vector2(746, 404), new Vector2(220, 22), 4f);

            // Close.
            RectTransform close = UiKit.Rect("Close", content, C, new Vector2(-820, 446), new Vector2(52, 52));
            Image closeBg = UiKit.Image("Back", close, UiKit.Circle, new Color(0.02f, 0.03f, 0.08f, 0.9f), C, Vector2.zero, new Vector2(52, 52));
            closeBg.raycastTarget = true;
            UiKit.Image("Ring", close, UiKit.RingThin, UiKit.Alpha(Gold, 0.5f), C, Vector2.zero, new Vector2(52, 52));
            UiKit.Text("X", close, "×", true, 34, Ink, TextAlignmentOptions.Center, C, new Vector2(0, 2), new Vector2(52, 52));
            Button b = close.gameObject.AddComponent<Button>();
            b.targetGraphic = closeBg;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(Close);
        }

        void BuildTabs()
        {
            for (int i = 0; i < 3; i++)
            {
                int captured = i;
                RectTransform rt = UiKit.Rect("Tab " + TabNames[i], content, C, new Vector2((i - 1) * 300, 268), new Vector2(276, 50));
                tabBg[i] = UiKit.Image("Back", rt, UiKit.Pill, Gold, C, Vector2.zero, new Vector2(276, 50), true, 1.2f);
                tabBg[i].raycastTarget = true;
                tabEdge[i] = UiKit.Image("Edge", rt, UiKit.OutlineThin, UiKit.Alpha(Gold, 0.35f), C, Vector2.zero, new Vector2(276, 50), true, 0.9f);
                tabText[i] = UiKit.Text("Label", rt, TabNames[i], true, 20, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(260, 44), 5f);
                Button b = rt.gameObject.AddComponent<Button>();
                b.targetGraphic = tabBg[i];
                b.transition = Selectable.Transition.None;
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => SetTab(captured, true));
                if (i == 1)
                {
                    RectTransform badgeRt = UiKit.Rect("Badge", rt, new Vector2(1f, 1f), new Vector2(8, 10), new Vector2(30, 30));
                    logBadge = UiKit.Image("Dot", badgeRt, UiKit.Circle, Coral, C, Vector2.zero, new Vector2(30, 30));
                    logBadgeText = UiKit.Text("Count", logBadge.rectTransform, "", true, 17, new Color(0.1f, 0.03f, 0.03f), TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(30, 30));
                }
            }
        }

        void BuildUpgrades(Transform root)
        {
            Sprite[] emblems = { UiKit.Sparkle, UiKit.Leaf, UiKit.Crescent };
            for (int w = 0; w < 3; w++)
            {
                Color wing = WingColor[w];
                RectTransform col = UiKit.Rect(Harbour.WingNames[w], root, C, new Vector2((w - 1) * 574, -88), new Vector2(548, 640));
                UiKit.Image("Back", col, UiKit.Rounded, new Color(0.03f, 0.045f, 0.1f, 0.9f), C, Vector2.zero, new Vector2(548, 640), true);
                UiKit.Image("Wash", col, UiKit.FadeDown, UiKit.Alpha(wing, 0.12f), new Vector2(0.5f, 1f), new Vector2(0, -6), new Vector2(520, 150));
                UiKit.Image("Edge", col, UiKit.OutlineThin, UiKit.Alpha(wing, 0.3f), C, Vector2.zero, new Vector2(548, 640), true);

                UiKit.Image("Emblem Glow", col, UiKit.Glow, UiKit.Alpha(wing, 0.3f), C, new Vector2(-222, 272), new Vector2(120, 120));
                UiKit.Image("Emblem Ring", col, UiKit.RingThin, UiKit.Alpha(wing, 0.8f), C, new Vector2(-222, 272), new Vector2(64, 64));
                UiKit.Image("Emblem", col, emblems[w], wing, C, new Vector2(-222, 272), new Vector2(34, 34));
                TextMeshProUGUI name = UiKit.Text("Name", col, Harbour.WingNames[w].ToUpper(), true, 32, wing, TextAlignmentOptions.Left, C, new Vector2(-12, 286), new Vector2(340, 40), 7f);
                UiKit.Shadow(name);
                UiKit.Text("Line", col, Harbour.WingLines[w], false, 19, Muted, TextAlignmentOptions.Left, C, new Vector2(-12, 254), new Vector2(340, 28));
                wingLevels.Add(UiKit.Text("Levels", col, "", true, 18, UiKit.Alpha(wing, 0.85f), TextAlignmentOptions.Right, C, new Vector2(196, 284), new Vector2(120, 28), 2f));
                RectTransform bar = UiKit.Image("Bar", col, UiKit.Pill, new Color(0.01f, 0.02f, 0.05f, 0.9f), C, new Vector2(0, 226), new Vector2(470, 4), true, 8f).rectTransform;
                wingFill.Add(UiKit.Image("Fill", bar, UiKit.Pill, wing, L, Vector2.zero, new Vector2(6, 4), true, 8f));

                int row = 0;
                foreach (Harbour.Upgrade u in Harbour.All)
                {
                    if ((int)u.wing != w) continue;
                    nodes.Add(BuildNode(col, u, new Vector2(0, 176 - row * 88)));
                    row++;
                }
            }
        }

        Node BuildNode(Transform parent, Harbour.Upgrade u, Vector2 position)
        {
            Node n = new Node { up = u };
            Color wing = WingColor[(int)u.wing];
            Vector2 size = new Vector2(516, 80);
            n.rt = UiKit.Rect(u.name, parent, C, position, size);
            n.aura = UiKit.Image("Aura", n.rt, UiKit.Glow, Color.clear, C, Vector2.zero, new Vector2(640, 190));
            n.bg = UiKit.Image("Back", n.rt, UiKit.Rounded, NodeColor, C, Vector2.zero, size, true, 1.6f);
            n.bg.raycastTarget = true;
            n.edge = UiKit.Image("Edge", n.rt, UiKit.OutlineThin, UiKit.Alpha(wing, 0.22f), C, Vector2.zero, size, true, 1.1f);

            // Medallion: tier numeral, or a star for the capstone.
            UiKit.Image("Medal", n.rt, UiKit.Circle, Deep, L, new Vector2(14, 0), new Vector2(54, 54));
            n.ring = UiKit.Image("Ring", n.rt, u.tier == 4 ? UiKit.RingMid : UiKit.RingThin, wing, L, new Vector2(14, 0), new Vector2(54, 54));
            if (u.tier == 4) UiKit.Image("Star", n.rt, UiKit.Star5, wing, L, new Vector2(27, 1), new Vector2(28, 28));
            else n.numeral = UiKit.Text("Tier", n.rt, Roman[u.tier - 1], true, 20, wing, TextAlignmentOptions.Center, L, new Vector2(14, 1), new Vector2(54, 54));

            n.title = UiKit.Text("Title", n.rt, u.name, true, 24, Ink, TextAlignmentOptions.Left, L, new Vector2(82, 14), new Vector2(300, 32), 1f);
            n.title.textWrappingMode = TextWrappingModes.NoWrap;
            n.desc = UiKit.Text("Line", n.rt, "", false, 18, Ink, TextAlignmentOptions.Left, L, new Vector2(82, -15), new Vector2(300, 28));
            n.desc.textWrappingMode = TextWrappingModes.NoWrap;
            n.desc.enableAutoSizing = true;
            n.desc.fontSizeMin = 13f;
            n.desc.fontSizeMax = 18f;

            // Level pips (top right), then the price chip under them.
            n.pips = new Image[u.MaxLevel];
            for (int i = 0; i < u.MaxLevel; i++)
                n.pips[i] = UiKit.Image("Pip " + (i + 1), n.rt, UiKit.Diamond, wing, R, new Vector2(-18 - (u.MaxLevel - 1 - i) * 16, 18), new Vector2(11, 11));
            n.chip = UiKit.Image("Chip", n.rt, UiKit.Pill, new Color(0.02f, 0.03f, 0.07f, 0.9f), R, new Vector2(-14, -14), new Vector2(104, 32), true, 1.8f);
            n.chipEdge = UiKit.Image("Edge", n.chip.rectTransform, UiKit.OutlineThin, UiKit.Alpha(Pearl, 0.6f), C, Vector2.zero, new Vector2(104, 32), true, 1.4f);
            n.chipDot = UiKit.Image("Pearl", n.chip.rectTransform, UiKit.Circle, Pearl, L, new Vector2(14, 0), new Vector2(13, 13));
            n.cost = UiKit.Text("Cost", n.chip.rectTransform, "", true, 20, Pearl, TextAlignmentOptions.Right, R, new Vector2(-12, 1), new Vector2(84, 30));

            n.button = n.rt.gameObject.AddComponent<Button>();
            n.button.transition = Selectable.Transition.None;
            n.button.targetGraphic = n.bg;
            n.button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            n.button.onClick.AddListener(() => Buy(n));
            n.rt.gameObject.AddComponent<HoverSelect>();
            return n;
        }

        void BuildLog(Transform root)
        {
            logSummary = UiKit.Text("Summary", root, "", false, 20, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 214), new Vector2(1400, 30));
            for (int i = 0; i < LogRows; i++)
            {
                int column = i / 6, row = i % 6;
                logRows[i] = BuildLogRow(root, new Vector2(column == 0 ? -432 : 432, 158 - row * 92));
            }
        }

        LogRow BuildLogRow(Transform parent, Vector2 position)
        {
            LogRow r = new LogRow();
            Vector2 size = new Vector2(840, 82);
            r.rt = UiKit.Rect("Goal", parent, C, position, size);
            r.group = r.rt.gameObject.AddComponent<CanvasGroup>();
            r.aura = UiKit.Image("Aura", r.rt, UiKit.Glow, Color.clear, C, Vector2.zero, new Vector2(980, 190));
            r.bg = UiKit.Image("Back", r.rt, UiKit.Rounded, NodeColor, C, Vector2.zero, size, true, 1.6f);
            r.bg.raycastTarget = true;
            r.edge = UiKit.Image("Edge", r.rt, UiKit.OutlineThin, UiKit.Alpha(Gold, 0.14f), C, Vector2.zero, size, true, 1.1f);
            UiKit.Image("Medal", r.rt, UiKit.Circle, Deep, L, new Vector2(14, 0), new Vector2(54, 54));
            r.star = UiKit.Image("Star", r.rt, UiKit.Star5, Gold, L, new Vector2(26, 1), new Vector2(30, 30));
            r.title = UiKit.Text("Title", r.rt, "", true, 24, Ink, TextAlignmentOptions.Left, L, new Vector2(84, 14), new Vector2(420, 32), 1f);
            r.line = UiKit.Text("Line", r.rt, "", false, 18, Muted, TextAlignmentOptions.Left, L, new Vector2(84, -16), new Vector2(420, 28));
            r.progress = UiKit.Text("Progress", r.rt, "", true, 17, Muted, TextAlignmentOptions.Right, R, new Vector2(-176, 12), new Vector2(180, 26));
            RectTransform track = UiKit.Image("Track", r.rt, UiKit.Pill, new Color(0.01f, 0.02f, 0.05f, 0.9f), R, new Vector2(-176, -14), new Vector2(180, 6), true, 6f).rectTransform;
            r.fill = UiKit.Image("Fill", track, UiKit.Pill, Pearl, L, Vector2.zero, new Vector2(4, 6), true, 6f);
            r.chip = UiKit.Image("Chip", r.rt, UiKit.Pill, new Color(0.02f, 0.03f, 0.07f, 0.9f), R, new Vector2(-16, 0), new Vector2(144, 40), true, 1.6f);
            UiKit.Image("Edge", r.chip.rectTransform, UiKit.OutlineThin, UiKit.Alpha(Pearl, 0.35f), C, Vector2.zero, new Vector2(144, 40), true, 1.4f);
            r.chipDot = UiKit.Image("Pearl", r.chip.rectTransform, UiKit.Circle, Pearl, L, new Vector2(18, 0), new Vector2(14, 14));
            r.reward = UiKit.Text("Reward", r.chip.rectTransform, "", true, 19, Pearl, TextAlignmentOptions.Center, C, new Vector2(6, 1), new Vector2(130, 36), 1f);

            r.button = r.rt.gameObject.AddComponent<Button>();
            r.button.transition = Selectable.Transition.None;
            r.button.targetGraphic = r.bg;
            r.button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            r.button.onClick.AddListener(() => Claim(r));
            r.rt.gameObject.AddComponent<HoverSelect>();
            return r;
        }

        void BuildPact(Transform root)
        {
            pactNote = UiKit.Text("Note", root, "Each vow makes the sea harder and pays <color=#FF8C73>+25% score</color> and <color=#F2E6FF>+25% pearls</color>. Vows stay sworn until you release them.",
                                  false, 20, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 214), new Vector2(1500, 30));
            for (int i = 0; i < 3; i++)
            {
                int captured = i;
                Switch t = BuildToggle(root, "Vow " + (i + 1), new Vector2((i - 1) * 540, 18), new Vector2(500, 300), Coral, () => ToggleVow(captured));
                // Card layout: emblem on top, name, line, state pill at the bottom.
                t.emblem = UiKit.Image("Ring", t.button.transform, UiKit.RingMid, Coral, C, new Vector2(0, 80), new Vector2(84, 84));
                UiKit.Text("Numeral", t.button.transform, Roman[i], true, 32, Coral, TextAlignmentOptions.Center, C, new Vector2(0, 82), new Vector2(84, 84));
                t.title = UiKit.Text("Name", t.button.transform, "", true, 30, Ink, TextAlignmentOptions.Center, C, new Vector2(0, 10), new Vector2(460, 40), 4f);
                t.line = UiKit.Text("Line", t.button.transform, "", false, 21, UiKit.Alpha(Ink, 0.8f), TextAlignmentOptions.Center, C, new Vector2(0, -38), new Vector2(420, 56));
                t.pill = UiKit.Image("Pill", t.button.transform, UiKit.Pill, Coral, C, new Vector2(0, -104), new Vector2(180, 40), true, 1.4f);
                t.state = UiKit.Text("State", t.pill.rectTransform, "", true, 18, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(180, 40), 4f);
                UiKit.Text("Key", t.button.transform, (i + 1).ToString(), true, 18, UiKit.Alpha(Muted, 0.7f), TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(20, -14), new Vector2(40, 26));
                vows[i] = t;
            }
            pactSummary = UiKit.Text("Summary", root, "", true, 26, Coral, TextAlignmentOptions.Center, C, new Vector2(0, -170), new Vector2(1400, 36), 3f);

            daily = BuildToggle(root, "Daily Voyage", new Vector2(0, -290), new Vector2(1100, 112), Gold, ToggleDaily);
            daily.emblem = UiKit.Image("Moon", daily.button.transform, UiKit.Crescent, Gold, L, new Vector2(34, 0), new Vector2(52, 52));
            daily.title = UiKit.Text("Name", daily.button.transform, "", true, 28, Ink, TextAlignmentOptions.Left, L, new Vector2(112, 16), new Vector2(760, 38), 4f);
            daily.line = UiKit.Text("Line", daily.button.transform, "", false, 20, UiKit.Alpha(Ink, 0.75f), TextAlignmentOptions.Left, L, new Vector2(112, -20), new Vector2(760, 30));
            daily.pill = UiKit.Image("Pill", daily.button.transform, UiKit.Pill, Gold, R, new Vector2(-28, 0), new Vector2(150, 44), true, 1.4f);
            daily.state = UiKit.Text("State", daily.pill.rectTransform, "", true, 20, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(150, 44), 4f);
            UiKit.Text("Key", daily.button.transform, "D", true, 18, UiKit.Alpha(Muted, 0.7f), TextAlignmentOptions.Right, R, new Vector2(-196, 0), new Vector2(40, 26));
        }

        Switch BuildToggle(Transform parent, string name, Vector2 position, Vector2 size, Color c, UnityEngine.Events.UnityAction onClick)
        {
            Switch t = new Switch();
            RectTransform rt = UiKit.Rect(name, parent, C, position, size);
            t.aura = UiKit.Image("Aura", rt, UiKit.Glow, Color.clear, C, Vector2.zero, size + new Vector2(160, 160));
            t.bg = UiKit.Image("Back", rt, UiKit.Rounded, NodeColor, C, Vector2.zero, size, true);
            t.bg.raycastTarget = true;
            t.edge = UiKit.Image("Edge", rt, UiKit.OutlineThin, UiKit.Alpha(c, 0.2f), C, Vector2.zero, size, true);
            t.button = rt.gameObject.AddComponent<Button>();
            t.button.transition = Selectable.Transition.None;
            t.button.targetGraphic = t.bg;
            t.button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            t.button.onClick.AddListener(onClick);
            rt.gameObject.AddComponent<HoverSelect>();
            return t;
        }

        void BuildFooter()
        {
            UiKit.Image("Divider", content, UiKit.FadeSide, UiKit.Alpha(Gold, 0.25f), C, new Vector2(0, -420), new Vector2(1500, 2));
            detail = UiKit.Text("Detail", content, "", false, 22, Ink, TextAlignmentOptions.Center, C, new Vector2(0, -444), new Vector2(1300, 32));
            detail.textWrappingMode = TextWrappingModes.NoWrap;
            detail.enableAutoSizing = true;
            detail.fontSizeMin = 15f;
            detail.fontSizeMax = 22f;
            hint = UiKit.Text("Hint", content, "", false, 18, Muted, TextAlignmentOptions.Center, C, new Vector2(0, -476), new Vector2(1300, 26));

            RectTransform rt = UiKit.Rect("Refund", content, C, new Vector2(748, -460), new Vector2(200, 44));
            refundButton = rt.gameObject;
            Image bg = UiKit.Image("Back", rt, UiKit.Pill, new Color(0.02f, 0.03f, 0.08f, 0.85f), C, Vector2.zero, new Vector2(200, 44), true, 1.3f);
            bg.raycastTarget = true;
            refundEdge = UiKit.Image("Edge", rt, UiKit.OutlineThin, UiKit.Alpha(Muted, 0.3f), C, Vector2.zero, new Vector2(200, 44), true, 0.9f);
            refundText = UiKit.Text("Label", rt, "REFUND ALL", true, 16, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(190, 40), 3f);
            Button b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(Refund);
        }
    }
}
