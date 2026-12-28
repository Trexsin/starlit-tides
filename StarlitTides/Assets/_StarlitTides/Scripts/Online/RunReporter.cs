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
// - The run's story goes along too (class Story): what happened when, how the light went, and how
//   smoothly the game ran. The portal draws it and works out what to fix from it.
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
        const int StoriesKept = 20;          // older runs still waiting offline keep their numbers but not their story
        const int MaxLight = 60, MaxNotes = 150, MaxHitNotes = 110;   // keeps a report under the server's 16 KB
        const int TopFps = 240;
        const string Sailing = "sailing", Sunk = "sunk", Left = "left";

        // One run. The names match the JSON the API reads (leaderboard-api/lib/run-log.js).
        [Serializable]
        class Run
        {
            public string id, player, name, platform, device, os, version, outcome, sunkBy, flag, tamper, incident, boat, cards, run;
            public long started;             // the player's own clock, Unix seconds
            public int daily, pact, score, orbs, distance, duration, zone, level, bestCombo, nearMisses, bosses, pearls;
            public bool unsent;              // something changed since the server last heard of it
            public string leftBy;            // a run that was left: "menu", "quit", "away" (closed in the background), "crash"
            public bool away;                // the game is in the background right now
            public Story story;
        }

        // How the run went, for the portal's charts (checked by leaderboard-api/lib/run-story.js).
        [Serializable]
        class Story
        {
            public List<string> log = new List<string>();        // "second|kind|what|number", see Note()
            public List<int> light = new List<int>();            // the light in percent, every lightEvery seconds from 0
            public int lightEvery = 5;
            public List<string> abilities = new List<string>();  // "Starcall 12": how often each went off
            public int dashes, blocked;
            public int fps, fpsLow;                              // average, and what 95% of the seconds were better than
            public int quality, heat;                            // 0 low, 1 medium, 2 high; 0 cool to 3 critical, the worst of the run
            public string input, screen, language, gpu;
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

        // the story under way
        readonly Dictionary<string, int> cardsNoted = new Dictionary<string, int>();   // ranks already in the log
        readonly Dictionary<string, int> fired = new Dictionary<string, int>();
        readonly int[] secondsAtFps = new int[TopFps + 1];
        int frames, framesThisSecond, hitNotes;
        float frameTime, thisSecond;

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
            BossDirector.OnBossStarted += HandleBossStarted;
            SeaEventDirector.OnEventStarted += HandleEventStarted;
            SeaEventDirector.OnEventEnded += HandleEventEnded;
            ActivityDirector.OnActivityStarted += HandleActivityStarted;
            ActivityDirector.OnActivityEnded += HandleActivityEnded;
            RunCards.OnChanged += HandleCards;
            AbilitySystem.OnAbilityFired += HandleAbility;
            BoatController.OnDash += HandleDash;
            BoatController.OnHitBlocked += HandleBlocked;
        }

        void OnDestroy()
        {
            GameManager.OnRunStarted -= HandleRunStarted;
            GameManager.OnStateChanged -= HandleState;
            GameManager.OnGameOver -= HandleGameOver;
            VoyageDirector.OnZoneStarted -= HandleZoneStarted;
            BossDirector.OnBossCalmed -= HandleBossCalmed;
            BossDirector.OnBossStarted -= HandleBossStarted;
            SeaEventDirector.OnEventStarted -= HandleEventStarted;
            SeaEventDirector.OnEventEnded -= HandleEventEnded;
            ActivityDirector.OnActivityStarted -= HandleActivityStarted;
            ActivityDirector.OnActivityEnded -= HandleActivityEnded;
            RunCards.OnChanged -= HandleCards;
            AbilitySystem.OnAbilityFired -= HandleAbility;
            BoatController.OnDash -= HandleDash;
            BoatController.OnHitBlocked -= HandleBlocked;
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
                story = new Story
                {
                    screen = Screen.width + "x" + Screen.height,
                    language = Application.systemLanguage.ToString(),
                    gpu = SystemInfo.graphicsDeviceName,
                },
            };
            BeginStory();
            waiting.runs.Add(current);
            for (int i = waiting.runs.Count - 1 - StoriesKept; i >= 0 && waiting.runs[i].story != null; i--) waiting.runs[i].story = null;
            if (waiting.runs.Count > MaxWaiting) waiting.runs.RemoveRange(0, waiting.runs.Count - MaxWaiting);
            Save();
            nextSnapshot = Time.unscaledTime + 1f;
            nextSave = Time.unscaledTime + SaveEvery;
            nextSend = Time.unscaledTime + TokenWait;
        }

        void HandleZoneStarted(VoyageDirector.Zone zone, int voyage)
        {
            if (current == null) return;
            Note("zone", zone.name, VoyageDirector.Instance != null ? VoyageDirector.Instance.Stage + 1 : 1);
            if (current.duration == 0) return;   // (the first zone starts with the run)
            Report();
        }

        void HandleBossCalmed(Boss boss)
        {
            if (current == null) return;
            current.bosses++;
            Note("calmed", boss.Title);
        }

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

        // ------------------------------------------------------------------ its story

        void BeginStory()
        {
            cardsNoted.Clear();
            fired.Clear();
            Array.Clear(secondsAtFps, 0, secondsAtFps.Length);
            frames = framesThisSecond = hitNotes = 0;
            frameTime = thisSecond = 0f;
            LightMeter light = GameManager.Instance != null ? GameManager.Instance.lightMeter : null;
            if (light == null) return;
            light.OnDamaged -= HandleDamage;   // (the same one, if the scene wasn't reloaded)
            light.OnDamaged += HandleDamage;
        }

        /// <summary>One line of the log. Kinds: zone, hit (light lost, percent), card (its new rank), drop, event, event_end,
        /// task, task_won, task_lost, boss, calmed.</summary>
        void Note(string kind, string what, int number = 0)
        {
            if (current == null || GameManager.Instance == null || current.story.log.Count >= MaxNotes) return;
            current.story.log.Add(Mathf.FloorToInt(GameManager.Instance.RunTime) + "|" + kind + "|" + what + "|" + number);
        }

        void HandleDamage(float amount)
        {
            if (hitNotes >= MaxHitNotes) return;
            hitNotes++;
            Note("hit", LastBlow(), Mathf.RoundToInt(amount * 100f));
        }

        // What ends because the run does isn't noted: the portal sees that it was still going on.
        static bool Playing { get { return GameManager.Instance != null && GameManager.Instance.IsPlaying; } }

        void HandleBossStarted(Boss boss) { Note("boss", boss.Title); }
        void HandleEventStarted(SeaEvent e) { Note("event", e.Title); }
        void HandleEventEnded(SeaEvent e) { if (Playing) Note("event_end", e.Title); }
        void HandleActivityStarted(Activity a) { Note("task", a.Title); }
        void HandleActivityEnded(Activity a, bool won) { if (Playing) Note(won ? "task_won" : "task_lost", a.Title); }
        void HandleDash() { if (current != null) current.story.dashes++; }
        void HandleBlocked(Obstacle obstacle) { if (current != null) current.story.blocked++; }

        void HandleAbility(string id)
        {
            int times;
            fired.TryGetValue(id, out times);
            fired[id] = times + 1;
        }

        void HandleCards()
        {
            if (current == null) return;
            var held = new HashSet<string>();
            foreach (KeyValuePair<Card, int> card in RunCards.Held)
            {
                int before;
                cardsNoted.TryGetValue(card.Key.name, out before);
                held.Add(card.Key.name);
                if (card.Value == before) continue;
                cardsNoted[card.Key.name] = card.Value;
                Note("card", card.Key.name, card.Value);
            }
            foreach (string name in new List<string>(cardsNoted.Keys))
                if (!held.Contains(name)) { cardsNoted.Remove(name); Note("drop", name); }
        }

        // Counts frames while the boat is sailing: menus and pauses say nothing about how the game runs.
        void CountFrame()
        {
            float real = FramePacer.Instance != null ? FramePacer.RealDeltaTime : Time.unscaledDeltaTime;
            if (!Playing || real > 1f) { framesThisSecond = 0; thisSecond = 0f; return; }   // (over a second: the game was away)
            frames++; framesThisSecond++;
            frameTime += real; thisSecond += real;
            if (thisSecond < 1f) return;
            secondsAtFps[Mathf.Clamp(Mathf.RoundToInt(framesThisSecond / thisSecond), 0, TopFps)]++;
            framesThisSecond = 0; thisSecond = 0f;
        }

        // Once a second. A long run is kept in ever wider steps, so it never takes more room.
        void NoteLight()
        {
            LightMeter light = GameManager.Instance.lightMeter;
            Story story = current.story;
            if (light == null) return;
            while (story.light.Count * story.lightEvery <= GameManager.Instance.RunTime)
            {
                story.light.Add(Mathf.RoundToInt(light.Value * 100f));
                if (story.light.Count < MaxLight) continue;
                for (int i = 0; i < MaxLight / 2; i++) story.light[i] = story.light[i * 2];
                story.light.RemoveRange(MaxLight / 2, story.light.Count - MaxLight / 2);
                story.lightEvery *= 2;
            }
        }

        void SnapshotStory()
        {
            Story story = current.story;
            story.fps = frameTime > 0f ? Mathf.RoundToInt(frames / frameTime) : 0;
            int seconds = 0, slow = 0;
            foreach (int n in secondsAtFps) seconds += n;
            for (int fps = 0; fps <= TopFps && seconds > 0; fps++)
            {
                slow += secondsAtFps[fps];
                if (slow * 20 < seconds) continue;
                story.fpsLow = fps;
                break;
            }
            story.quality = SettingsManager.Instance != null ? SettingsManager.Instance.QualityLevel : 0;
            story.heat = Mathf.Max(story.heat, (int)PhoneHeat.Now);
            story.input = StarlitInput.UsingGamepad ? "Gamepad" : Application.isMobilePlatform ? "Touch" : "Keyboard";
            story.abilities.Clear();
            foreach (KeyValuePair<string, int> ability in fired)
            {
                Card card = Cards.Find(ability.Key);
                story.abilities.Add((card != null ? card.name : ability.Key) + " " + ability.Value);
            }
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            float now = Time.unscaledTime;
            if (current != null) CountFrame();
            if (current != null && now >= nextSnapshot)
            {
                nextSnapshot = now + 1f;
                // Back to the menu, or a retry from the pause screen: the run's scene was reloaded.
                if (GameManager.Instance == null || GameManager.Instance.State == GameState.Menu) End(current.outcome == Sunk ? Sunk : Left);
                else if (GameManager.Instance.State != GameState.GameOver)
                {
                    Snapshot();
                    if (Playing) NoteLight();
                }
            }
            if (current != null && now >= nextSave)
            {
                nextSave = now + SaveEvery;
                Save();
            }
            if (!sending && now >= nextSend) SendNext();
        }

        // Phones close games in the background without a word, so the file is brought up to date first.
        void OnApplicationPause(bool paused)
        {
            if (current == null) return;
            current.away = paused;
            if (paused) Report(); else Save();
        }

        void OnApplicationQuit()
        {
            if (current == null) return;
            Snapshot();
            if (current.outcome == Sailing) { current.outcome = Left; current.leftBy = "quit"; }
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
            if (outcome == Left) current.leftBy = "menu";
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
            SnapshotStory();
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
                if (run.outcome == Sailing) { run.outcome = Left; run.leftBy = run.away ? "away" : "crash"; }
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
