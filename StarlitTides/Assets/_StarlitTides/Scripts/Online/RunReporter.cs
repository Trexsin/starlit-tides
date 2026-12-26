// RunReporter: tells the server about every run, for the data portal (leaderboard-api/public/portal).
//
// The leaderboard only knows the runs players chose to post. This reports all of them:
// when a run starts, at every new zone and when it ends, always the whole run so far.
//
// - No internet: runs wait in a small file (runs_waiting.json, next to the save) and are
//   sent the next time there is a connection.
// - The game was closed mid-run: the file still has the run, and it is sent on the next
//   launch as "left".
// - Who played: a random number made up on the first launch. Never the device's own
//   serial number, and nothing about the person except the name they typed for the
//   leaderboard. The device's model and system version go along.
// - Tampering that RunGuard noticed goes along too. If the server's ban bot bans the player,
//   its answer says so (BanNotice).
//
// It makes its own object when the game loads and outlives scene reloads, so the scene
// doesn't need it. Everything runs in the background; if it fails, the game never notices.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace StarlitTides
{
    public class RunReporter : MonoBehaviour
    {
        const string PlayerKey = "ST_PlayerId";
        const int MaxWaiting = 200;          // runs kept while offline (the oldest go first)
        const float TokenWait = 4f;          // the first report waits this long, so the run's token can go with it
        const float RetryDelay = 60f;
        const float SaveEvery = 15f;         // a crash loses no more of the run than this
        const string Sailing = "sailing", Sunk = "sunk", Left = "left";

        // One run. The names match the JSON the API reads (leaderboard-api/lib/run-log.js).
        [Serializable]
        class Run
        {
            public string id, player, name, platform, device, os, version, outcome, sunkBy, flag, tamper, incident, boat, cards, run;
            public long started;             // the player's own clock, Unix seconds
            public int daily, pact, score, orbs, distance, duration, zone, level, bestCombo, nearMisses, bosses, pearls;
            public bool unsent;              // something changed since the server last heard of it
        }

        [Serializable] class Waiting { public List<Run> runs = new List<Run>(); }

        [Serializable] class Reply { public bool banned; public string message; }

        /// <summary>What to tell a banned player, or null. Every answer from the server brings it up to date.</summary>
        public static string BanNotice { get; private set; }

        static RunReporter instance;

        Waiting waiting = new Waiting();
        Run current;                         // the run under way, or null
        string address;
        float nextSend, nextSnapshot, nextSave;
        bool sending;

        static string FilePath
        {
            get { return Path.Combine(Application.persistentDataPath, "runs_waiting" + (Application.isEditor ? "_editor" : "") + ".json"); }
        }

        // Automated runs (builds, tests, the diagnostics tour) aren't players.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null || Application.isBatchMode) return;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-starlitDiag") >= 0) return;
            var go = new GameObject("Run Reporter");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<RunReporter>();
        }

        void Awake()
        {
            Load();
            GameManager.OnRunStarted += HandleRunStarted;
            GameManager.OnStateChanged += HandleState;
            GameManager.OnGameOver += HandleGameOver;
            VoyageDirector.OnZoneStarted += HandleZoneStarted;
            BossDirector.OnBossCalmed += HandleBossCalmed;
        }

        void OnDestroy()
        {
            GameManager.OnRunStarted -= HandleRunStarted;
            GameManager.OnStateChanged -= HandleState;
            GameManager.OnGameOver -= HandleGameOver;
            VoyageDirector.OnZoneStarted -= HandleZoneStarted;
            BossDirector.OnBossCalmed -= HandleBossCalmed;
            if (instance == this) instance = null;
        }

        // ------------------------------------------------------------------ the run

        void HandleRunStarted()
        {
            End(Left);   // (a run that was restarted from the pause menu)

            // The other systems may not have reset themselves yet, so nothing is read from them here.
            current = new Run
            {
                id = Guid.NewGuid().ToString("N"),
                player = PlayerId(),
                platform = PlatformName(),
                device = SystemInfo.deviceModel,
                os = SystemInfo.operatingSystem,
                version = Application.version,
                started = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                outcome = Sailing,
                daily = DailyVoyage.RunSeed,
                pact = TidePact.RunLevel,
                boat = BoatSkins.Equipped.name,
                unsent = true,
            };
            waiting.runs.Add(current);
            if (waiting.runs.Count > MaxWaiting) waiting.runs.RemoveRange(0, waiting.runs.Count - MaxWaiting);
            Save();
            nextSnapshot = Time.unscaledTime + 1f;
            nextSave = Time.unscaledTime + SaveEvery;
            nextSend = Time.unscaledTime + TokenWait;
        }

        void HandleZoneStarted(VoyageDirector.Zone zone, int voyage)
        {
            if (current == null || current.duration == 0) return;   // (the first zone starts with the run)
            Report();
        }

        void HandleBossCalmed(Boss boss) { if (current != null) current.bosses++; }

        // The light just ran out: what took the last of it is known now, the final pearls only at OnGameOver.
        void HandleState(GameState state)
        {
            if (current == null) return;
            if (state == GameState.Playing) current.sunkBy = "";   // (revived)
            if (state != GameState.GameOver) return;
            Snapshot();
            // Not "sunk" while the run can still be revived: for the server that is the end, and a higher
            // score posted later would look made up.
            if (!GameManager.Instance.CanRevive) current.outcome = Sunk;
            current.sunkBy = LastBlow();
            Save();
        }

        void HandleGameOver()
        {
            if (current == null) return;
            Snapshot();
            End(Sunk);
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (current != null && now >= nextSnapshot)
            {
                nextSnapshot = now + 1f;
                // Back to the menu, or a retry from the pause screen: the run's scene was reloaded.
                if (GameManager.Instance == null || GameManager.Instance.State == GameState.Menu) End(current.outcome == Sunk ? Sunk : Left);
                else if (GameManager.Instance.State != GameState.GameOver) Snapshot();
            }
            if (current != null && now >= nextSave)
            {
                nextSave = now + SaveEvery;
                Save();
            }
            if (!sending && now >= nextSend) SendNext();
        }

        // Phones close games in the background without a word, so the file is brought up to date first.
        void OnApplicationPause(bool paused) { if (paused) Report(); }
        void OnApplicationQuit()
        {
            if (current == null) return;
            Snapshot();
            if (current.outcome == Sailing) current.outcome = Left;
            current.unsent = true;
            Save();   // sent on the next launch
        }

        void Report()
        {
            if (current == null) return;
            Snapshot();
            current.unsent = true;
            Save();
        }

        void End(string outcome)
        {
            if (current == null) return;
            current.outcome = outcome;
            current.unsent = true;
            current = null;
            Save();
            nextSend = Mathf.Min(nextSend, Time.unscaledTime);
        }

        // Reads the run as it stands. The game's systems keep their numbers until the scene reloads.
        void Snapshot()
        {
            GameManager game = GameManager.Instance;
            ScoreManager score = ScoreManager.Instance;
            if (current == null || game == null || score == null || game.State == GameState.Menu || game.State == GameState.Intro) return;

            current.duration = Mathf.CeilToInt(game.RunTime);
            current.score = score.Score;
            current.orbs = score.OrbsCollected;
            current.distance = Mathf.FloorToInt(score.Distance);
            current.bestCombo = score.BestCombo;
            current.nearMisses = score.NearMisses;
            current.pearls = Pearls.RunEarned;
            if (VoyageDirector.Instance != null) current.zone = VoyageDirector.Instance.Stage + 1;
            if (LevelSystem.Instance != null) current.level = LevelSystem.Instance.Level;
            if (HighScoreManager.Instance != null) current.name = HighScoreManager.Instance.PlayerName;
            if (LeaderboardClient.Instance != null && LeaderboardClient.Instance.RunToken != null) current.run = LeaderboardClient.Instance.RunToken;
            current.flag = RunGuard.Tampered ? "changed" : RunGuard.Practice ? "practice" : "";
            current.tamper = RunGuard.Sign;
            current.incident = RunGuard.Incident;

            var cards = new StringBuilder();
            foreach (KeyValuePair<Card, int> held in RunCards.Held)
            {
                if (cards.Length > 0) cards.Append(", ");
                cards.Append(held.Key.name).Append(' ').Append(held.Value);
            }
            current.cards = cards.ToString();
        }

        // "Orca", or "The dark" when the light simply burned down.
        static string LastBlow()
        {
            GameManager game = GameManager.Instance;
            BoatController boat = game != null ? game.boat : null;
            if (boat == null || boat.LastHitBy == null || Time.time - boat.LastHitTime > 0.05f) return "The dark";
            string name = boat.LastHitBy.name.Replace("(Clone)", "").Replace('_', ' ').TrimEnd(' ', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            return name.Length > 0 ? name : boat.LastHitBy.type.ToString();
        }

        // Kept in the settings and, sealed, with the save, so wiping one of them doesn't make a new player.
        public static string PlayerId()
        {
            string plain = PlayerPrefs.GetString(PlayerKey, ""), id = SealedId();
            if (id == null)
            {
                id = IsId(plain) ? plain : Guid.NewGuid().ToString("N");
                for (int i = 0; i < 4; i++) SaveVault.SetInt(PlayerKey + i, unchecked((int)Convert.ToUInt32(id.Substring(i * 8, 8), 16)));
                SaveVault.Save();
            }
            if (id != plain)
            {
                PlayerPrefs.SetString(PlayerKey, id);
                PlayerPrefs.Save();
            }
            return id;
        }

        // The vault only holds whole numbers: four of them make the ID.
        static string SealedId()
        {
            var id = new StringBuilder(32);
            bool any = false;
            for (int i = 0; i < 4; i++)
            {
                int part = SaveVault.GetInt(PlayerKey + i, 0);
                any |= part != 0;
                id.Append(part.ToString("x8"));
            }
            return any ? id.ToString() : null;
        }

        static bool IsId(string s)
        {
            if (s.Length != 32) return false;
            foreach (char c in s) if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            return true;
        }

        static string PlatformName()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.IPhonePlayer: return "iOS";
                case RuntimePlatform.Android: return "Android";
                case RuntimePlatform.WindowsPlayer: return "Windows";
                case RuntimePlatform.OSXPlayer: return "macOS";
                case RuntimePlatform.LinuxPlayer: return "Linux";
                case RuntimePlatform.WebGLPlayer: return "Web";
                default: return Application.isEditor ? "Editor" : Application.platform.ToString();
            }
        }

        // ------------------------------------------------------------------ sending

        void SendNext()
        {
            // (kept: the client's object goes away for a moment whenever the scene reloads)
            if (LeaderboardClient.Instance != null) address = LeaderboardClient.Instance.baseUrl;
            Run next = string.IsNullOrEmpty(address) ? null : waiting.runs.Find(r => r.unsent);
            if (next == null || Application.internetReachability == NetworkReachability.NotReachable)
            {
                nextSend = Time.unscaledTime + 1f;
                return;
            }
            StartCoroutine(Send(next));
        }

        IEnumerator Send(Run run)
        {
            sending = true;
            run.unsent = false;
            bool ended = run.outcome != Sailing;
            using (UnityWebRequest request = new UnityWebRequest(address + "/api/log", UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(run)));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 10;
                yield return request.SendWebRequest();

                bool ok = request.result == UnityWebRequest.Result.Success && request.downloadHandler.text.Contains("\"ok\":true");   // (not a Wi-Fi sign-in page)
                bool refused = request.responseCode == 400 || request.responseCode == 413;   // trying again won't help
                if (ok) ReadReply(request.downloadHandler.text);
                if (ok || refused)
                {
                    if (ended && run != current) { waiting.runs.Remove(run); Save(); }
                    nextSend = Time.unscaledTime + 0.5f;
                }
                else
                {
                    run.unsent = true;
                    nextSend = Time.unscaledTime + RetryDelay;
                }
            }
            sending = false;
        }

        static void ReadReply(string json)
        {
            try
            {
                Reply reply = JsonUtility.FromJson<Reply>(json);
                BanNotice = reply != null && reply.banned ? reply.message : null;
            }
            catch (ArgumentException) { }
        }

        // ------------------------------------------------------------------ the file

        void Load()
        {
            try
            {
                if (File.Exists(FilePath)) waiting = JsonUtility.FromJson<Waiting>(File.ReadAllText(FilePath)) ?? new Waiting();
                if (waiting.runs == null) waiting.runs = new List<Run>();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { waiting = new Waiting(); }

            // Whatever was under way when the game closed is over.
            foreach (Run run in waiting.runs)
            {
                if (run.outcome == Sailing) run.outcome = Left;
                run.unsent = true;
            }
        }

        void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(waiting)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }   // (a full disk: the run is still sent from memory)
        }
    }
}
