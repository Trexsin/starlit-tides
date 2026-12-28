// HudView: the in-game heads-up display.
//
//   top-left   circular light meter (fills and changes colour, pulses when low)
//   top-right  score (counts up smoothly), best score, Starburst
//   centre     pop-up messages (near miss, storm, whale...), zone banner, and
//              the combo just above the boat (ComboHud: livelier as it climbs)
//   bottom     photo-mode hint, optional FPS counter
//
// HudSkin sets the look and layout at start; XpHud and VoyageHud add the
// level, abilities and voyage progress.

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public class HudView : MonoBehaviour
    {
        [Header("Light meter")]
        public LightMeter lightMeter;
        public Image meterFill;
        public Image meterGlow;
        public TextMeshProUGUI meterText;
        /// <summary>The outer reserve arc (HudSkin builds it): extra light the lantern can hold (Deep Lantern),
        /// its dim track the size of the extra room, its fill the light held above 100%.</summary>
        [System.NonSerialized] public Image reserveTrack, reserveFill;
        [Tooltip("'-25% LIGHT' under the meter when the boat hits something.")]
        public TextMeshProUGUI damageText;

        [Header("Score")]
        public TextMeshProUGUI scoreText;
        public TextMeshProUGUI bestText;

        [Header("Combo and Starburst")]
        public CanvasGroup comboGroup;
        public TextMeshProUGUI comboText;
        public Image comboBar;
        public CanvasGroup starburstGroup;
        public Image starburstBar;

        [Header("Messages")]
        public TextMeshProUGUI popupText;
        public TextMeshProUGUI infoText;
        public TextMeshProUGUI fpsText;

        [Header("Voyage zone banner")]
        public TextMeshProUGUI zoneTitle;
        public TextMeshProUGUI zoneSubtitle;
        public float bannerTime = 4.2f;

        /// <summary>Soft streaks behind the pop-up and the zone banner (made by HudSkin).</summary>
        [System.NonSerialized] public Image popupBacking, zoneBacking;
        /// <summary>The centre-screen combo display (made by HudSkin); when set it runs the combo group.</summary>
        [System.NonSerialized] public ComboHud comboFx;

        public static HudView Instance { get; private set; }

        static readonly Color FullColor = new Color(0.35f, 0.95f, 1f);
        static readonly Color LowColor = new Color(1f, 0.35f, 0.35f);
        static readonly Color ReserveColor = new Color(1f, 0.82f, 0.45f);

        float shownScore;
        // Last values written to the texts, so a string is only built when the number changes.
        int meterPercent = -1, scoreShown = -1, bestShown = -1;
        float popupTime = -10f, popupHeld;
        float fps, fpsTime, fpsSlowest;
        int fpsFrames;
        bool fpsStyled;
        Color fpsBaseColor;
        float bannerStart = -100f;
        float damageTime = -100f;
        LightMeter subscribed;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            HudSkin.Apply(this);
        }

        void OnEnable()
        {
            VoyageDirector.OnZoneStarted += HandleZone;
            NearMissDetector.OnNearMiss += HandleNearMiss;
            PowerUpManager.OnStarburstStarted += HandleStarburst;
            WeatherManager.OnWeatherChanged += HandleWeather;
            WhaleEvent.OnWarning += HandleWhale;
            ComboSystem.OnComboEnded += HandleComboLost;
            if (lightMeter != null) { lightMeter.OnDamaged += HandleDamage; subscribed = lightMeter; }
        }

        void OnDisable()
        {
            VoyageDirector.OnZoneStarted -= HandleZone;
            NearMissDetector.OnNearMiss -= HandleNearMiss;
            PowerUpManager.OnStarburstStarted -= HandleStarburst;
            WeatherManager.OnWeatherChanged -= HandleWeather;
            WhaleEvent.OnWarning -= HandleWhale;
            ComboSystem.OnComboEnded -= HandleComboLost;
            if (subscribed != null) { subscribed.OnDamaged -= HandleDamage; subscribed = null; }
        }

        // A collision: flash the meter red and show what it cost.
        void HandleDamage(float amount)
        {
            damageTime = Time.unscaledTime;
            if (damageText != null) damageText.text = "-" + Mathf.RoundToInt(amount * 100f) + "% LIGHT";
        }

        void HandleNearMiss(int points) { if (Time.unscaledTime >= popupHeld) Popup("NEAR MISS  +" + points); }
        void HandleStarburst() { Popup("<color=#FFD27A>STARBURST</color>  x2"); }
        void HandleWhale() { Popup("Something stirs beneath the tide..."); }
        void HandleComboLost(int combo) { if (combo >= 5 && Time.unscaledTime >= popupHeld) Popup("Combo lost"); }
        void HandleWeather(Weather weather)
        {
            // With the voyage, the zone banner already says what's coming.
            if (VoyageDirector.Instance != null) return;
            if (weather == Weather.Storm) Popup("A storm is rolling in...");
            if (weather == Weather.Aurora) Popup("The aurora awakens");
        }

        void HandleZone(VoyageDirector.Zone zone, int voyage)
        {
            if (zoneTitle == null) return;
            if (ZoneTitleCard.Instance != null && ZoneTitleCard.Instance.CanShow(zone)) return;   // the horizon title does it
            zoneTitle.text = zone.name.ToUpper();   // the zone's name only, no number or subtitle
            if (zoneSubtitle != null) zoneSubtitle.text = "";
            bannerStart = Time.unscaledTime;
        }

        public void Popup(string message)
        {
            if (popupText == null) return;
            popupText.text = message;
            popupTime = Time.unscaledTime;
            popupHeld = 0f;
        }

        /// <summary>A popup that stays up this many seconds, and that near misses and lost combos don't replace.</summary>
        public void PopupHeld(string message, float seconds)
        {
            Popup(message);
            popupHeld = Time.unscaledTime + seconds;
        }

        /// <summary>Has nothing been said for this many seconds?</summary>
        public bool IsQuiet(float seconds) { return Time.unscaledTime >= popupHeld && Time.unscaledTime - popupTime >= 1.9f + seconds; }

        /// <summary>Adds to the popup on screen if it went up a moment ago, otherwise shows a new one.</summary>
        public void PopupAppend(string message, float within = 1f)
        {
            if (popupText != null && Time.unscaledTime - popupTime < within && !string.IsNullOrEmpty(popupText.text))
            {
                popupText.text += "  " + message;
                popupTime = Time.unscaledTime;
            }
            else Popup(message);
        }

        /// <summary>A minor popup: shown only if no other message went up in the last 'quiet' seconds.</summary>
        public void PopupIfQuiet(string message, float quiet = 3f)
        {
            if (Time.unscaledTime - popupTime < quiet) return;
            Popup(message);
        }

        void Update()
        {
            UpdateLightMeter();
            UpdateScore();
            UpdateComboAndStarburst();
            UpdateMessages();
        }

        void UpdateLightMeter()
        {
            if (lightMeter == null) return;
            float held = Mathf.Max(0f, lightMeter.SmoothValue);
            float light = Mathf.Clamp01(held);
            float room = Mathf.Max(0f, lightMeter.MaxValue - 1f);
            if (reserveTrack != null)
            {
                bool show = room > 0.001f;
                reserveTrack.enabled = show;
                reserveFill.enabled = show;
                if (show)
                {
                    reserveTrack.fillAmount = Mathf.Min(1f, room);
                    reserveFill.fillAmount = Mathf.Clamp(held - 1f, 0f, Mathf.Min(1f, room));
                    // The reserve glows brighter while it holds light.
                    Color r = ReserveColor; r.a = held > 1f ? 1f : 0.85f;
                    reserveFill.color = r;
                }
            }
            Color color = Color.Lerp(LowColor, FullColor, Mathf.InverseLerp(0.1f, 0.6f, light));

            // Just hit: the ring flashes red and gives a little jolt, and "-25% LIGHT" fades out below it.
            float hit = 1f - Mathf.Clamp01((Time.unscaledTime - damageTime) / 0.7f);
            color = Color.Lerp(color, LowColor, hit);
            meterFill.transform.parent.localScale = Vector3.one * (1f + 0.12f * hit * hit);
            if (damageText != null)
            {
                float age = Time.unscaledTime - damageTime;
                Color c = damageText.color;
                c.a = age < 1.6f ? 1f - Mathf.Clamp01((age - 0.8f) / 0.8f) : 0f;
                damageText.color = c;
                damageText.rectTransform.anchoredPosition = new Vector2(0f, -122f - Mathf.Min(age, 1.6f) * 12f);
            }

            meterFill.fillAmount = light;
            meterFill.color = color;
            int percent = Mathf.RoundToInt(held * 100f);
            if (percent != meterPercent)
            {
                meterPercent = percent;
                meterText.text = percent.ToString();
            }

            // The glow behind the ring breathes; faster and stronger when the light is low.
            float danger = 1f - Mathf.Clamp01(light / 0.3f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (2f + danger * 8f));
            Color glow = color;
            glow.a = Mathf.Lerp(0.25f, 0.6f, light) + danger * pulse * 0.4f;
            meterGlow.color = glow;
        }

        void UpdateScore()
        {
            ScoreManager score = ScoreManager.Instance;
            if (score == null) return;

            // Count up smoothly instead of jumping.
            shownScore = Mathf.Lerp(shownScore, score.Score, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            if (Mathf.Abs(score.Score - shownScore) < 1f) shownScore = score.Score;
            int shown = Mathf.RoundToInt(shownScore);
            if (shown != scoreShown)
            {
                scoreShown = shown;
                scoreText.text = shown.ToString("N0");
            }

            HighScoreManager best = HighScoreManager.Instance;
            if (best == null) return;
            int bestNow = Mathf.RoundToInt(Mathf.Max(best.BestScore, score.Score));
            if (bestNow != bestShown)
            {
                bestShown = bestNow;
                bestText.text = "BEST  " + bestNow.ToString("N0");
            }
        }

        void UpdateComboAndStarburst()
        {
            ComboSystem combo = ComboSystem.Instance;
            bool showCombo = combo != null && combo.Combo >= 2;
            if (comboFx == null) comboGroup.alpha = Mathf.MoveTowards(comboGroup.alpha, showCombo ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            if (showCombo && comboFx == null)
            {
                comboText.text = "x" + combo.Multiplier.ToString("0.0") + "  <size=70%>COMBO " + combo.Combo + "</size>";
                comboBar.fillAmount = combo.TimeLeft01;
            }

            PowerUpManager power = PowerUpManager.Instance;
            bool showStarburst = power != null && power.StarburstActive;
            starburstGroup.alpha = Mathf.MoveTowards(starburstGroup.alpha, showStarburst ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            if (showStarburst) starburstBar.fillAmount = power.StarburstTimeLeft01;
        }

        void UpdateMessages()
        {
            // Centre-screen text gives way to the level-up cards.
            GameManager game = GameManager.Instance;
            float centre = game != null && game.State == GameState.LevelUp ? 0f : 1f;

            // Pop-ups: fade in fast, hold, fade out.
            float age = Time.unscaledTime - popupTime;
            float alpha = age < 0.15f ? age / 0.15f : 1f - Mathf.Clamp01((age - Mathf.Max(1.4f, popupHeld - popupTime - 0.5f)) / 0.5f);
            popupText.alpha = Mathf.Clamp01(alpha) * centre;
            popupText.transform.localScale = Vector3.one * (1f + Mathf.Max(0f, 0.15f - age) * 2f);
            // (The zone title stands right where the pop-ups do: they move below it meanwhile.)
            float below = 150f * ZoneTitleCard.Alpha;
            popupText.rectTransform.anchoredPosition = new Vector2(0f, 196f - below + Mathf.Clamp01(age / 1.9f) * 14f);
            if (popupBacking != null)
            {
                Color pb = popupBacking.color; pb.a = popupText.alpha * 0.55f;
                popupBacking.color = pb;
                popupBacking.rectTransform.anchoredPosition = new Vector2(0f, 196f - below);
            }

            // Zone banner: fades in, holds, fades out.
            if (zoneTitle != null)
            {
                float b = Time.unscaledTime - bannerStart;
                float a = b < 0.4f ? b / 0.4f : 1f - Mathf.Clamp01((b - bannerTime) / 0.8f);
                zoneTitle.alpha = Mathf.Clamp01(a) * centre;
                zoneTitle.transform.localScale = Vector3.one * (1f + Mathf.Max(0f, 0.4f - b) * 0.25f);
                if (zoneSubtitle != null) zoneSubtitle.alpha = Mathf.Clamp01(a) * 0.9f * centre;
                if (zoneBacking != null)
                {
                    Color zb = zoneBacking.color; zb.a = zoneTitle.alpha * 0.5f;
                    zoneBacking.color = zb;
                }
            }

            bool showFps = SettingsManager.Instance != null && SettingsManager.Instance.ShowFps;
            fpsText.enabled = showFps;
            if (showFps)
            {
                // The average hides hitches (one 100 ms frame barely moves it), so the
                // counter also shows the slowest frame of the last half second, in amber
                // when it was long enough to see.
                float realDt = FramePacer.Instance != null ? FramePacer.RealDeltaTime : Time.unscaledDeltaTime;
                fpsFrames++;
                fpsTime += realDt;
                fpsSlowest = Mathf.Max(fpsSlowest, realDt);
                if (fpsTime >= 0.5f)
                {
                    fps = fpsFrames / fpsTime;
                    double hz = Screen.currentResolution.refreshRateRatio.value;
                    float interval = 1f / (float)(hz > 1.0 ? hz : 60.0);
                    bool hitch = fpsSlowest > interval * 1.7f;
                    fpsText.text = Mathf.RoundToInt(fps) + " FPS   slowest " + Mathf.RoundToInt(fpsSlowest * 1000f) + " ms";
                    if (!fpsStyled)
                    {
                        fpsStyled = true;
                        fpsBaseColor = fpsText.color;
                        fpsText.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                        fpsText.rectTransform.sizeDelta = new Vector2(Mathf.Max(fpsText.rectTransform.sizeDelta.x, 420f), fpsText.rectTransform.sizeDelta.y);
                    }
                    fpsText.color = hitch ? new Color(1f, 0.72f, 0.3f, fpsBaseColor.a) : fpsBaseColor;
                    fpsFrames = 0; fpsTime = 0f; fpsSlowest = 0f;
                }
            }
        }
    }
}
