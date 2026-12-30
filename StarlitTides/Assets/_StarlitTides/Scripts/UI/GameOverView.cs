// GameOverView: the end-of-run screen.
// Shows the run's stats next to your bests, "NEW HIGH SCORE!", a name box to
// send your score to the global leaderboard, and the world's top 10.

using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public class GameOverView : MonoBehaviour
    {
        public TextMeshProUGUI newBestText;
        public TextMeshProUGUI statsText;
        public TMP_InputField nameInput;
        public Button submitButton;
        public TextMeshProUGUI statusText;
        public TextMeshProUGUI topScoresText;

        bool submitted;
        bool submitting;
        CaptainWheel wheel;
        GameObject nameLabel;

        void Awake()
        {
            submitButton.onClick.AddListener(Submit);
            // Only the characters the leaderboard accepts (letters, numbers, space, _ . -).
            nameInput.onValidateInput = (text, index, c) => NameChar(c) ? c : '\0';
        }

        // The wheel goes under the name box, where the reply to a sent score used to be. The reply now
        // takes the place of the line above the box.
        void BuildWheel()
        {
            RectTransform status = statusText.rectTransform;
            Transform label = status.parent.Find("Name Label");
            if (label != null)
            {
                nameLabel = label.gameObject;
                status.anchoredPosition = ((RectTransform)label).anchoredPosition;
            }
            wheel = CaptainWheel.Build(status.parent, new Vector2(0.5f, 0f), new Vector2(-304f, 47f), 1.12f);
        }

        static bool NameChar(char c)
        {
            return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == ' ' || c == '_' || c == '.' || c == '-';
        }

        // A saved name from before the filter may hold other characters: drop them.
        static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            StringBuilder s = new StringBuilder(name.Length);
            foreach (char c in name) if (NameChar(c)) s.Append(c);
            return s.ToString();
        }

        void Update()
        {
            // While typing a name, keys like R and P must not restart or open photo mode.
            StarlitInput.TextFieldFocused = nameInput.isFocused;
            bool banned = RunReporter.BanNotice != null;
            submitButton.interactable = !submitted && !submitting && !banned && nameInput.text.Trim().Length > 0;
            if (nameLabel != null) nameLabel.SetActive(statusText.text.Length == 0);
            // (the server's answer about this run can come in while the screen is already open)
            if (banned && !submitting && statusText.text.Length == 0) statusText.text = "<color=#FF8A8A>" + RunReporter.BanNotice + "</color>";
        }

        void OnDisable()
        {
            StarlitInput.TextFieldFocused = false;
        }

        // Called by the UIManager when the screen opens.
        public void Show()
        {
            HighScoreManager scores = HighScoreManager.Instance;
            if (scores == null) return;
            HighScoreManager.RunStats run = scores.LastRun;

            if (wheel == null) BuildWheel();
            wheel.TurnThroughRun(CaptainLevel.RunEarned, CaptainLevel.Xp);

            newBestText.gameObject.SetActive(scores.LastRunWasBest);

            StringBuilder s = new StringBuilder();
            // <pos=..> lines the numbers up in a column.
            s.AppendLine("<color=#FFD27A>SCORE</color><pos=55%>" + run.score.ToString("N0") + "   <size=75%><color=#8FA3C7>best " + scores.BestScore.ToString("N0") + "</color></size>");
            s.AppendLine("<color=#7FE8FF>ORBS</color><pos=55%>" + run.orbs);
            s.AppendLine("<color=#7FE8FF>DISTANCE</color><pos=55%>" + run.distance.ToString("N0") + " m");
            s.AppendLine("<color=#7FE8FF>TIME</color><pos=55%>" + (run.seconds / 60) + ":" + (run.seconds % 60).ToString("00"));
            s.AppendLine("<color=#7FE8FF>BEST COMBO</color><pos=55%>" + run.bestCombo);
            s.AppendLine("<color=#7FE8FF>NEAR MISSES</color><pos=55%>" + run.nearMisses);
            if (DailyVoyage.IsDailyRun || TidePact.RunLevel > 0)
                s.AppendLine("<color=#7FE8FF>VOYAGE</color><pos=55%>" + (DailyVoyage.IsDailyRun ? "Daily " + DailyVoyage.Label(DailyVoyage.RunSeed) : "Open sea") + (TidePact.RunLevel > 0 ? "  <color=#FF8C73>Pact " + TidePact.RunLevel + "</color>" : ""));
            s.AppendLine("<color=#F2E6FF>PEARLS</color><pos=55%>+" + Pearls.RunEarned + "   <size=75%><color=#8FA3C7>" + Pearls.Total + " in the harbour</color></size>");
            if (CaptainLevel.News.Length > 0) s.AppendLine("<size=80%><color=#FFD27A>" + CaptainLevel.News + "</color></size>");
            if (SkinForms.News.Length > 0) s.AppendLine("<size=80%><color=#FFD27A>" + SkinForms.News + "</color></size>");
            // The run ended in a zone the harbour isn't ready for: say so, and what it takes.
            int missing = Harbour.RunShortfall;
            if (missing > 0 && VoyageDirector.Instance != null)
                s.AppendLine("<size=80%><color=#C9A6FF>The deep was too strong. Invest " + missing + (missing == 1 ? " more pearl" : " more pearls") + " for " + VoyageDirector.Instance.Current.name + ".</color></size>");
            statsText.enableAutoSizing = true;
            statsText.fontSizeMax = 34f;
            statsText.fontSizeMin = 24f;
            statsText.text = s.ToString();

            submitted = false;
            submitting = false;
            nameInput.text = CleanName(scores.PlayerName);
            statusText.text = "";
            topScoresText.text = "Loading...";
            RefreshTopScores();
        }

        void RefreshTopScores()
        {
            LeaderboardClient client = LeaderboardClient.Instance;
            if (client == null)
            {
                topScoresText.text = "(leaderboard not set up)";
                return;
            }
            client.FetchTop(10, DailyVoyage.RunSeed, ShowTopScores);
        }

        void ShowTopScores(bool ok, List<LeaderboardClient.Entry> entries, string error)
        {
            if (!ok)
            {
                topScoresText.text = "<color=#8FA3C7>" + error + "</color>";
                return;
            }
            if (entries.Count == 0)
            {
                topScoresText.text = "<color=#8FA3C7>Be the first on the board!</color>";
                return;
            }
            StringBuilder s = new StringBuilder();
            if (DailyVoyage.IsDailyRun) s.AppendLine("<color=#FFD27A>DAILY VOYAGE " + DailyVoyage.Label(DailyVoyage.RunSeed) + "</color>");
            foreach (LeaderboardClient.Entry e in entries)
                s.AppendLine("<color=#8FA3C7>" + e.rank + ".</color>  " + CleanName(e.name) + (e.pact > 0 ? "  <size=70%><color=#FF8C73>PACT " + e.pact + "</color></size>" : "") + "<pos=75%>" + e.score.ToString("N0"));
            topScoresText.text = s.ToString();
        }

        void Submit()
        {
            LeaderboardClient client = LeaderboardClient.Instance;
            if (client == null || submitted || submitting) return;

            string playerName = nameInput.text.Trim();
            if (HighScoreManager.Instance != null) HighScoreManager.Instance.PlayerName = playerName;

            submitting = true;
            statusText.text = "Sending...";
            client.SubmitScore(playerName, (ok, rank, error) =>
            {
                submitting = false;
                submitted = ok;
                statusText.text = ok ? "You're <color=#FFD27A>#" + rank + "</color> in the world!" : "<color=#FF8A8A>" + error + "</color>";
                if (ok) RefreshTopScores();
            });
        }
    }
}
