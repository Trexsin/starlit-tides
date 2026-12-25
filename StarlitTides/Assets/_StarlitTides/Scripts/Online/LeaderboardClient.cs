// LeaderboardClient: sends scores to the online leaderboard and gets the top scores.
//
// The game never talks to the database directly. The database password would
// end up inside the .exe where anyone could find it. Instead it calls a small
// web API on Vercel, and only that API knows the password:
//
//   Unity  --HTTPS-->  Vercel (/api/scores)  -->  Neon Postgres database
//
// When a run starts, the API hands out a signed token holding the time on its own
// clock. The score is sent back with it, so the server knows the run really took as
// long as it says, and takes each run once (leaderboard-api/lib/run-token.js). A run
// that started without internet has no token and can't be posted.
//
// Usage (for example on the Game Over screen):
//   LeaderboardClient.Instance.SubmitScore("Mira", OnSubmitted);
//   LeaderboardClient.Instance.FetchTop(10, 0, OnTopScores);   // 0 = main board, else a daily seed
//
// Requests run in the background (coroutines). If there's no internet the
// game keeps working and only the online board is skipped.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace StarlitTides
{
    public class LeaderboardClient : MonoBehaviour
    {
        public static LeaderboardClient Instance { get; private set; }

        [Tooltip("The Vercel website address, without a / at the end.")]
        public string baseUrl = "https://starlit-tides.vercel.app";
        public int timeoutSeconds = 8;

        // One row of the leaderboard. The names match the JSON from the API.
        [Serializable]
        public class Entry
        {
            public int rank;
            public string name;
            public int score;
            public int orbs;
            public int distance;
            public int zone;
            public int pact;
            public string created_at;
        }

        // JsonUtility can't read a bare list, so the API wraps it: { "scores": [ ... ] }
        [Serializable] class EntryList { public Entry[] scores; }
        [Serializable] class StartBody { public int daily; public int pact; public string player; }
        [Serializable] class StartReply { public string token; }
        [Serializable] class SubmitBody { public string name; public int score; public int orbs; public int distance; public int duration; public string version; public int zone; public string run; }
        [Serializable] class SubmitReply { public int rank; public int score; }
        [Serializable] class ErrorReply { public string error; }

        public bool IsConfigured { get { return !string.IsNullOrEmpty(baseUrl); } }

        const string Offline = "This run started offline, so it can't go on the leaderboard.";
        const string NoConnection = "No connection to the leaderboard.";

        // The token of the run under way (null until it arrives), or why there is none.
        string runToken, noToken = Offline;
        /// <summary>The token of the run under way, or null (RunReporter sends it along).</summary>
        public string RunToken { get { return runToken; } }
        Coroutine starting;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable() { GameManager.OnRunStarted += HandleRunStarted; }
        void OnDisable() { GameManager.OnRunStarted -= HandleRunStarted; }

        void HandleRunStarted()
        {
            if (starting != null) StopCoroutine(starting);
            starting = null;
            runToken = null;
            noToken = Offline;
            if (IsConfigured) starting = StartCoroutine(GetRunToken());
        }

        // Three quick tries: the server allows a run to be at most 25 seconds older than its token.
        IEnumerator GetRunToken()
        {
            StartBody body = new StartBody();
            body.daily = DailyVoyage.RunSeed;
            body.pact = TidePact.RunLevel;
            body.player = RunReporter.PlayerId();
            string json = JsonUtility.ToJson(body);

            for (int attempt = 0; attempt < 3 && runToken == null; attempt++)
            {
                if (attempt > 0) yield return new WaitForSecondsRealtime(2f);
                using (UnityWebRequest request = Post("/api/runs", json))
                {
                    request.timeout = 5;
                    yield return request.SendWebRequest();

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        StartReply reply = Read<StartReply>(request);
                        if (reply != null && !string.IsNullOrEmpty(reply.token)) runToken = reply.token;
                    }
                    else if (request.responseCode == 400)
                    {
                        noToken = ReadError(request);   // (like a wrong date on a Daily Voyage: trying again won't help)
                        break;
                    }
                }
            }
            starting = null;
        }

        // Sends the run that just ended (reads it from ScoreManager).
        // onDone gets: success, rank, error message.
        public void SubmitScore(string playerName, Action<bool, int, string> onDone)
        {
            ScoreManager scores = ScoreManager.Instance;
            GameManager game = GameManager.Instance;
            string problem = null;
            if (scores == null || game == null || game.State != GameState.GameOver) problem = "No score to submit.";
            else if (!IsConfigured) problem = "Leaderboard address not set.";
            else if (RunGuard.Tampered) problem = "The game was changed while it ran, so this run can't be posted.";
            else if (RunGuard.Practice) problem = "This run used a testing shortcut, so it can't be posted.";
            if (problem != null)
            {
                if (onDone != null) onDone(false, 0, problem);
                return;
            }

            SubmitBody body = new SubmitBody();
            body.name = playerName;
            body.score = scores.Score;
            body.orbs = scores.OrbsCollected;
            body.distance = Mathf.FloorToInt(scores.Distance);
            body.duration = Mathf.Max(1, Mathf.CeilToInt(game.RunTime));
            body.version = Application.version;
            // Zone reached (1-based). The daily seed and pact level are in the token.
            body.zone = VoyageDirector.Instance != null ? VoyageDirector.Instance.Stage + 1 : 0;

            StartCoroutine(PostScore(body, onDone));
        }

        // Downloads the best scores. onDone gets: success, list of entries, error message.
        public void FetchTop(int limit, int daily, Action<bool, List<Entry>, string> onDone)
        {
            if (!IsConfigured)
            {
                if (onDone != null) onDone(false, new List<Entry>(), "Leaderboard address not set.");
                return;
            }
            StartCoroutine(GetTopScores(Mathf.Clamp(limit, 1, 50), daily, onDone));
        }

        IEnumerator GetTopScores(int limit, int daily, Action<bool, List<Entry>, string> onDone)
        {
            using (UnityWebRequest request = UnityWebRequest.Get(baseUrl + "/api/scores?limit=" + limit + (daily != 0 ? "&daily=" + daily : "")))
            {
                request.timeout = timeoutSeconds;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    if (onDone != null) onDone(false, new List<Entry>(), ReadError(request));
                    yield break;
                }

                EntryList list = Read<EntryList>(request);
                List<Entry> entries = new List<Entry>();
                if (list != null && list.scores != null) entries.AddRange(list.scores);
                if (onDone != null) onDone(list != null, entries, list != null ? null : NoConnection);
            }
        }

        IEnumerator PostScore(SubmitBody body, Action<bool, int, string> onDone)
        {
            while (starting != null) yield return null;   // a very short run: its token is still on the way
            if (runToken == null)
            {
                if (onDone != null) onDone(false, 0, noToken);
                yield break;
            }
            body.run = runToken;

            using (UnityWebRequest request = Post("/api/scores", JsonUtility.ToJson(body)))
            {
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    if (onDone != null) onDone(false, 0, ReadError(request));
                    yield break;
                }

                SubmitReply reply = Read<SubmitReply>(request);
                if (onDone != null) onDone(reply != null, reply != null ? reply.rank : 0, reply != null ? null : NoConnection);
            }
        }

        UnityWebRequest Post(string path, string json)
        {
            UnityWebRequest request = new UnityWebRequest(baseUrl + path, UnityWebRequest.kHttpVerbPOST);
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = timeoutSeconds;
            return request;
        }

        // The reply as an object, or null if it isn't the API's JSON (a hotel or campus Wi-Fi
        // sign-in page answers "OK" to everything).
        static T Read<T>(UnityWebRequest request) where T : class
        {
            try { return JsonUtility.FromJson<T>(request.downloadHandler.text); }
            catch (ArgumentException) { return null; }
        }

        // Uses the API's own message when there is one (like "Name must be 1-16 letters...").
        static string ReadError(UnityWebRequest request)
        {
            ErrorReply reply = request.downloadHandler != null ? Read<ErrorReply>(request) : null;
            if (reply != null && !string.IsNullOrEmpty(reply.error)) return reply.error;
            if (request.result == UnityWebRequest.Result.ConnectionError) return NoConnection;
            return request.error;
        }
    }
}
