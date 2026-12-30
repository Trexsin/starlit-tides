// HarbourView: the harbour button on the main menu and the screen it opens.
//
// Three tabs:
//   UPGRADES       each wing (Lantern, Sails, Fortune) is a small constellation that
//                  grows upward, tier I at the bottom to the capstone star at the top.
//                  Each upgrade is a medallion whose ring fills as it levels; lines
//                  between tiers light up as they are bought. A spine on the left shows
//                  the Captain Level each tier starts at, and a detail card on the
//                  right shows the selected upgrade: now / next and a BUY button.
//   CAPTAIN'S LOG  a summary card (entries logged as a ring, pearls still in the log,
//                  CLAIM ALL) next to the goals that pay pearls once (VoyageLog)
//   TIDE PACT      the three vows and the Daily Voyage switch
//   SHIPYARD       the boat skins: a live stage with the chosen boat rocking on it
//                  (BoatPreview), the six skins in a column with their rarity, and
//                  BUY / SET SAIL (HarbourView.Shipyard.cs)
//
// Built in code at runtime on its own overlay canvas with UiKit's sprites and
// the HUD's fonts, in the style of the card screen: a night-glass frame with a
// slow-twinkling star field, gold ornaments, colour per wing, soft glows.
//
// Mouse: hover + click. Keyboard: H opens, arrows + Enter, Q / E (or Tab)
// switch tabs, 1-3 vows and D daily on the pact tab, R refunds (press twice),
// C claims every finished log entry, Esc closes. Shipyard: arrows pick a boat,
// Enter buys it or sets sail in it. Gamepad: X / Square opens,
// d-pad + A, LB / RB tabs, Y claims all, B closes. The menu screen underneath
// stops taking input while it is open.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarlitTides
{
    public partial class HarbourView : MonoBehaviour
    {
        public static HarbourView Instance { get; private set; }

        static readonly Color Gold = new Color(1f, 0.82f, 0.5f);
        static readonly Color Pearl = new Color(0.95f, 0.9f, 1f);
        static readonly Color Ink = new Color(0.86f, 0.92f, 1f);
        static readonly Color Muted = new Color(0.56f, 0.64f, 0.78f);
        static readonly Color Coral = new Color(1f, 0.55f, 0.45f);
        static readonly Color Deep = new Color(0.02f, 0.03f, 0.07f, 0.96f);
        static readonly Color DarkText = new Color(0.07f, 0.05f, 0.1f);
        static readonly Color NodeColor = new Color(0.06f, 0.085f, 0.17f, 0.92f);
        static readonly Color ChipDark = new Color(0.02f, 0.03f, 0.07f, 0.9f);
        static readonly Color[] WingColor = { new Color(1f, 0.8f, 0.45f), new Color(0.5f, 0.88f, 1f), new Color(0.96f, 0.64f, 0.92f) };
        static readonly string[] Roman = { "I", "II", "III", "IV", "V" };
        static readonly string[] TabNames = { "UPGRADES", "CAPTAIN'S LOG", "TIDE PACT", "SHIPYARD" };
        const int TabCount = 4;

        const int LogRows = 12;

        // Layout of the upgrades tab (content coordinates; the frame is 1760 x 1000).
        // Header band 500..336, content 316..-412, footer below -428.
        const float TabAreaY = -48f, TabAreaH = 728f;
        static readonly float[] ColumnX = { -602f, -206f, 190f };
        const float ColumnW = 376f, PairOffset = 94f, SpineX = -836f, DetailX = 618f, DetailW = 440f;
        /// <summary>Medallion centre of each tier, I at the top down to the capstone at the bottom.</summary>
        static readonly float[] TierY = { 140f, -10f, -160f, -306f };
        static readonly Color Surface = new Color(0.035f, 0.048f, 0.1f, 0.97f);
        static readonly Color Hairline = new Color(0.86f, 0.92f, 1f, 0.1f);

        class Node
        {
            public Harbour.Upgrade up;
            public Vector2 pos;
            public RectTransform rt;
            public Button button;
            public Image aura, track, ring, disc, star, icon, ready, readyGlow, costDot;
            public TextMeshProUGUI numeral, title, cost;
            public Color costBase;
            public float punch, shake;
            public float Radius { get { return up.tier == 4 ? 48f : 38f; } }
            public float Bottom { get { return Radius + 48f; } }
        }

        class Link
        {
            public Image line;
            public Node low, high;
        }

        class LogRow
        {
            public VoyageLog.Goal goal;
            public RectTransform rt;
            public Button button;
            public CanvasGroup group;
            public Image aura, bg, edge, star, medal, fill, chip, chipEdge, chipDot;
            public TextMeshProUGUI title, line, progress, reward;
            public float punch;
        }

        class Switch
        {
            public Button button;
            public Image aura, bg, edge, pill, emblem, wash;
            public TextMeshProUGUI title, line, state;
        }

        Canvas canvas;
        CaptainWheel wheel;   // the Captain Level, in the footer
        GameObject corner, panelRoot, refundButton;
        RectTransform content, purseIcon, badge;
        CanvasGroup group;
        Image spot, cornerGlow, logBadge, formBadge, refundEdge;
        TextMeshProUGUI cornerSub, badgeText, pearlsText, rankText, rankNote, detail, hint, pactNote, pactSummary, logBadgeText, formBadgeText, refundText;
        readonly List<Node> nodes = new List<Node>();
        readonly List<Link> links = new List<Link>();
        readonly List<Image> wingFill = new List<Image>();
        readonly List<TextMeshProUGUI> wingLevels = new List<TextMeshProUGUI>();
        readonly LogRow[] logRows = new LogRow[LogRows];
        readonly Switch[] vows = new Switch[3];
        Switch daily;
        GameObject[] tabRoots = new GameObject[TabCount];
        Image[] tabBg = new Image[TabCount], tabEdge = new Image[TabCount], tabIcon = new Image[TabCount];
        TextMeshProUGUI[] tabText = new TextMeshProUGUI[TabCount];

        // Tier spine.
        Image spineFill;
        readonly Image[] spineGem = new Image[4];
        readonly TextMeshProUGUI[] spineNumeral = new TextMeshProUGUI[4], spineNote = new TextMeshProUGUI[4];

        // Detail card.
        Node shown;
        RectTransform buyRt;
        Image dWash, dEdge, dAura, dTrack, dRing, dStar, dIcon, buyBg, buyEdge;
        readonly Image[] dPips = new Image[5];
        TextMeshProUGUI dNumeral, dWing, dName, dLevel, dNow, dNextLabel, dNext, buyText, buyNote;
        float buyPunch;

        // Log summary card.
        Image logRing, claimAllBg, claimAllEdge;
        TextMeshProUGUI logCount, logLeft, logReady, claimAllText;
        float claimPunch;
        RectTransform claimAllRt;

        // Star field.
        readonly List<Image> stars = new List<Image>();
        readonly List<Vector3> starTwinkle = new List<Vector3>();   // base alpha, speed, phase

        UIManager ui;
        bool open;
        int tab;
        float openTime, pursePunch, refundArmedUntil;
        GameObject lastSelected;

        public bool IsOpen { get { return open; } }

        void Awake() { Instance = this; }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (preview != null) { preview.Dispose(); preview = null; }
        }

        void OnEnable() { Pearls.OnChanged += HandleChanged; VoyageLog.OnChanged += HandleChanged; BoatSkins.OnChanged += HandleChanged; }
        void OnDisable() { Pearls.OnChanged -= HandleChanged; VoyageLog.OnChanged -= HandleChanged; BoatSkins.OnChanged -= HandleChanged; }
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
            if (back) SetTab((tab + TabCount - 1) % TabCount, true);
            else if (next) SetTab((tab + 1) % TabCount, true);

            if (k != null && tab == 2)
            {
                for (int i = 0; i < 3; i++)
                    if (k[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) ToggleVow(i);
                if (k.dKey.wasPressedThisFrame) ToggleDaily();
            }
            if (k != null && tab == 0 && k.rKey.wasPressedThisFrame) Refund();
            if (tab == 1 && ((k != null && k.cKey.wasPressedThisFrame) || (g != null && g.buttonNorth.wasPressedThisFrame))) ClaimAll();

            Animate();
        }

        public void Open()
        {
            if (canvas == null) Build();
            open = true;
            openTime = Time.unscaledTime;
            panelRoot.SetActive(true);
            wheel.Set(CaptainLevel.Xp);
            SetMenuInput(false);
            // A boat's new form, or something waiting in the log: show it first.
            SetTab(SkinForms.NewForms > 0 ? 3 : VoyageLog.Claimable > 0 ? 1 : tab, false);
            Refresh();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(AudioManager.Ui.Open);
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(AudioManager.Ui.Close);
            refundArmedUntil = 0f;
            panelRoot.SetActive(false);
            ShowStage(false);
            SetMenuInput(true);
            if (ui != null && ui.menuFirst != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(ui.menuFirst.gameObject);
            Refresh();
        }

        void SetMenuInput(bool on)
        {
            if (ui == null || ui.menuScreen == null) return;
            ui.menuScreen.interactable = on;
            ui.menuScreen.blocksRaycasts = on;
            // (fades out in Animate while the harbour opens: the menu's bright title would show through)
            if (on) ui.menuScreen.alpha = 1f;
        }

        void SetTab(int index, bool sound)
        {
            tab = Mathf.Clamp(index, 0, TabCount - 1);
            for (int i = 0; i < TabCount; i++)
            {
                bool on = i == tab;
                tabRoots[i].SetActive(on);
                tabBg[i].color = on ? UiKit.Alpha(Gold, 0.03f) : new Color(1f, 1f, 1f, 0.001f);
                tabEdge[i].color = on ? Gold : Color.clear;
                tabText[i].color = on ? Gold : Muted;
                tabIcon[i].color = on ? Gold : UiKit.Alpha(Muted, 0.7f);
            }
            refundButton.SetActive(tab == 0);
            ShowStage(open && tab == 3);
            refundArmedUntil = 0f;
            UpdateHint();
            SelectFirst();
            lastSelected = null;
            if (sound && AudioManager.Instance != null) AudioManager.Instance.PlayUi(AudioManager.Ui.Tab);
        }

        void SelectFirst()
        {
            if (EventSystem.current == null) return;
            GameObject first = null;
            if (tab == 0) first = shown != null ? shown.button.gameObject : (nodes.Count > 0 ? nodes[0].button.gameObject : null);
            else if (tab == 1) first = logRows[0] != null && logRows[0].rt.gameObject.activeSelf ? logRows[0].button.gameObject : null;
            else if (tab == 2) first = vows[0].button.gameObject;
            else first = FirstSkinRow();
            EventSystem.current.SetSelectedGameObject(first);
        }

        void UpdateHint()
        {
            if (Application.isMobilePlatform) { hint.text = ""; return; }   // no keys on a phone
            hint.rectTransform.anchoredPosition = new Vector2(tab == 3 ? 80f : 0f, -476f);   // (the Shipyard's line is long: clear of the wheel)
            string tabs = Gamepad.current != null ? "LB / RB" : "Q / E";
            const string sep = "<color=#3A4560>    |    </color>";
            if (tab == 0) hint.text = Kb(tabs) + "  tabs" + sep + Kb("ENTER") + "  buy" + sep + Kb("R") + "  refund all" + sep + Kb("ESC") + "  leave";
            else if (tab == 1) hint.text = Kb(tabs) + "  tabs" + sep + Kb("ENTER") + "  claim" + sep + Kb(Gamepad.current != null ? "Y" : "C") + "  claim all" + sep + Kb("ESC") + "  leave";
            else if (tab == 2) hint.text = Kb(tabs) + "  tabs" + sep + Kb("1  2  3") + "  vows" + sep + Kb("D") + "  daily voyage" + sep + Kb("ESC") + "  leave";
            else hint.text = Kb(tabs) + "  tabs" + sep + Kb("UP / DOWN") + "  choose a boat" + sep + Kb("LEFT / RIGHT") + "  its forms" + sep + Kb("ENTER") + "  buy / set sail" + sep + Kb("ESC") + "  leave";
        }

        static string Kb(string k) { return "<color=#FFD27A>" + k + "</color>"; }

        static string Hex(Color c) { return "#" + ColorUtility.ToHtmlStringRGB(c); }

        /// <summary>Diagnostics: shows a tab without a click.</summary>
        public void DebugTab(int index) { SetTab(index, false); Refresh(); }

        /// <summary>Diagnostics: selects the n-th selectable on the open tab, as hovering it would.</summary>
        public void DebugSelect(int index)
        {
            if (EventSystem.current == null) return;
            GameObject go = null;
            if (tab == 0 && index < nodes.Count) go = nodes[index].button.gameObject;
            else if (tab == 1 && index < logRows.Length && logRows[index] != null) go = logRows[index].button.gameObject;
            else if (tab == 2) go = index < 3 ? vows[index].button.gameObject : daily.button.gameObject;
            else if (tab == 3 && index < skinRows.Count) go = skinRows[index].button.gameObject;
            EventSystem.current.SetSelectedGameObject(go);
        }

        // ------------------------------------------------------------------ actions

        void Buy(Node n)
        {
            if (!open || n == null) return;
            bool bought = Harbour.Buy(n.up);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(bought ? AudioManager.Ui.Buy : AudioManager.Ui.Deny);
            if (bought) { n.punch = 1f; pursePunch = 1f; buyPunch = 1f; refundArmedUntil = 0f; Refresh(); }
            else n.shake = 1f;
        }

        void BuyShown()
        {
            Node n = shown;
            Buy(n);
            // The click selected the button: give the highlight back to the upgrade.
            if (n != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(n.button.gameObject);
        }

        void Claim(LogRow r)
        {
            if (!open || r.goal == null) return;
            int got = VoyageLog.Claim(r.goal);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(got > 0 ? AudioManager.Ui.Claim : AudioManager.Ui.Deny);
            if (got > 0) { pursePunch = 1f; r.punch = 1f; }
        }

        void ClaimAll()
        {
            if (!open) return;
            int got = 0;
            foreach (VoyageLog.Goal g in VoyageLog.All) if (VoyageLog.CanClaim(g)) got += VoyageLog.Claim(g);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(got > 0 ? AudioManager.Ui.Claim : AudioManager.Ui.Deny);
            if (got > 0) { pursePunch = 1f; claimPunch = 1f; }
            if (tab == 1) SelectFirst();
        }

        void ToggleVow(int index)
        {
            if (!open) return;
            TidePact.Toggle(TidePact.All[index]);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(TidePact.IsOn(TidePact.All[index]) ? AudioManager.Ui.ToggleOn : AudioManager.Ui.ToggleOff);
            Refresh();
        }

        void ToggleDaily()
        {
            if (!open) return;
            DailyVoyage.Enabled = !DailyVoyage.Enabled;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(DailyVoyage.Enabled ? AudioManager.Ui.ToggleOn : AudioManager.Ui.ToggleOff);
            Refresh();
        }

        void Refund()
        {
            if (!open || Harbour.Invested <= 0) return;
            if (Time.unscaledTime > refundArmedUntil)
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayClick();
                refundArmedUntil = Time.unscaledTime + 3f; Refresh(); return;
            }
            refundArmedUntil = 0f;
            Harbour.RefundAll();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUi(AudioManager.Ui.Refund);
            pursePunch = 1f;
            Refresh();
        }

        // ------------------------------------------------------------------ refresh

        void Refresh()
        {
            if (canvas == null) return;
            int total = Pearls.Total, invested = Harbour.Invested, rank = Harbour.Rank, pact = TidePact.Level;
            int newForms = SkinForms.NewForms, ready = Harbour.Affordable + VoyageLog.Claimable + newForms;

            // Corner button.
            string setup = (DailyVoyage.Enabled ? "  <color=#FFD27A>DAILY</color>" : "") + (pact > 0 ? "  <color=#FF8C73>PACT " + pact + "</color>" : "");
            cornerSub.text = newForms > 0 ? "<color=#FFD27A>New boat form!</color>" : total + (total == 1 ? " pearl" : " pearls") + setup;
            badge.gameObject.SetActive(ready > 0);
            badgeText.text = ready.ToString();

            // Header.
            pearlsText.text = total.ToString();
            int captain = CaptainLevel.Level, all = Harbour.TotalCost;
            rankText.text = Harbour.RankNames[rank - 1].ToUpper();
            if (open) wheel.TurnTo(CaptainLevel.Xp);
            rankNote.text = invested >= all ? "<color=#FFD27A>HARBOUR MASTER</color>   every upgrade is yours"
                                            : invested + " / " + all + " pearls toward Harbour Master";

            // How far the boat can sail with this harbour: the reason to invest.
            int sailsTo = Harbour.ReadyZone(invested);
            if (VoyageDirector.Instance != null && sailsTo + 1 < Harbour.ZoneNeeds.Length)
            {
                VoyageDirector.Zone[] sea = VoyageDirector.Instance.zones;
                int more = Harbour.ZoneNeeds[sailsTo + 1] - invested;
                rankNote.text = "Ready for <color=#FFD27A>" + sea[sailsTo].name + "</color>   <color=#8FA3C7>·</color>   <color=#F2E6FF>"
                              + more + (more == 1 ? " more pearl" : " more pearls") + "</color> for " + sea[sailsTo + 1].name + "   <color=#8FA3C7>·</color>   " + invested + " invested";
            }

            // Spine: one gem per tier, lit once the Captain Level opens something in it.
            for (int t = 0; t < 4; t++)
            {
                bool reached = captain >= Harbour.TierLevel[t];
                spineGem[t].color = reached ? Gold : UiKit.Alpha(Muted, 0.35f);
                spineNumeral[t].color = reached ? Gold : UiKit.Alpha(Muted, 0.6f);
                spineNote[t].text = reached ? "" : "LV " + Harbour.TierLevel[t];
            }
            // The gold line runs down between the gems as the captain gains XP.
            float climb = TierY[0];
            for (int t = 1; t < 4; t++)
            {
                int lo = CaptainLevel.XpAt(Harbour.TierLevel[t - 1]), hi = CaptainLevel.XpAt(Harbour.TierLevel[t]);
                if (CaptainLevel.Xp >= hi) { climb = TierY[t]; continue; }
                climb = Mathf.Lerp(TierY[t - 1], TierY[t], Mathf.Clamp01((CaptainLevel.Xp - lo) / (float)Mathf.Max(1, hi - lo)));
                break;
            }
            spineFill.rectTransform.sizeDelta = new Vector2(3f, Mathf.Max(0f, TierY[0] - climb));

            // Upgrades.
            int[] levels = new int[3], maxes = new int[3];
            foreach (Node n in nodes) RefreshNode(n, total, levels, maxes);
            foreach (Link l in links) RefreshLink(l);
            for (int w = 0; w < 3; w++)
            {
                wingLevels[w].text = levels[w] + " / " + maxes[w];
                wingFill[w].rectTransform.sizeDelta = new Vector2(Mathf.Max(6f, 330f * levels[w] / Mathf.Max(1, maxes[w])), 3f);
            }
            RefreshDetail();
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
            int claimable = VoyageLog.Claimable, claimed = VoyageLog.ClaimedCount, left = 0, readyPearls = 0;
            foreach (VoyageLog.Goal g in VoyageLog.All)
            {
                if (!VoyageLog.IsClaimed(g)) left += g.reward;
                if (VoyageLog.CanClaim(g)) readyPearls += g.reward;
            }
            logRing.fillAmount = claimed / (float)Mathf.Max(1, VoyageLog.All.Length);
            logCount.text = claimed.ToString();
            logLeft.text = left + (left == 1 ? " pearl" : " pearls");
            logReady.text = claimable == 0 ? "<color=#8FA3C7>nothing yet</color>" : "+" + readyPearls + (readyPearls == 1 ? " pearl" : " pearls");
            claimAllText.text = claimable > 0 ? "CLAIM ALL   +" + readyPearls : "NOTHING TO CLAIM";
            claimAllText.color = claimable > 0 ? DarkText : UiKit.Alpha(Muted, 0.7f);
            claimAllBg.color = claimable > 0 ? Gold : ChipDark;
            claimAllEdge.color = UiKit.Alpha(claimable > 0 ? Gold : Muted, claimable > 0 ? 0f : 0.25f);
            logBadge.gameObject.SetActive(claimable > 0);
            logBadgeText.text = claimable.ToString();
            formBadge.gameObject.SetActive(newForms > 0);
            formBadgeText.text = newForms.ToString();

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
                t.pill.color = on ? Coral : ChipDark;
                t.emblem.color = Icon("vow_" + v.id) == null ? (on ? Coral : UiKit.Alpha(Muted, 0.6f)) : (on ? Color.white : new Color(0.62f, 0.6f, 0.68f, 0.95f));
                t.title.color = on ? Coral : Ink;
                t.wash.color = UiKit.Alpha(Coral, on ? 0.03f : 0.005f);
            }
            pactSummary.text = pact == 0 ? "<color=#8FA3C7>No vows sworn   ·   a gentle sea</color>"
                                         : "PACT " + pact + "   <color=#8FA3C7>·</color>   score ×" + (1f + TidePact.RewardPerVow * pact).ToString("0.##") + "   <color=#8FA3C7>·</color>   pearls ×" + (1f + TidePact.RewardPerVow * pact).ToString("0.##");
            bool d = DailyVoyage.Enabled;
            daily.title.text = "DAILY VOYAGE" + (d ? "   <size=70%><color=#8FA3C7>" + DailyVoyage.Label(DailyVoyage.TodaySeed) + "</color></size>" : "");
            daily.line.text = "Today's sea, the same for everyone. Harbour upgrades rest, so the deep pulls hard. Vows still count.";
            daily.state.text = d ? "ON" : "OFF";
            daily.state.color = d ? new Color(0.1f, 0.07f, 0.02f) : Muted;
            daily.pill.color = d ? Gold : ChipDark;
            daily.emblem.color = Icon("daily") == null ? (d ? Gold : UiKit.Alpha(Muted, 0.6f)) : (d ? Color.white : new Color(0.62f, 0.6f, 0.68f, 0.95f));
            daily.title.color = d ? Gold : Ink;
            daily.wash.color = UiKit.Alpha(Gold, d ? 0.025f : 0.005f);

            RefreshShipyard();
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
            n.title.color = isOpen ? (level > 0 ? wing : Ink) : UiKit.Alpha(Muted, 0.6f);
            n.track.color = UiKit.Alpha(wing, isOpen ? 0.2f : 0.08f);
            n.ring.fillAmount = level / (float)u.MaxLevel;
            n.ring.color = wing;
            Color glyph = isOpen ? (level > 0 ? wing : UiKit.Alpha(wing, 0.75f)) : UiKit.Alpha(Muted, 0.4f);
            if (n.numeral != null) n.numeral.color = glyph;
            if (n.star != null) n.star.color = glyph;
            if (n.icon != null) n.icon.color = IconTint(level > 0, isOpen);

            RectTransform costRt = n.cost.rectTransform;
            float costY = costRt.anchoredPosition.y;
            if (cost < 0)
            {
                n.cost.text = "MAX";
                n.cost.color = wing;
                n.costDot.enabled = false;
            }
            else if (!isOpen)
            {
                n.cost.text = "LEVEL " + n.up.opensAt;
                n.cost.color = UiKit.Alpha(Muted, 0.7f);
                n.costDot.enabled = false;
            }
            else
            {
                bool afford = total >= cost;
                n.cost.text = cost.ToString();
                n.cost.color = afford ? Pearl : UiKit.Alpha(Muted, 0.8f);
                n.costDot.enabled = true;
                n.costDot.color = afford ? Color.white : new Color(0.5f, 0.55f, 0.65f, 0.7f);
            }
            // A price sits next to a pearl, the pair centred; words are centred alone.
            if (n.costDot.enabled)
            {
                float width = Mathf.Min(80f, n.cost.GetPreferredValues(n.cost.text).x);
                float start = -(width + 20f) * 0.5f;
                n.cost.alignment = TextAlignmentOptions.Left;
                costRt.sizeDelta = new Vector2(80f, 22f);
                n.costDot.rectTransform.anchoredPosition = new Vector2(start + 7f, costY);
                costRt.anchoredPosition = new Vector2(start + 20f + 40f, costY);
            }
            else
            {
                n.cost.alignment = TextAlignmentOptions.Center;
                costRt.sizeDelta = new Vector2(184f, 22f);
                costRt.anchoredPosition = new Vector2(0f, costY);
            }
            n.costBase = n.cost.color;
        }

        void RefreshLink(Link l)
        {
            Color wing = WingColor[(int)l.high.up.wing];
            bool lit = Harbour.Level(l.low.up) > 0 && Harbour.Level(l.high.up) > 0;
            bool reach = Harbour.IsOpen(l.high.up);
            l.line.color = lit ? UiKit.Alpha(wing, 0.85f) : reach ? UiKit.Alpha(wing, 0.3f) : UiKit.Alpha(Muted, 0.12f);
        }

        void RefreshDetail()
        {
            Node n = shown != null ? shown : (nodes.Count > 0 ? nodes[0] : null);
            if (n == null) return;
            shown = n;
            Harbour.Upgrade u = n.up;
            Color wing = WingColor[(int)u.wing];
            int level = Harbour.Level(u), cost = Harbour.NextCost(u), total = Pearls.Total;
            bool isOpen = Harbour.IsOpen(u), cap = u.tier == 4;

            dWash.color = UiKit.Alpha(wing, 0.009f);
            dEdge.color = UiKit.Alpha(wing, 0.22f);
            dTrack.color = UiKit.Alpha(wing, isOpen ? 0.18f : 0.08f);
            dRing.color = wing;
            dRing.fillAmount = level / (float)u.MaxLevel;
            Color glyph = isOpen ? wing : UiKit.Alpha(Muted, 0.5f);
            Sprite art = Icon(u.id);
            dIcon.enabled = art != null;
            if (art != null) { dIcon.sprite = art; dIcon.color = IconTint(level > 0, isOpen); }
            dNumeral.gameObject.SetActive(!cap && art == null);
            dStar.gameObject.SetActive(cap && art == null);
            dNumeral.text = Roman[u.tier - 1];
            dNumeral.color = glyph;
            dStar.color = glyph;

            dWing.text = Harbour.WingNames[(int)u.wing].ToUpper() + "   ·   " + (cap ? "CAPSTONE" : "TIER " + Roman[u.tier - 1]);
            dWing.color = UiKit.Alpha(wing, 0.85f);
            dName.text = u.name;
            dName.color = Color.Lerp(Ink, wing, 0.3f);
            dLevel.text = u.MaxLevel == 1 ? (level > 0 ? "BUILT" : "ONE TIME") : "LEVEL " + level + " OF " + u.MaxLevel;
            for (int i = 0; i < dPips.Length; i++)
            {
                bool used = u.MaxLevel > 1 && i < u.MaxLevel;
                dPips[i].gameObject.SetActive(used);
                if (!used) continue;
                dPips[i].rectTransform.anchoredPosition = new Vector2((i - (u.MaxLevel - 1) * 0.5f) * 26f, dPips[i].rectTransform.anchoredPosition.y);
                dPips[i].color = i < level ? wing : UiKit.Alpha(Muted, 0.3f);
            }

            dNow.text = level > 0 ? u.describe(level) : "<color=#8FA3C7>Not built yet</color>";
            if (cost < 0)
            {
                dNextLabel.text = "COMPLETE";
                dNext.text = "<color=#8FA3C7>Nothing more to add</color>";
            }
            else
            {
                dNextLabel.text = level == 0 ? "WHEN BUILT" : "NEXT LEVEL";
                dNext.text = "<color=" + Hex(Gold) + ">" + u.describe(level + 1) + "</color>";
            }

            if (cost < 0)
            {
                buyBg.color = UiKit.Alpha(wing, 0.14f);
                buyEdge.color = UiKit.Alpha(wing, 0.5f);
                buyText.text = "COMPLETE";
                buyText.color = wing;
                buyNote.text = "Every level is yours";
            }
            else if (!isOpen)
            {
                buyBg.color = ChipDark;
                buyEdge.color = UiKit.Alpha(Muted, 0.25f);
                buyText.text = "OPENS AT LEVEL " + u.opensAt;
                buyText.color = UiKit.Alpha(Muted, 0.75f);
                buyNote.text = "You are Captain Level " + CaptainLevel.Level + "   ·   " + (CaptainLevel.XpAt(u.opensAt) - CaptainLevel.Xp).ToString("N0") + " XP to go";
            }
            else if (total >= cost)
            {
                buyBg.color = Gold;
                buyEdge.color = UiKit.Alpha(Gold, 0f);
                buyText.text = (level == 0 ? "BUILD   " : "UPGRADE   ") + cost + (cost == 1 ? " PEARL" : " PEARLS");
                buyText.color = DarkText;
                buyNote.text = "You have " + total + (total == 1 ? " pearl" : " pearls");
            }
            else
            {
                buyBg.color = ChipDark;
                buyEdge.color = UiKit.Alpha(Pearl, 0.25f);
                buyText.text = cost + (cost == 1 ? " PEARL" : " PEARLS");
                buyText.color = UiKit.Alpha(Pearl, 0.6f);
                buyNote.text = (cost - total) + " more to find   ·   you have " + total;
            }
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
            Sprite art = Icon("log_" + g.stat);
            if (art == null) art = Icon("log_default");
            if (art != null)
            {
                r.star.sprite = art;
                r.star.color = claimable ? Color.white : claimed ? new Color(0.85f, 0.82f, 0.95f, 1f) : new Color(0.5f, 0.53f, 0.64f, 0.95f);
                r.medal.color = Color.clear;
            }
            else
            {
                r.star.color = claimable ? DarkText : claimed ? Pearl : UiKit.Alpha(Muted, 0.45f);
                r.medal.color = claimable ? Gold : Deep;
            }
            r.progress.text = claimed ? "" : p + " / " + g.target;
            r.fill.rectTransform.sizeDelta = new Vector2(Mathf.Max(4f, 110f * p / Mathf.Max(1, g.target)), 4f);
            r.fill.color = claimable ? Gold : UiKit.Alpha(Pearl, 0.75f);
            r.fill.transform.parent.gameObject.SetActive(!claimed);
            if (claimable)
            {
                r.reward.text = "CLAIM +" + g.reward;
                r.reward.color = DarkText;
                r.chip.color = Gold;
                r.chipEdge.color = Color.clear;
                r.chipDot.enabled = false;
            }
            else if (claimed)
            {
                r.reward.text = "LOGGED";
                r.reward.color = Muted;
                r.chip.color = new Color(0.02f, 0.03f, 0.07f, 0.6f);
                r.chipEdge.color = UiKit.Alpha(Muted, 0.2f);
                r.chipDot.enabled = false;
            }
            else
            {
                r.reward.text = "+" + g.reward;
                r.reward.color = Pearl;
                r.chip.color = new Color(1f, 1f, 1f, 0.006f);
                r.chipEdge.color = UiKit.Alpha(Pearl, 0.16f);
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
            if (ui != null && ui.menuScreen != null) ui.menuScreen.alpha = 1f - o;
            // Fit the frame on narrow or short screens (4:3, small windows).
            Vector2 room = ((RectTransform)canvas.transform).rect.size;
            float fit = Mathf.Min(1f, room.x / 1800f, room.y / 1040f);
            content.localScale = new Vector3(fit, fit, 1f);
            content.anchoredPosition = new Vector2(0f, -24f * (1f - o));
            spot.color = UiKit.Alpha(Gold, 0.012f + 0.005f * Mathf.Sin(t * 0.9f));

            for (int i = 0; i < stars.Count; i++)
            {
                Vector3 s = starTwinkle[i];
                stars[i].color = UiKit.Alpha(Ink, s.x * (0.55f + 0.45f * Mathf.Sin(t * s.y + s.z)));
            }

            pursePunch = Mathf.MoveTowards(pursePunch, 0f, dt * 3f);
            float ps = 1f + 0.35f * pursePunch * pursePunch;
            purseIcon.localScale = new Vector3(ps, ps, 1f);

            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3f);

            foreach (Node n in nodes)
            {
                bool sel = n.button.gameObject == selected, isOpen = Harbour.IsOpen(n.up);
                int level = Harbour.Level(n.up);
                Color wing = WingColor[(int)n.up.wing];
                n.aura.color = UiKit.Alpha(wing, sel ? 0.3f + 0.1f * pulse : (level > 0 ? 0.1f : 0f));
                n.disc.color = sel ? new Color(wing.r * 0.22f, wing.g * 0.22f, wing.b * 0.28f + 0.04f, 0.98f) : (isOpen ? Deep : new Color(0.02f, 0.025f, 0.05f, 0.9f));
                bool canBuy = Harbour.CanBuy(n.up);
                n.ready.enabled = n.readyGlow.enabled = canBuy;
                if (canBuy) n.readyGlow.color = UiKit.Alpha(Pearl, 0.35f + 0.35f * pulse);
                n.punch = Mathf.MoveTowards(n.punch, 0f, dt * 4f);
                n.shake = Mathf.MoveTowards(n.shake, 0f, dt * 3f);
                float s = 1f + 0.12f * Mathf.Sin(n.punch * Mathf.PI) + (sel ? 0.06f : 0f);
                n.rt.localScale = new Vector3(s, s, 1f);
                n.rt.anchoredPosition = n.pos + new Vector2(Mathf.Sin(n.shake * 40f) * 6f * n.shake, 0f);
                n.cost.color = Color.Lerp(n.costBase, Coral, n.shake);
            }

            // Detail card.
            if (shown != null)
            {
                Color wing = WingColor[(int)shown.up.wing];
                dAura.color = UiKit.Alpha(wing, 0.04f + 0.02f * pulse);
                buyPunch = Mathf.MoveTowards(buyPunch, 0f, dt * 4f);
                float bs = 1f + 0.06f * Mathf.Sin(buyPunch * Mathf.PI) + (Harbour.CanBuy(shown.up) ? 0.012f * pulse : 0f);
                buyRt.localScale = new Vector3(bs, bs, 1f);
            }

            foreach (LogRow r in logRows)
            {
                if (r == null || r.goal == null) continue;
                bool sel = r.button.gameObject == selected, claimable = VoyageLog.CanClaim(r.goal);
                r.bg.color = sel ? new Color(0.07f, 0.09f, 0.18f, 0.98f) : Surface;
                r.edge.color = claimable ? UiKit.Alpha(Gold, 0.45f + 0.35f * pulse) : (sel ? UiKit.Alpha(Gold, 0.7f) : Hairline);
                r.aura.color = UiKit.Alpha(Gold, claimable ? 0.04f + 0.05f * pulse : (sel ? 0.05f : 0f));
                r.punch = Mathf.MoveTowards(r.punch, 0f, dt * 4f);
                float s = 1f + 0.05f * Mathf.Sin(r.punch * Mathf.PI) + (sel ? 0.01f : 0f);
                r.rt.localScale = new Vector3(s, s, 1f);
            }
            claimPunch = Mathf.MoveTowards(claimPunch, 0f, dt * 4f);
            float cs = 1f + 0.08f * Mathf.Sin(claimPunch * Mathf.PI) + (VoyageLog.Claimable > 0 ? 0.015f * pulse : 0f);
            claimAllRt.localScale = new Vector3(cs, cs, 1f);

            for (int i = 0; i < 3; i++) AnimateToggle(vows[i], TidePact.IsOn(TidePact.All[i]), Coral, selected, pulse);
            AnimateToggle(daily, DailyVoyage.Enabled, Gold, selected, pulse);

            AnimateShipyard(selected, pulse);
            if (refundArmedUntil > 0f && t > refundArmedUntil) { refundArmedUntil = 0f; Refresh(); }
            if (selected != lastSelected) { lastSelected = selected; UpdateDetail(selected); }
        }

        void AnimateToggle(Switch tg, bool on, Color c, GameObject selected, float pulse)
        {
            bool sel = tg.button.gameObject == selected;
            tg.bg.color = on ? new Color(c.r * 0.16f + 0.02f, c.g * 0.08f + 0.03f, c.b * 0.08f + 0.07f, 0.98f) : (sel ? new Color(0.07f, 0.09f, 0.18f, 0.98f) : Surface);
            tg.edge.color = sel ? UiKit.Alpha(c, 0.85f) : (on ? UiKit.Alpha(c, 0.5f) : Hairline);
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
                shown = n;
                RefreshDetail();
                return;
            }
            if (SelectSkinRow(selected)) return;
            foreach (LogRow r in logRows)
            {
                if (r == null || r.goal == null || r.button.gameObject != selected) continue;
                VoyageLog.Goal g = r.goal;
                string pearls = g.reward + (g.reward == 1 ? " pearl" : " pearls");
                detail.text = "<color=#FFD27A>" + g.title.ToUpper() + "</color>   " + g.line + "   <color=#8FA3C7>·</color>   "
                              + (VoyageLog.IsClaimed(g) ? "<color=#8FA3C7>logged</color>" : VoyageLog.CanClaim(g) ? "<color=#FFD27A>ready: +" + pearls + "</color>" : "<color=#F2E6FF>pays " + pearls + "</color>");
                return;
            }
        }

        // ------------------------------------------------------------------ building

        static readonly Vector2 C = new Vector2(0.5f, 0.5f), L = new Vector2(0f, 0.5f), R = new Vector2(1f, 0.5f);

        // Painted medallions (tools/harbour_icons/generate_harbour_icons.py -> Resources/HarbourIcons).
        static readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();

        internal static Sprite Icon(string name)
        {
            Sprite sprite;
            if (iconCache.TryGetValue(name, out sprite)) return sprite;
            Texture2D tex = Resources.Load<Texture2D>("HarbourIcons/" + name);
            sprite = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
            iconCache[name] = sprite;
            return sprite;
        }

        static Sprite PearlSprite { get { Sprite p = Icon("pearl"); return p != null ? p : UiKit.Circle; } }

        /// <summary>Icon brightness: owned, open but not bought, locked.</summary>
        static Color IconTint(bool owned, bool isOpen)
        {
            return owned ? Color.white : isOpen ? new Color(0.74f, 0.74f, 0.8f, 1f) : new Color(0.3f, 0.33f, 0.42f, 0.85f);
        }

        /// <summary>Dark text on a gold button: bold so the thin serif stays readable.</summary>
        static void Bold(TextMeshProUGUI t)
        {
            if (t == null) return;
            t.fontStyle |= FontStyles.Bold;
            // Thin SDF strokes blend toward the gold behind them; thicken them with a dark outline.
            if (heavyMat == null || heavyMat.mainTexture != t.fontSharedMaterial.mainTexture)
            {
                heavyMat = new Material(t.fontSharedMaterial) { name = "Harbour Heavy" };
                heavyMat.SetFloat("_FaceDilate", 0.18f);
                heavyMat.EnableKeyword("OUTLINE_ON");
                heavyMat.SetColor("_OutlineColor", new Color(0.05f, 0.03f, 0.06f, 1f));
                heavyMat.SetFloat("_OutlineWidth", 0.14f);
                heavyMat.DisableKeyword("UNDERLAY_ON");
                heavyMat.DisableKeyword("GLOW_ON");
            }
            t.fontSharedMaterial = heavyMat;
        }

        static Material heavyMat;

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
            TouchControls.Fit(scaler);

            BuildCorner(go.transform);

            panelRoot = UiKit.Stretch("Harbour Panel", go.transform).gameObject;
            group = panelRoot.AddComponent<CanvasGroup>();
            Image dim = panelRoot.AddComponent<Image>();
            dim.color = new Color(0.005f, 0.01f, 0.03f, 0.86f);
            UiKit.Image("Shade Top", panelRoot.transform, UiKit.FadeDown, new Color(0f, 0.01f, 0.04f, 0.6f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(4000, 420));
            UiKit.Image("Shade Bottom", panelRoot.transform, UiKit.FadeUp, new Color(0f, 0.01f, 0.04f, 0.6f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000, 360));

            content = UiKit.Rect("Content", panelRoot.transform, C, Vector2.zero, new Vector2(1760, 1000));
            // The frame is opaque: the menu's own title and buttons must not show through.
            Image frame = UiKit.Image("Frame", content, UiKit.Rounded, new Color(0.016f, 0.022f, 0.055f, 0.995f), C, Vector2.zero, new Vector2(1760, 1000), true);
            frame.raycastTarget = true;
            UiKit.Image("Sky", content, UiKit.FadeDown, new Color(0.08f, 0.1f, 0.24f, 0.45f), new Vector2(0.5f, 1f), new Vector2(0, -10), new Vector2(1730, 300));
            UiKit.Image("Sea", content, UiKit.FadeUp, new Color(0.02f, 0.08f, 0.15f, 0.4f), new Vector2(0.5f, 0f), new Vector2(0, 10), new Vector2(1730, 220));
            spot = UiKit.Image("Spot", content, UiKit.Glow, UiKit.Alpha(Gold, 0.04f), C, new Vector2(-500, 420), new Vector2(760, 150));
            BuildStars();
            UiKit.Image("Frame Edge", content, UiKit.Outline, UiKit.Alpha(Gold, 0.22f), C, Vector2.zero, new Vector2(1760, 1000), true);
            for (int i = 0; i < 4; i++)
            {
                Vector2 at = new Vector2(i % 2 == 0 ? -866f : 866f, i < 2 ? 486f : -486f);
                UiKit.Image("Corner Gem " + i, content, UiKit.Diamond, UiKit.Alpha(Gold, 0.55f), C, at, new Vector2(9, 9));
            }

            BuildHeader();
            BuildTabs();
            tabRoots[0] = UiKit.Rect("Upgrades", content, C, Vector2.zero, new Vector2(1760, 1000)).gameObject;
            tabRoots[1] = UiKit.Rect("Log", content, C, Vector2.zero, new Vector2(1760, 1000)).gameObject;
            tabRoots[2] = UiKit.Rect("Pact", content, C, Vector2.zero, new Vector2(1760, 1000)).gameObject;
            tabRoots[3] = UiKit.Rect("Shipyard", content, C, Vector2.zero, new Vector2(1760, 1000)).gameObject;
            BuildUpgrades(tabRoots[0].transform);
            BuildLog(tabRoots[1].transform);
            BuildPact(tabRoots[2].transform);
            BuildShipyard(tabRoots[3].transform);
            BuildFooter();

            panelRoot.SetActive(false);
            SetTab(0, false);
            Refresh();
        }

        void BuildStars()
        {
            System.Random rng = new System.Random(7);
            for (int i = 0; i < 44; i++)
            {
                // Only in the sky over the header: never behind text on the panels.
                float x = (float)rng.NextDouble() * 1700f - 850f;
                float v = (float)rng.NextDouble();
                float y = 486f - v * 140f;
                float size = 1.5f + (float)rng.NextDouble() * 2.5f;
                Image s = UiKit.Image("Star", content, UiKit.Circle, UiKit.Alpha(Ink, 0.3f), C, new Vector2(x, y), new Vector2(size, size));
                stars.Add(s);
                starTwinkle.Add(new Vector3(0.12f + (float)rng.NextDouble() * 0.38f, 0.6f + (float)rng.NextDouble() * 1.8f, (float)rng.NextDouble() * 6.28f));
            }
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
            Sprite harbour = Icon("harbour");
            if (harbour != null) UiKit.Image("Emblem", rt, harbour, Color.white, L, new Vector2(10, 0), new Vector2(82, 82));
            else
            {
                UiKit.Image("Emblem Ring", rt, UiKit.RingThin, UiKit.Alpha(Gold, 0.8f), L, new Vector2(22, 0), new Vector2(62, 62));
                UiKit.Image("Emblem", rt, UiKit.Star5, Gold, L, new Vector2(36, 1), new Vector2(34, 34));
            }
            TextMeshProUGUI title = UiKit.Text("Title", rt, "HARBOUR", true, 30, Gold, TextAlignmentOptions.Left, L, new Vector2(102, 16), new Vector2(200, 38), 6f);
            UiKit.Shadow(title);
            UiKit.Image("Pearl", rt, PearlSprite, Color.white, L, new Vector2(102, -18), new Vector2(18, 18));
            cornerSub = UiKit.Text("Sub", rt, "", false, 21, Pearl, TextAlignmentOptions.Left, L, new Vector2(126, -18), new Vector2(200, 30));
            cornerSub.textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.Text("Key", rt, Application.isMobilePlatform ? "" : Gamepad.current != null ? "X" : "H", true, 18, UiKit.Alpha(Muted, 0.8f), TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(-14, -10), new Vector2(60, 26));

            badge = UiKit.Rect("Badge", rt, new Vector2(0f, 1f), new Vector2(-12, 12), new Vector2(36, 36));
            UiKit.Image("Glow", badge, UiKit.Glow, UiKit.Alpha(Gold, 0.6f), C, Vector2.zero, new Vector2(80, 80));
            UiKit.Image("Dot", badge, UiKit.Circle, Gold, C, Vector2.zero, new Vector2(36, 36));
            badgeText = UiKit.Text("Count", badge, "", true, 20, DarkText, TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(36, 36));
            Bold(badgeText);
        }

        void BuildHeader()
        {
            // Left: title, rank and how far the boat can sail. Right: the purse and the close button.
            TextMeshProUGUI title = UiKit.Text("Heading", content, "THE HARBOUR", true, 42, Gold, TextAlignmentOptions.Left, C, new Vector2(-520, 446), new Vector2(600, 58), 10f);
            if (UiKit.TitleGlow != null) title.fontSharedMaterial = UiKit.TitleGlow;
            rankText = UiKit.Text("Rank", content, "", true, 19, UiKit.Alpha(Gold, 0.85f), TextAlignmentOptions.Left, C, new Vector2(-480, 400), new Vector2(680, 28), 4f);
            rankText.textWrappingMode = TextWrappingModes.NoWrap;
            rankNote = UiKit.Text("Rank Note", content, "", false, 17, Muted, TextAlignmentOptions.Left, C, new Vector2(-480, 372), new Vector2(680, 26));
            rankNote.textWrappingMode = TextWrappingModes.NoWrap;

            // Purse: a glass chip with the pearl count.
            Vector2 purse = new Vector2(660, 420);
            UiKit.Image("Purse Back", content, UiKit.Rounded, Surface, C, purse, new Vector2(216, 76), true, 1.6f);
            UiKit.Image("Purse Edge", content, UiKit.OutlineThin, UiKit.Alpha(Pearl, 0.22f), C, purse, new Vector2(216, 76), true, 1.2f);
            purseIcon = UiKit.Rect("Purse Icon", content, C, purse + new Vector2(-66, 0), new Vector2(40, 40));
            UiKit.Image("Glow", purseIcon, UiKit.Glow, UiKit.Alpha(Pearl, 0.35f), C, Vector2.zero, new Vector2(84, 84));
            UiKit.Image("Pearl", purseIcon, PearlSprite, Color.white, C, Vector2.zero, new Vector2(48, 48));
            pearlsText = UiKit.Text("Pearls", content, "", true, 36, Pearl, TextAlignmentOptions.Left, C, purse + new Vector2(42, 9), new Vector2(130, 44));
            pearlsText.textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.Text("Pearls Caption", content, "PEARLS", true, 13, Muted, TextAlignmentOptions.Left, C, purse + new Vector2(42, -21), new Vector2(130, 18), 4f);

            // Close.
            RectTransform close = UiKit.Rect("Close", content, C, new Vector2(816, 420), new Vector2(50, 50));
            Image closeBg = UiKit.Image("Back", close, UiKit.Circle, Surface, C, Vector2.zero, new Vector2(50, 50));
            closeBg.raycastTarget = true;
            UiKit.Image("Ring", close, UiKit.RingThin, UiKit.Alpha(Ink, 0.3f), C, Vector2.zero, new Vector2(50, 50));
            UiKit.Text("X", close, "×", true, 30, Ink, TextAlignmentOptions.Center, C, new Vector2(0, 2), new Vector2(50, 50));
            UiKit.Text("Key", content, Application.isMobilePlatform ? "" : "ESC", true, 11, UiKit.Alpha(Muted, 0.7f), TextAlignmentOptions.Center, C, new Vector2(816, 382), new Vector2(60, 16), 2f);
            Button b = close.gameObject.AddComponent<Button>();
            b.targetGraphic = closeBg;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(Close);

            UiKit.Image("Header Rule", content, UiKit.FadeSide, UiKit.Alpha(Gold, 0.22f), C, new Vector2(0, 336), new Vector2(1680, 2));
        }

        void BuildTabs()
        {
            // Text tabs with a gold underline on the open one, centred in the header.
            Sprite[] icons = { UiKit.Sparkle, UiKit.Star5, UiKit.Crescent, UiKit.Diamond };
            float[] widths = { 184f, 250f, 192f, 192f };
            float gap = 14f, total = gap * (TabCount - 1), x;
            foreach (float w0 in widths) total += w0;
            x = -total * 0.5f + 60f;
            for (int i = 0; i < TabCount; i++)
            {
                int captured = i;
                float w = widths[i];
                RectTransform rt = UiKit.Rect("Tab " + TabNames[i], content, C, new Vector2(x + w * 0.5f, 414), new Vector2(w, 50));
                x += w + gap;
                tabBg[i] = UiKit.Image("Back", rt, UiKit.Rounded, UiKit.Alpha(Gold, 0.1f), C, Vector2.zero, new Vector2(w, 50), true, 2f);
                tabBg[i].raycastTarget = true;
                tabEdge[i] = UiKit.Image("Underline", rt, UiKit.Pill, Gold, C, new Vector2(0, -25), new Vector2(w - 40f, 3), true, 8f);
                tabIcon[i] = UiKit.Image("Icon", rt, icons[i], Gold, L, new Vector2(20, 0), new Vector2(16, 16));
                tabText[i] = UiKit.Text("Label", rt, TabNames[i], true, 18, Muted, TextAlignmentOptions.Center, C, new Vector2(12, 1), new Vector2(w - 30f, 44), 4f);
                tabText[i].textWrappingMode = TextWrappingModes.NoWrap;
                Button b = rt.gameObject.AddComponent<Button>();
                b.targetGraphic = tabBg[i];
                b.transition = Selectable.Transition.None;
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => SetTab(captured, true));
                if (i == 1 || i == 3)
                {
                    RectTransform badgeRt = UiKit.Rect("Badge", rt, new Vector2(1f, 1f), new Vector2(-4, -4), new Vector2(24, 24));
                    Image dot = UiKit.Image("Dot", badgeRt, UiKit.Circle, Coral, C, Vector2.zero, new Vector2(24, 24));
                    TextMeshProUGUI count = UiKit.Text("Count", dot.rectTransform, "", true, 14, new Color(0.1f, 0.03f, 0.03f), TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(24, 24));
                    Bold(count);
                    if (i == 1) { logBadge = dot; logBadgeText = count; } else { formBadge = dot; formBadgeText = count; }
                }
            }
        }

        // ------------------------------------------------------------------ upgrades tab

        void BuildUpgrades(Transform root)
        {
            BuildSpine(root);
            Sprite[] emblems = { UiKit.Sparkle, UiKit.Leaf, UiKit.Crescent };
            for (int w = 0; w < 3; w++)
            {
                Color wing = WingColor[w];
                float cx = ColumnX[w];
                RectTransform col = UiKit.Rect(Harbour.WingNames[w], root, C, new Vector2(cx, TabAreaY), new Vector2(ColumnW, TabAreaH));
                PanelBack(col, new Vector2(ColumnW, TabAreaH), wing);
                UiKit.Image("Crown Glow", col, UiKit.Glow, UiKit.Alpha(wing, 0.012f), C, new Vector2(0, TierY[3] - TabAreaY), new Vector2(420, 260));

                // Header: emblem, name and motto, levels, and a thin progress bar.
                float top = TabAreaH * 0.5f, left = -ColumnW * 0.5f;
                Sprite wingArt = Icon("wing_" + Harbour.WingNames[w].ToLowerInvariant());
                if (wingArt != null) UiKit.Image("Emblem", col, wingArt, Color.white, C, new Vector2(left + 52, top - 52), new Vector2(72, 72));
                else
                {
                    UiKit.Image("Emblem Ring", col, UiKit.RingThin, UiKit.Alpha(wing, 0.8f), C, new Vector2(left + 52, top - 52), new Vector2(56, 56));
                    UiKit.Image("Emblem", col, emblems[w], wing, C, new Vector2(left + 52, top - 52), new Vector2(30, 30));
                }
                TextMeshProUGUI name = UiKit.Text("Name", col, Harbour.WingNames[w].ToUpper(), true, 25, wing, TextAlignmentOptions.Left, C, new Vector2(left + 100 + 110, top - 40), new Vector2(220, 32), 5f);
                UiKit.Shadow(name);
                UiKit.Text("Line", col, Harbour.WingLines[w], false, 16, Muted, TextAlignmentOptions.Left, C, new Vector2(left + 100 + 110, top - 68), new Vector2(220, 22));
                wingLevels.Add(UiKit.Text("Levels", col, "", true, 16, UiKit.Alpha(wing, 0.85f), TextAlignmentOptions.Right, C, new Vector2(-left - 20 - 36, top - 40), new Vector2(72, 24), 1f));
                RectTransform bar = UiKit.Image("Bar", col, UiKit.Pill, new Color(1f, 1f, 1f, 0.025f), C, new Vector2(0, top - 102), new Vector2(330, 3), true, 8f).rectTransform;
                wingFill.Add(UiKit.Image("Fill", bar, UiKit.Pill, wing, L, Vector2.zero, new Vector2(6, 3), true, 8f));

                // Place the wing's upgrades: one or two per tier.
                var byTier = new List<Harbour.Upgrade>[4];
                for (int t = 0; t < 4; t++) byTier[t] = new List<Harbour.Upgrade>();
                foreach (Harbour.Upgrade u in Harbour.All) if ((int)u.wing == w) byTier[Mathf.Clamp(u.tier - 1, 0, 3)].Add(u);

                var placed = new List<Node>[4];
                for (int t = 0; t < 4; t++)
                {
                    placed[t] = new List<Node>();
                    int count = byTier[t].Count;
                    for (int i = 0; i < count; i++)
                    {
                        float x = count == 1 ? 0f : (i == 0 ? -PairOffset : PairOffset);
                        placed[t].Add(new Node { up = byTier[t][i], pos = new Vector2(cx + x, TierY[t]) });
                    }
                }
                // Lines first, so they sit behind the medallions.
                for (int t = 0; t < 3; t++)
                {
                    List<Node> lows = placed[t], highs = placed[t + 1];
                    for (int a = 0; a < lows.Count; a++)
                        for (int b = 0; b < highs.Count; b++)
                        {
                            if (lows.Count == 2 && highs.Count == 2 && a != b) continue;
                            links.Add(BuildLink(root, lows[a], highs[b], wing));
                        }
                }
                for (int t = 0; t < 4; t++)
                    foreach (Node n in placed[t]) { BuildNode(root, n); nodes.Add(n); }
            }
            BuildDetail(root);
        }

        /// <summary>A card: solid surface, hairline edge, a short accent rule on top.</summary>
        static void PanelBack(RectTransform rt, Vector2 size, Color accent)
        {
            UiKit.Image("Back", rt, UiKit.Rounded, Surface, C, Vector2.zero, size, true);
            UiKit.Image("Wash", rt, UiKit.FadeDown, UiKit.Alpha(accent, 0.007f), new Vector2(0.5f, 1f), new Vector2(0, -2), new Vector2(size.x - 8, Mathf.Min(220f, size.y * 0.4f)));
            UiKit.Image("Edge", rt, UiKit.OutlineThin, Hairline, C, Vector2.zero, size, true);
            UiKit.Image("Accent", rt, UiKit.FadeSide, UiKit.Alpha(accent, 0.8f), new Vector2(0.5f, 1f), new Vector2(0, -1), new Vector2(size.x * 0.7f, 2));
        }

        void BuildSpine(Transform root)
        {
            float height = Mathf.Abs(TierY[0] - TierY[3]);
            UiKit.Image("Spine Track", root, null, UiKit.Alpha(Muted, 0.18f), C, new Vector2(SpineX, (TierY[0] + TierY[3]) * 0.5f), new Vector2(3, height));
            spineFill = UiKit.Image("Spine Fill", root, null, Gold, C, new Vector2(SpineX, TierY[0]), new Vector2(3, 0));
            spineFill.rectTransform.pivot = new Vector2(0.5f, 1f);   // grows down from tier I
            spineFill.rectTransform.anchoredPosition = new Vector2(SpineX, TierY[0]);
            for (int t = 0; t < 4; t++)
            {
                Vector2 at = new Vector2(SpineX, TierY[t]);
                UiKit.Image("Gate Back " + t, root, UiKit.Diamond, Deep, C, at, new Vector2(34, 34));
                spineGem[t] = UiKit.Image("Gate " + t, root, UiKit.Diamond, Gold, C, at, new Vector2(22, 22));
                UiKit.Image("Gate Numeral Back " + t, root, UiKit.Pill, new Color(0.016f, 0.022f, 0.055f, 1f), C, at + new Vector2(0, 30), new Vector2(40, 22), true, 2f);
                UiKit.Image("Gate Note Back " + t, root, UiKit.Pill, new Color(0.016f, 0.022f, 0.055f, 1f), C, at + new Vector2(0, -30), new Vector2(40, 22), true, 2f);
                spineNumeral[t] = UiKit.Text("Gate Numeral " + t, root, Roman[t], true, 17, Gold, TextAlignmentOptions.Center, C, at + new Vector2(0, 30), new Vector2(60, 24), 2f);
                spineNote[t] = UiKit.Text("Gate Note " + t, root, "", true, 15, UiKit.Alpha(Pearl, 0.75f), TextAlignmentOptions.Center, C, at + new Vector2(0, -30), new Vector2(64, 22));
            }
        }

        Link BuildLink(Transform root, Node low, Node high, Color wing)
        {
            // Tier I is at the top: run from under the upper node's price to the top of the next one.
            Vector2 from = low.pos - new Vector2(0f, low.Bottom + 6f);
            Vector2 to = high.pos + new Vector2(0f, high.Radius + 6f);
            Vector2 d = to - from;
            Image line = UiKit.Image("Link", root, null, UiKit.Alpha(wing, 0.3f), C, (from + to) * 0.5f, new Vector2(d.magnitude, 2.5f));
            line.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            return new Link { line = line, low = low, high = high };
        }

        void BuildNode(Transform root, Node n)
        {
            Harbour.Upgrade u = n.up;
            Color wing = WingColor[(int)u.wing];
            bool cap = u.tier == 4;
            float d = n.Radius * 2f;
            n.rt = UiKit.Rect(u.name, root, C, n.pos, new Vector2(d, d));

            Image hit = UiKit.Image("Hit", n.rt, null, Color.clear, C, new Vector2(0, -23), new Vector2(184, d * 0.5f + n.Bottom));
            hit.raycastTarget = true;
            n.aura = UiKit.Image("Aura", n.rt, UiKit.Glow, Color.clear, C, Vector2.zero, new Vector2(d * 3f, d * 3f));
            Sprite art = Icon(u.id);
            float ringD = art != null ? d + 14f : d;
            n.disc = UiKit.Image("Disc", n.rt, UiKit.Circle, Deep, C, Vector2.zero, new Vector2(d - 6f, d - 6f));
            n.track = UiKit.Image("Track", n.rt, UiKit.RingMid, UiKit.Alpha(wing, 0.2f), C, Vector2.zero, new Vector2(ringD, ringD));
            n.ring = UiKit.Image("Level", n.rt, UiKit.RingMid, wing, C, Vector2.zero, new Vector2(ringD, ringD));
            n.ring.type = Image.Type.Filled;
            n.ring.fillMethod = Image.FillMethod.Radial360;
            n.ring.fillOrigin = (int)Image.Origin360.Top;
            n.ring.fillClockwise = true;
            if (art != null) n.icon = UiKit.Image("Icon", n.rt, art, Color.white, C, Vector2.zero, new Vector2(d / 0.86f, d / 0.86f));   // the painted bezel is 86% of the picture
            else if (cap)
            {
                UiKit.Image("Inner Ring", n.rt, UiKit.RingThin, UiKit.Alpha(wing, 0.35f), C, Vector2.zero, new Vector2(d - 18f, d - 18f));
                n.star = UiKit.Image("Star", n.rt, UiKit.Star5, wing, C, new Vector2(0, 1), new Vector2(40, 40));
            }
            else n.numeral = UiKit.Text("Tier", n.rt, Roman[u.tier - 1], true, 22, wing, TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(d, d));

            // A pearl on the rim when it can be bought right now.
            Vector2 rim = new Vector2(n.Radius * 0.78f, n.Radius * 0.78f);
            n.readyGlow = UiKit.Image("Ready Glow", n.rt, UiKit.Glow, UiKit.Alpha(Pearl, 0.4f), C, rim, new Vector2(32, 32));
            n.ready = UiKit.Image("Ready", n.rt, PearlSprite, Color.white, C, rim, new Vector2(15, 15));

            n.title = UiKit.Text("Title", n.rt, u.name, true, 17, Ink, TextAlignmentOptions.Center, C, new Vector2(0, -(n.Radius + 21f)), new Vector2(180, 24), 1f);
            n.title.textWrappingMode = TextWrappingModes.NoWrap;
            n.title.enableAutoSizing = true;
            n.title.fontSizeMin = 13f;
            n.title.fontSizeMax = 17f;
            n.costDot = UiKit.Image("Pearl", n.rt, PearlSprite, Color.white, C, new Vector2(-14, -(n.Radius + 42f)), new Vector2(14, 14));
            n.cost = UiKit.Text("Cost", n.rt, "", true, 15, Pearl, TextAlignmentOptions.Center, C, new Vector2(0, -(n.Radius + 41f)), new Vector2(184, 22), 1f);
            n.cost.textWrappingMode = TextWrappingModes.NoWrap;

            n.button = n.rt.gameObject.AddComponent<Button>();
            n.button.transition = Selectable.Transition.None;
            n.button.targetGraphic = hit;
            n.button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            n.button.onClick.AddListener(() => Buy(n));
            n.rt.gameObject.AddComponent<HoverSelect>();
        }

        void BuildDetail(Transform root)
        {
            Vector2 size = new Vector2(DetailW, TabAreaH);
            RectTransform card = UiKit.Rect("Detail", root, C, new Vector2(DetailX, TabAreaY), size);
            UiKit.Image("Back", card, UiKit.Rounded, Surface, C, Vector2.zero, size, true);
            dWash = UiKit.Image("Wash", card, UiKit.FadeDown, UiKit.Alpha(Gold, 0.08f), new Vector2(0.5f, 1f), new Vector2(0, -2), new Vector2(size.x - 8, 300));
            dEdge = UiKit.Image("Edge", card, UiKit.OutlineThin, Hairline, C, Vector2.zero, size, true);

            Vector2 medal = new Vector2(0, 236);
            dAura = UiKit.Image("Aura", card, UiKit.Glow, UiKit.Alpha(Gold, 0.12f), C, medal, new Vector2(280, 280));
            UiKit.Image("Disc", card, UiKit.Circle, Deep, C, medal, new Vector2(132, 132));
            dTrack = UiKit.Image("Track", card, UiKit.RingMid, UiKit.Alpha(Gold, 0.18f), C, medal, new Vector2(164, 164));
            dRing = UiKit.Image("Level", card, UiKit.RingMid, Gold, C, medal, new Vector2(164, 164));
            dRing.type = Image.Type.Filled;
            dRing.fillMethod = Image.FillMethod.Radial360;
            dRing.fillOrigin = (int)Image.Origin360.Top;
            dRing.fillClockwise = true;
            UiKit.Image("Inner", card, UiKit.RingThin, UiKit.Alpha(Ink, 0.12f), C, medal, new Vector2(112, 112));
            dIcon = UiKit.Image("Icon", card, UiKit.Circle, Color.white, C, medal, new Vector2(156, 156));
            dIcon.enabled = false;
            dNumeral = UiKit.Text("Numeral", card, "", true, 44, Gold, TextAlignmentOptions.Center, C, medal + new Vector2(0, 2), new Vector2(140, 140));
            dStar = UiKit.Image("Star", card, UiKit.Star5, Gold, C, medal + new Vector2(0, 2), new Vector2(66, 66));

            dWing = UiKit.Text("Wing", card, "", true, 14, Gold, TextAlignmentOptions.Center, C, new Vector2(0, 134), new Vector2(400, 22), 5f);
            dName = UiKit.Text("Name", card, "", true, 32, Ink, TextAlignmentOptions.Center, C, new Vector2(0, 100), new Vector2(400, 44), 2f);
            dName.textWrappingMode = TextWrappingModes.NoWrap;
            dName.enableAutoSizing = true;
            dName.fontSizeMin = 24f;
            dName.fontSizeMax = 32f;
            UiKit.Shadow(dName);
            dLevel = UiKit.Text("Level", card, "", true, 14, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 66), new Vector2(400, 20), 4f);
            for (int i = 0; i < dPips.Length; i++)
                dPips[i] = UiKit.Image("Pip " + (i + 1), card, UiKit.Diamond, Gold, C, new Vector2(0, 42), new Vector2(12, 12));

            // Effect now and next, in an inset box.
            UiKit.Image("Effect Box", card, UiKit.Rounded, new Color(0f, 0f, 0f, 0.22f), C, new Vector2(0, -60), new Vector2(392, 168), true, 1.6f);
            UiKit.Image("Effect Edge", card, UiKit.OutlineThin, UiKit.Alpha(Ink, 0.06f), C, new Vector2(0, -60), new Vector2(392, 168), true, 1.2f);
            UiKit.Text("Now Label", card, "NOW", true, 13, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 2), new Vector2(380, 18), 5f);
            dNow = UiKit.Text("Now", card, "", false, 20, Ink, TextAlignmentOptions.Center, C, new Vector2(0, -26), new Vector2(370, 34));
            UiKit.Image("Effect Rule", card, null, UiKit.Alpha(Ink, 0.07f), C, new Vector2(0, -60), new Vector2(330, 1));
            dNextLabel = UiKit.Text("Next Label", card, "NEXT", true, 13, Muted, TextAlignmentOptions.Center, C, new Vector2(0, -84), new Vector2(380, 18), 5f);
            dNext = UiKit.Text("Next", card, "", false, 20, Gold, TextAlignmentOptions.Center, C, new Vector2(0, -112), new Vector2(370, 34));
            foreach (TextMeshProUGUI e in new[] { dNow, dNext })
            {
                e.textWrappingMode = TextWrappingModes.NoWrap;
                e.enableAutoSizing = true;
                e.fontSizeMin = 14f;
                e.fontSizeMax = 20f;
            }

            buyRt = UiKit.Rect("Buy", card, C, new Vector2(0, -244), new Vector2(392, 62));
            buyBg = UiKit.Image("Back", buyRt, UiKit.Pill, Gold, C, Vector2.zero, new Vector2(392, 62), true, 1f);
            buyBg.raycastTarget = true;
            buyEdge = UiKit.Image("Edge", buyRt, UiKit.OutlineThin, Color.clear, C, Vector2.zero, new Vector2(392, 62), true, 0.8f);
            buyText = UiKit.Text("Label", buyRt, "", true, 21, DarkText, TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(372, 56), 3f);
            Bold(buyText);
            buyText.textWrappingMode = TextWrappingModes.NoWrap;
            Button b = buyRt.gameObject.AddComponent<Button>();
            b.targetGraphic = buyBg;
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(BuyShown);
            buyNote = UiKit.Text("Note", card, "", false, 16, Muted, TextAlignmentOptions.Center, C, new Vector2(0, -298), new Vector2(400, 24));
        }

        // ------------------------------------------------------------------ captain's log tab

        void BuildLog(Transform root)
        {
            // Summary card on the left.
            Vector2 size = new Vector2(408, TabAreaH);
            RectTransform card = UiKit.Rect("Summary", root, C, new Vector2(-626, TabAreaY), size);
            PanelBack(card, size, Gold);
            TextMeshProUGUI head = UiKit.Text("Heading", card, "CAPTAIN'S LOG", true, 24, Gold, TextAlignmentOptions.Center, C, new Vector2(0, 310), new Vector2(400, 32), 6f);
            UiKit.Shadow(head);
            UiKit.Text("Line", card, "Feats from your voyages. Each pays once.", false, 16, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 280), new Vector2(380, 24));

            Vector2 ringAt = new Vector2(0, 128);
            UiKit.Image("Ring Glow", card, UiKit.Glow, UiKit.Alpha(Gold, 0.035f), C, ringAt, new Vector2(340, 340));
            UiKit.Image("Ring Disc", card, UiKit.Circle, Deep, C, ringAt, new Vector2(196, 196));
            UiKit.Image("Ring Track", card, UiKit.RingMid, UiKit.Alpha(Gold, 0.16f), C, ringAt, new Vector2(214, 214));
            logRing = UiKit.Image("Ring", card, UiKit.RingMid, Gold, C, ringAt, new Vector2(214, 214));
            logRing.type = Image.Type.Filled;
            logRing.fillMethod = Image.FillMethod.Radial360;
            logRing.fillOrigin = (int)Image.Origin360.Top;
            logRing.fillClockwise = true;
            UiKit.Image("Ring Inner", card, UiKit.RingThin, UiKit.Alpha(Ink, 0.1f), C, ringAt, new Vector2(176, 176));
            logCount = UiKit.Text("Count", card, "", true, 64, Gold, TextAlignmentOptions.Center, C, ringAt + new Vector2(0, 14), new Vector2(180, 76));
            UiKit.Text("Of", card, "OF " + VoyageLog.All.Length + " LOGGED", true, 14, Muted, TextAlignmentOptions.Center, C, ringAt + new Vector2(0, -38), new Vector2(180, 22), 3f);

            // Two stats side by side in an inset box.
            UiKit.Image("Stats Box", card, UiKit.Rounded, new Color(0f, 0f, 0f, 0.22f), C, new Vector2(0, -74), new Vector2(372, 104), true, 1.6f);
            UiKit.Image("Stats Edge", card, UiKit.OutlineThin, UiKit.Alpha(Ink, 0.06f), C, new Vector2(0, -74), new Vector2(372, 104), true, 1.2f);
            UiKit.Text("Left Label", card, "STILL IN THE LOG", true, 12, Muted, TextAlignmentOptions.Center, C, new Vector2(-93, -54), new Vector2(180, 18), 3f);
            logLeft = UiKit.Text("Left", card, "", true, 22, Pearl, TextAlignmentOptions.Center, C, new Vector2(-93, -86), new Vector2(180, 32));
            UiKit.Text("Ready Label", card, "READY TO CLAIM", true, 12, Muted, TextAlignmentOptions.Center, C, new Vector2(93, -54), new Vector2(180, 18), 3f);
            logReady = UiKit.Text("Ready", card, "", true, 22, Gold, TextAlignmentOptions.Center, C, new Vector2(93, -86), new Vector2(180, 32));
            logReady.textWrappingMode = TextWrappingModes.NoWrap;
            logReady.enableAutoSizing = true;
            logReady.fontSizeMin = 14f;
            logReady.fontSizeMax = 22f;
            UiKit.Image("Split", card, null, UiKit.Alpha(Ink, 0.1f), C, new Vector2(0, -74), new Vector2(1, 64));

            claimAllRt = UiKit.Rect("Claim All", card, C, new Vector2(0, -208), new Vector2(372, 60));
            claimAllBg = UiKit.Image("Back", claimAllRt, UiKit.Pill, Gold, C, Vector2.zero, new Vector2(372, 60), true, 1f);
            claimAllBg.raycastTarget = true;
            claimAllEdge = UiKit.Image("Edge", claimAllRt, UiKit.OutlineThin, Color.clear, C, Vector2.zero, new Vector2(372, 60), true, 0.8f);
            claimAllText = UiKit.Text("Label", claimAllRt, "", true, 20, DarkText, TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(352, 54), 3f);
            Bold(claimAllText);
            claimAllText.textWrappingMode = TextWrappingModes.NoWrap;
            Button b = claimAllRt.gameObject.AddComponent<Button>();
            b.targetGraphic = claimAllBg;
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(ClaimAll);
            UiKit.Text("Rare", card, "Pearls are rare at sea.\nThe log is the surest place to find them.", false, 15, UiKit.Alpha(Muted, 0.8f), TextAlignmentOptions.Center, C, new Vector2(0, -300), new Vector2(370, 46));

            // Goals: two columns of six, filling the content area.
            float[] rowY = { 268f, 146f, 24f, -98f, -220f, -342f };
            for (int i = 0; i < LogRows; i++)
            {
                int column = i / 6, row = i % 6;
                logRows[i] = BuildLogRow(root, new Vector2(column == 0 ? -96f : 532f, rowY[row]));
            }
        }

        LogRow BuildLogRow(Transform parent, Vector2 position)
        {
            LogRow r = new LogRow();
            Vector2 size = new Vector2(612, 96);
            r.rt = UiKit.Rect("Goal", parent, C, position, size);
            r.group = r.rt.gameObject.AddComponent<CanvasGroup>();
            r.aura = UiKit.Image("Aura", r.rt, UiKit.Glow, Color.clear, C, Vector2.zero, new Vector2(720, 190));
            r.bg = UiKit.Image("Back", r.rt, UiKit.Rounded, Surface, C, Vector2.zero, size, true, 1.6f);
            r.bg.raycastTarget = true;
            r.edge = UiKit.Image("Edge", r.rt, UiKit.OutlineThin, Hairline, C, Vector2.zero, size, true, 1.1f);
            r.medal = UiKit.Image("Medal", r.rt, UiKit.Circle, Deep, L, new Vector2(18, 0), new Vector2(60, 60));
            if (Icon("log_default") != null) r.star = UiKit.Image("Icon", r.rt, Icon("log_default"), Color.white, L, new Vector2(10, 0), new Vector2(76, 76));
            else
            {
                UiKit.Image("Medal Ring", r.rt, UiKit.RingThin, UiKit.Alpha(Gold, 0.35f), L, new Vector2(18, 0), new Vector2(60, 60));
                r.star = UiKit.Image("Star", r.rt, UiKit.Star5, Gold, L, new Vector2(33, 1), new Vector2(30, 30));
            }
            r.title = UiKit.Text("Title", r.rt, "", true, 20, Ink, TextAlignmentOptions.Left, L, new Vector2(98, 14), new Vector2(250, 28), 1f);
            r.title.textWrappingMode = TextWrappingModes.NoWrap;
            r.title.enableAutoSizing = true;
            r.title.fontSizeMin = 14f;
            r.title.fontSizeMax = 20f;
            r.line = UiKit.Text("Line", r.rt, "", false, 15, Muted, TextAlignmentOptions.Left, L, new Vector2(98, -15), new Vector2(250, 24));
            r.line.textWrappingMode = TextWrappingModes.NoWrap;
            r.line.enableAutoSizing = true;
            r.line.fontSizeMin = 12f;
            r.line.fontSizeMax = 15f;
            r.progress = UiKit.Text("Progress", r.rt, "", true, 14, Muted, TextAlignmentOptions.Right, R, new Vector2(-136, 12), new Vector2(110, 22));
            RectTransform track = UiKit.Image("Track", r.rt, UiKit.Pill, new Color(1f, 1f, 1f, 0.025f), R, new Vector2(-136, -12), new Vector2(110, 4), true, 6f).rectTransform;
            r.fill = UiKit.Image("Fill", track, UiKit.Pill, Pearl, L, Vector2.zero, new Vector2(4, 4), true, 6f);
            r.chip = UiKit.Image("Chip", r.rt, UiKit.Pill, ChipDark, R, new Vector2(-16, 0), new Vector2(104, 38), true, 1.6f);
            r.chipEdge = UiKit.Image("Edge", r.chip.rectTransform, UiKit.OutlineThin, UiKit.Alpha(Pearl, 0.2f), C, Vector2.zero, new Vector2(104, 38), true, 1.4f);
            r.chipDot = UiKit.Image("Pearl", r.chip.rectTransform, PearlSprite, Color.white, L, new Vector2(22, 0), new Vector2(15, 15));
            r.reward = UiKit.Text("Reward", r.chip.rectTransform, "", true, 16, Pearl, TextAlignmentOptions.Center, C, new Vector2(4, 1), new Vector2(98, 34), 1f);
            r.reward.textWrappingMode = TextWrappingModes.NoWrap;
            Bold(r.reward);

            r.button = r.rt.gameObject.AddComponent<Button>();
            r.button.transition = Selectable.Transition.None;
            r.button.targetGraphic = r.bg;
            r.button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            r.button.onClick.AddListener(() => Claim(r));
            r.rt.gameObject.AddComponent<HoverSelect>();
            return r;
        }

        // ------------------------------------------------------------------ tide pact tab

        void BuildPact(Transform root)
        {
            pactNote = UiKit.Text("Note", root, "Each vow makes the sea harder and pays <color=#FF8C73>+25% score</color> and <color=#F2E6FF>+25% pearls</color>. Vows stay sworn until you release them.",
                                  false, 19, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 280), new Vector2(1500, 28));
            for (int i = 0; i < 3; i++)
            {
                int captured = i;
                Switch t = BuildToggle(root, "Vow " + (i + 1), new Vector2((i - 1) * 560, 64), new Vector2(536, 340), Coral, () => ToggleVow(captured));
                // Card layout: emblem on top, name, line, state pill at the bottom.
                UiKit.Image("Emblem Glow", t.button.transform, UiKit.Glow, UiKit.Alpha(Coral, 0.025f), C, new Vector2(0, 86), new Vector2(180, 180));
                Sprite vowArt = Icon("vow_" + TidePact.All[i].id);
                if (vowArt != null) t.emblem = UiKit.Image("Icon", t.button.transform, vowArt, Color.white, C, new Vector2(0, 88), new Vector2(120, 120));
                else
                {
                    t.emblem = UiKit.Image("Ring", t.button.transform, UiKit.RingMid, Coral, C, new Vector2(0, 92), new Vector2(88, 88));
                    UiKit.Text("Numeral", t.button.transform, Roman[i], true, 32, Coral, TextAlignmentOptions.Center, C, new Vector2(0, 94), new Vector2(88, 88));
                }
                t.title = UiKit.Text("Name", t.button.transform, "", true, 28, Ink, TextAlignmentOptions.Center, C, new Vector2(0, 2), new Vector2(480, 38), 4f);
                t.line = UiKit.Text("Line", t.button.transform, "", false, 19, UiKit.Alpha(Ink, 0.75f), TextAlignmentOptions.Center, C, new Vector2(0, -40), new Vector2(460, 30));
                t.pill = UiKit.Image("Pill", t.button.transform, UiKit.Pill, Coral, C, new Vector2(0, -116), new Vector2(170, 40), true, 1.4f);
                t.state = UiKit.Text("State", t.pill.rectTransform, "", true, 16, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(170, 40), 4f);
                Bold(t.state);
                Keycap(t.button.transform, (i + 1).ToString(), new Vector2(0f, 1f), new Vector2(30, -30));
                vows[i] = t;
            }
            pactSummary = UiKit.Text("Summary", root, "", true, 22, Coral, TextAlignmentOptions.Center, C, new Vector2(0, -158), new Vector2(1400, 32), 3f);

            daily = BuildToggle(root, "Daily Voyage", new Vector2(0, -300), new Vector2(1640, 112), Gold, ToggleDaily);
            Sprite dailyArt = Icon("daily");
            daily.emblem = dailyArt != null ? UiKit.Image("Icon", daily.button.transform, dailyArt, Color.white, L, new Vector2(20, 0), new Vector2(88, 88))
                                            : UiKit.Image("Moon", daily.button.transform, UiKit.Crescent, Gold, L, new Vector2(34, 0), new Vector2(52, 52));
            daily.title = UiKit.Text("Name", daily.button.transform, "", true, 26, Ink, TextAlignmentOptions.Left, L, new Vector2(120, 16), new Vector2(1100, 36), 4f);
            daily.line = UiKit.Text("Line", daily.button.transform, "", false, 18, UiKit.Alpha(Ink, 0.72f), TextAlignmentOptions.Left, L, new Vector2(120, -18), new Vector2(1100, 28));
            daily.pill = UiKit.Image("Pill", daily.button.transform, UiKit.Pill, Gold, R, new Vector2(-28, 0), new Vector2(140, 42), true, 1.4f);
            daily.state = UiKit.Text("State", daily.pill.rectTransform, "", true, 18, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(140, 42), 4f);
            Bold(daily.state);
            Keycap(daily.button.transform, "D", new Vector2(1f, 0.5f), new Vector2(-200, 0));
        }

        Switch BuildToggle(Transform parent, string name, Vector2 position, Vector2 size, Color c, UnityEngine.Events.UnityAction onClick)
        {
            Switch t = new Switch();
            RectTransform rt = UiKit.Rect(name, parent, C, position, size);
            t.aura = UiKit.Image("Aura", rt, UiKit.Glow, Color.clear, C, Vector2.zero, size + new Vector2(160, 160));
            t.bg = UiKit.Image("Back", rt, UiKit.Rounded, NodeColor, C, Vector2.zero, size, true);
            t.bg.raycastTarget = true;
            t.wash = UiKit.Image("Wash", rt, UiKit.FadeDown, UiKit.Alpha(c, 0.06f), new Vector2(0.5f, 1f), new Vector2(0, -2), new Vector2(size.x - 8, Mathf.Min(180f, size.y * 0.6f)));
            t.edge = UiKit.Image("Edge", rt, UiKit.OutlineThin, UiKit.Alpha(c, 0.2f), C, Vector2.zero, size, true);
            t.button = rt.gameObject.AddComponent<Button>();
            t.button.transition = Selectable.Transition.None;
            t.button.targetGraphic = t.bg;
            t.button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            t.button.onClick.AddListener(onClick);
            rt.gameObject.AddComponent<HoverSelect>();
            return t;
        }

        /// <summary>A small key hint drawn as a keycap.</summary>
        static void Keycap(Transform parent, string key, Vector2 anchor, Vector2 position)
        {
            UiKit.Image("Key Back", parent, UiKit.RoundedSmall, new Color(1f, 1f, 1f, 0.012f), anchor, position, new Vector2(30, 28), true, 1.4f);
            UiKit.Image("Key Edge", parent, UiKit.OutlineThin, UiKit.Alpha(Muted, 0.35f), anchor, position, new Vector2(30, 28), true, 1.4f);
            UiKit.Text("Key", parent, key, true, 14, UiKit.Alpha(Ink, 0.75f), TextAlignmentOptions.Center, anchor, position + new Vector2(0, 1), new Vector2(30, 28));
        }

        void BuildFooter()
        {
            UiKit.Image("Divider", content, UiKit.FadeSide, UiKit.Alpha(Gold, 0.18f), C, new Vector2(0, -428), new Vector2(1680, 2));
            detail = UiKit.Text("Detail", content, "", false, 19, Ink, TextAlignmentOptions.Center, C, new Vector2(0, -450), new Vector2(1240, 28));
            detail.textWrappingMode = TextWrappingModes.NoWrap;
            detail.enableAutoSizing = true;
            detail.fontSizeMin = 14f;
            detail.fontSizeMax = 19f;
            hint = UiKit.Text("Hint", content, "", false, 16, UiKit.Alpha(Muted, 0.85f), TextAlignmentOptions.Center, C, new Vector2(0, -476), new Vector2(1240, 24));

            wheel = CaptainWheel.Build(content, C, new Vector2(-824, -464), 0.9f);

            RectTransform rt = UiKit.Rect("Refund", content, C, new Vector2(752, -462), new Vector2(172, 40));
            refundButton = rt.gameObject;
            Image bg = UiKit.Image("Back", rt, UiKit.Pill, new Color(1f, 1f, 1f, 0.008f), C, Vector2.zero, new Vector2(172, 40), true, 1.3f);
            bg.raycastTarget = true;
            refundEdge = UiKit.Image("Edge", rt, UiKit.OutlineThin, UiKit.Alpha(Muted, 0.3f), C, Vector2.zero, new Vector2(172, 40), true, 0.9f);
            refundText = UiKit.Text("Label", rt, "REFUND ALL", true, 14, Muted, TextAlignmentOptions.Center, C, new Vector2(0, 1), new Vector2(164, 36), 3f);
            Button b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(Refund);
        }
    }
}
