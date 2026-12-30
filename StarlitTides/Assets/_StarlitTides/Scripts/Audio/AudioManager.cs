// AudioManager: the soundtrack, the ambience and every sound effect, all reacting to the game.
//
// The whole soundtrack is tuned to soothe: slow tempos, warm low-passed tones, soft attacks, sparse
// percussion, and every effect kept a soft touch under the music.
// Music: each zone has its own piece (MusicComposer) in two synced stems. The bed always plays; the
// drive fades in with the voyage's heat (difficulty, pacing beat, combo, storm, Starburst). Zones
// crossfade into each other, a zone's arrival chime rings as it begins, and a boss fight cuts to the
// boss's own piece after its taiko entrance, its rage stem rising through the phases; calming the boss
// plays a bloom and the zone's music returns. Level-ups and pauses muffle the music; game over plays a
// lament and leaves the music low and muffled behind it.
// Ambience: the open sea (swells, wash, foam), the hull through the water (brighter with speed), wind
// and rain with the storm, and each zone's own layer (harbour creaks and a buoy bell, reef crackle,
// warm breeze, icy wind and ice, the storm's rumble, the aurora's shimmer).
// Effects: water by size, creatures (whale songs, breaths, orca calls, dolphin blows, bubble nets), boat
// hits on rock and on creatures, dashes, near misses, abilities, cards, level-ups, activities, sea
// events, set pieces, a soft knock for caution signs, thunder after lightning.
// Tonal effects are pitched into the current zone's key, so they always sit inside the music.
// Every action answers back: menus and the harbour (fixed takes, never random, so each reads as an
// answer), setting sail, pausing, steering, wave slaps, shields, grabs, stuns, abilities coming ready,
// low light, perfect chains and dare orbs, boss phases, the weather turning.
//
// Mixing:
//  - Musical moments (zone arrivals, activities, events, set pieces, combo milestones, a new best) are
//    scheduled onto the music's own beat grid, so they land in time with it instead of across it.
//  - Bigger moments duck the music and ambience a few dB (fast attack, gentle release), so they are
//    heard without being loud. A hit muffles the music for a moment instead of shouting over it.
//  - Effects follow the harmony, not just the key: tonal ones move to the chord sounding right now
//    (ChordPitch), read from the piece that is playing, so a boss in D minor gets D minor effects.
//  - Rewards (the combo family, a perfect chain) share one voice and land on the music's next sixteenth:
//    one jingle answers a catch, never three at once. Each orb lets the one before it fade.
//  - While it rains the rain leads: it is the loudest steady sound and the music steps back behind it.
//  - A crowded moment is shared out (Crowding): what joins a pile of sounds comes in a little softer.
//  - Orbs and sea sounds are panned by where they are; one-shots get a few cents of drift and several
//    takes, so nothing repeats like a sample.
//  - The MasterBus on the listener only catches what is left over (gentle compression of the loudest
//    moments, peaks held under -1 dBFS), so effects do not push the music down.
//
// Everything is synthesised on background threads (SoundBank, MusicComposer): the shared sounds at
// startup, each zone's and boss's music just before it is needed, and old pieces are unloaded.

using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace StarlitTides
{
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }
        /// <summary>Set by the Settings screen while it is open: no muffling, so the sliders can be judged.</summary>
        public static bool SettingsOpen;

        [Header("Volumes")]
        [Range(0f, 1f)] public float musicVolume = 0.55f;
        [Range(0f, 1f)] public float ambienceVolume = 0.6f;
        [Range(0f, 1f)] public float sfxVolume = 0.8f;

        public enum SeaCue { SmallSplash, MediumSplash, BigSplash, WhaleSong, BubbleNet, OrcaCall, DolphinCall, WaveSweep, Breath,
                             RingFlash, Jet, Ink, ArmRise, Slam, EyeOpen }

        // Semitones from A down (or up) to each zone's major key (minor zones use their relative major).
        // Only used before any music plays: after that the piece itself says its key (Track.keyShift).
        static readonly int[] KeyShift = { -7, -5, -2, -5, -4, -4, -3 };
        static int LastZone { get { return MusicComposer.ZoneCount - 1; } }

        class Deck
        {
            public string key;
            public AudioSource bed, drive;
            public AudioLowPassFilter lpBed, lpDrive;
            public float level, drivel, fadeIn = 3.5f;
            public bool active;
            public double startDsp;   // when the loop's first sample played (beat 0)
            public float bpm;
            public Track track;
        }

        class Track
        {
            public AudioClip bed, drive, sting, sting2, amb;
            public float bpm, chordSeconds;
            public int keyShift;
            public int[] chordShift;
        }

        /// <summary>A set of sources that each play one sound at a time.</summary>
        class Pool
        {
            public readonly AudioSource[] sources;
            readonly float[] start, end, power;
            public Pool(int size) { sources = new AudioSource[size]; start = new float[size]; end = new float[size]; power = new float[size]; }

            /// <summary>The index of a source that is free, or of the one finishing soonest.</summary>
            public int Free()
            {
                float now = Time.unscaledTime;
                int best = 0;
                for (int i = 0; i < end.Length; i++)
                {
                    if (end[i] <= now) return i;
                    if (end[i] < end[best]) best = i;
                }
                return best;
            }

            public void Book(int i, float volume, float delay, float seconds)
            {
                start[i] = Time.unscaledTime + delay;
                end[i] = start[i] + seconds;
                power[i] = volume * volume;
            }

            /// <summary>Roughly how much sound the pool is making (they all die away over their length).</summary>
            public float Power()
            {
                float now = Time.unscaledTime, sum = 0f;
                for (int i = 0; i < end.Length; i++)
                    if (end[i] > now) sum += power[i] * Mathf.Exp(-5f * Mathf.Max(0f, now - start[i]) / Mathf.Max(0.05f, end[i] - start[i]));
                return sum;
            }
        }

        /// <summary>Menu and harbour sounds.</summary>
        public enum Ui { Click, Hover, Back, Open, Close, Tab, Page, ToggleOn, ToggleOff, Buy, Deny, Claim, Refund, Equip }

        readonly Deck[] decks = new Deck[2];
        int live = -1;
        // The rendered sound is static: a Retry reloads the scene (a new AudioManager), and it would otherwise
        // synthesise everything again, so the first seconds of every new run played without sound.
        static readonly Dictionary<string, Track> tracks = new Dictionary<string, Track>();
        static readonly Dictionary<string, Task<RenderedTrack>> rendering = new Dictionary<string, Task<RenderedTrack>>();
        static readonly HashSet<string> failed = new HashSet<string>();
        bool converting, fxConverting, loopsConverting;

        AudioSource wavesSource, windSource, rainSource, boatSource;
        AudioLowPassFilter boatFilter;
        readonly AudioSource[] zoneAmb = new AudioSource[2];
        readonly float[] zoneAmbLevel = new float[2];
        int zoneAmbLive;
        string zoneAmbKey;

        readonly Pool sfx = new Pool(24), sea = new Pool(16), stings = new Pool(8);   // stings: sounds scheduled onto the beat
        AudioLowPassFilter[] seaFilters;
        static Dictionary<string, AudioClip[]> fx;
        static Task<Dictionary<string, List<float[]>>> fxTask;
        static Task<float[][]> loopsTask;
        static AudioClip[] loopClips;
        bool loopsReady;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            // (only matters in the editor with domain reload off: a fresh play session starts from nothing)
            fx = null; fxTask = null; loopsTask = null; loopClips = null;
            tracks.Clear(); rendering.Clear(); failed.Clear();
        }

        float duck = 1f, cutoff = 22000f;
        int bossZone;
        float bossMusicAt = -1f;
        readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        float warnSeen = -10f, nextEvict;

        // ---- mixing
        struct Fade { public AudioSource source; public float to, rate; }
        readonly List<Fade> fades = new List<Fade>();          // sounds making way for the next one
        AudioSource lastOrb;
        AudioClip lastOrbClip, rewardClip;                     // (a pooled source may have moved on to another sound)
        // the one reward voice: what it is playing, how much it matters, when it starts
        AudioSource rewardSource;
        int rewardRank;
        double rewardAt = -9.0;
        float rainDip = 1f;                                   // the music steps back while it rains
        float fxDuck = 1f, duckDepth = 1f, duckUntil;          // music/ambience dip under big moments
        float hitMuffle;                                       // the music muffled for a moment after a hit
        float nextBusCheck;

        // ---- watched state (things with no event of their own)
        GameState lastState = GameState.Menu;
        bool wasHeld;
        int lastBossPhase = -1, lastBossRage;
        Boss lastBoss;
        float nextLowLight, lastCarve, lastVelX;
        // the orb ladder: how far up the chain has climbed, and the combo clock's last warning
        int orbRung = -1;
        float comboLeftSeen = 1f;
        int lastKm, lastClaimable = -1;
        bool wasBraking;
        float lastBrake = -9f;
        int lastPearls = -1;
        // gates: obstacles that crossed the boat's line, and which side they passed on
        readonly HashSet<Obstacle> crossed = new HashSet<Obstacle>();
        float gateLeft = -9f, gateRight = -9f, lastGate = -9f;
        int gateStep;
        static readonly int[] GateSteps = { 0, 2, 4, 7, 9, 12 };
        static readonly int[] CalmSteps = { 0, 2, 4, 7 };

        // ================================================================== setup

        void Awake()
        {
            Instance = this;
            // Unity's default of 32 real voices is too few once music stems, beds, ambience and a busy
            // moment's effects overlap: the extra voices were silently dropped (sounds cutting out). Ask
            // for 96 before any clip exists (a reset now costs nothing).
            AudioConfiguration cfg = AudioSettings.GetConfiguration();
            if (cfg.numRealVoices < 96)
            {
                cfg.numRealVoices = 96;
                cfg.numVirtualVoices = Mathf.Max(cfg.numVirtualVoices, 512);
                AudioSettings.Reset(cfg);
            }
            for (int i = 0; i < 2; i++)
            {
                Deck d = new Deck();
                d.bed = MakeSource("Music Bed " + i, true);
                d.drive = MakeSource("Music Drive " + i, true);
                d.lpBed = d.bed.gameObject.AddComponent<AudioLowPassFilter>();
                d.lpDrive = d.drive.gameObject.AddComponent<AudioLowPassFilter>();
                d.lpBed.cutoffFrequency = d.lpDrive.cutoffFrequency = 22000f;
                decks[i] = d;
            }
            wavesSource = MakeSource("Ambience Sea", true);
            windSource = MakeSource("Ambience Wind", true);
            rainSource = MakeSource("Ambience Rain", true);
            boatSource = MakeSource("Boat Water", true);
            boatFilter = boatSource.gameObject.AddComponent<AudioLowPassFilter>();
            boatFilter.cutoffFrequency = 1200f;
            for (int i = 0; i < 2; i++) zoneAmb[i] = MakeSource("Ambience Zone " + i, true);
            // Each pooled source plays one sound at a time (Play, not PlayOneShot): a new sound never
            // re-pitches or re-pans one that is still ringing on the same source, which is what made long
            // sounds warble and jump when the pool wrapped round.
            for (int i = 0; i < sfx.sources.Length; i++) { sfx.sources[i] = MakeSource("SFX " + i, false); sfx.sources[i].priority = 96; }
            seaFilters = new AudioLowPassFilter[sea.sources.Length];
            for (int i = 0; i < sea.sources.Length; i++)
            {
                sea.sources[i] = MakeSource("Sea " + i, false); sea.sources[i].priority = 160;
                seaFilters[i] = sea.sources[i].gameObject.AddComponent<AudioLowPassFilter>();   // distance: the far away loses its top
                seaFilters[i].cutoffFrequency = 22000f;
            }
            for (int i = 0; i < stings.sources.Length; i++) { stings.sources[i] = MakeSource("On The Beat " + i, false); stings.sources[i].priority = 48; }
            lastPearls = Pearls.Total;

            // Pure maths only, so it runs off the main thread (no hitch at startup). Once per launch: after a
            // Retry the clips made last time are still here.
            if (fx == null && fxTask == null) fxTask = Task.Run(() => SoundBank.Effects());
            if (loopClips == null && loopsTask == null)
                loopsTask = Task.Run(() => new[] { SoundBank.Waves(), SoundBank.Wind(), SoundBank.Rain(), SoundBank.BoatWater() });
            Request("zone0");
            if (loopClips != null) StartLoops();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        AudioSource MakeSource(string name, bool loop)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.loop = loop;
            source.playOnAwake = false;
            source.priority = loop ? 8 : 128;   // music and beds are never the voice that gets dropped
            source.spatialBlend = 0f;
            source.volume = 0f;   // loops fade in; one-shots set their own volume as they play
            return source;
        }

        // ---- turning rendered samples into clips, a slice at a time: all of it shares ~2 ms of each frame, so a
        // 40-second music loop (11 MB) is never copied in one go (that was a hitch as each new piece arrived).
        const double SliceMs = 2.0;
        const int ChunkFrames = 16384;
        static readonly System.Diagnostics.Stopwatch sliceClock = new System.Diagnostics.Stopwatch();
        static int sliceFrame = -1;
        static float[] chunk;

        static bool OutOfTime()
        {
            if (Time.frameCount != sliceFrame) { sliceFrame = Time.frameCount; sliceClock.Restart(); return false; }
            return sliceClock.Elapsed.TotalMilliseconds > SliceMs;
        }

        /// <summary>Makes a clip from interleaved stereo; 'done' gets it (null for no data). Run it with MoveNext
        /// inside the caller's coroutine (not a nested yield), so a short clip costs no extra frame.</summary>
        static IEnumerator MakeClip(string name, float[] interleaved, System.Action<AudioClip> done)
        {
            if (interleaved == null || interleaved.Length < 4) { done(null); yield break; }
            while (OutOfTime()) yield return null;
            int frames = interleaved.Length / 2;
            AudioClip clip = AudioClip.Create(name, frames, 2, Synth.Rate, false);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;   // kept across a Retry (see 'tracks')
            if (chunk == null) chunk = new float[ChunkFrames * 2];
            for (int at = 0; at < frames; at += ChunkFrames)
            {
                while (OutOfTime()) yield return null;
                int n = Mathf.Min(ChunkFrames, frames - at);
                float[] buf = n == ChunkFrames ? chunk : new float[n * 2];
                System.Array.Copy(interleaved, at * 2, buf, 0, n * 2);
                clip.SetData(buf, at);
            }
            done(clip);
        }

        void OnEnable()
        {
            Orb.OnCollected += HandleOrb;
            BoatController.OnDash += HandleDash;
            BoatController.OnHit += HandleHit;
            NearMissDetector.OnNearMiss += HandleNearMiss;
            PowerUpManager.OnStarburstStarted += HandleStarburst;
            PowerUpManager.OnStarburstEnded += HandleStarburstEnded;
            WeatherManager.OnLightning += HandleLightning;
            WhaleEvent.OnWarning += HandleWhaleWarning;
            WhaleEvent.OnBreach += HandleWhale;
            WhaleEvent.OnSplashDown += HandleSplash;
            GameManager.OnGameOver += HandleGameOver;
            GameManager.OnRunStarted += HandleRunStarted;
            HighScoreManager.OnRunRecorded += HandleRunRecorded;
            VoyageDirector.OnZoneStarted += HandleZone;
            BossDirector.OnBossStarted += HandleBossStarted;
            BossDirector.OnBossCalmed += HandleBossCalmed;
            ActivityDirector.OnActivityStarted += HandleActivityStarted;
            ActivityDirector.OnActivityEnded += HandleActivityEnded;
            SeaEventDirector.OnEventStarted += HandleSeaEvent;
            ObstacleCourse.OnSetPieceStarted += HandleSetPiece;
            ObstacleCourse.OnSetPieceFinished += HandleSetPieceFinished;
            ComboSystem.OnComboChanged += HandleCombo;
            ComboSystem.OnComboEnded += HandleComboEnded;
            AbilitySystem.OnAbilityFired += HandleAbility;
            AbilitySystem.OnAbilityReady += HandleAbilityReady;
            AbilitySystem.OnAbilityDenied += HandleAbilityDenied;
            BoatController.OnHitBlocked += HandleBlocked;
            BoatController.OnBreakFree += HandleBreakFree;
            GameManager.OnStateChanged += HandleState;
            WeatherManager.OnWeatherChanged += HandleWeather;
            SeaEventDirector.OnEventEnded += HandleSeaEventEnded;
            Pearls.OnChanged += HandlePearls;
            VoyageLog.OnChanged += HandleLog;
            EncounterDirector.OnEncounterEnded += HandleEncounterEnded;
        }

        void OnDisable()
        {
            Orb.OnCollected -= HandleOrb;
            VoyageLog.OnChanged -= HandleLog;
            EncounterDirector.OnEncounterEnded -= HandleEncounterEnded;
            BoatController.OnDash -= HandleDash;
            BoatController.OnHit -= HandleHit;
            NearMissDetector.OnNearMiss -= HandleNearMiss;
            PowerUpManager.OnStarburstStarted -= HandleStarburst;
            PowerUpManager.OnStarburstEnded -= HandleStarburstEnded;
            WeatherManager.OnLightning -= HandleLightning;
            WhaleEvent.OnWarning -= HandleWhaleWarning;
            WhaleEvent.OnBreach -= HandleWhale;
            WhaleEvent.OnSplashDown -= HandleSplash;
            GameManager.OnGameOver -= HandleGameOver;
            GameManager.OnRunStarted -= HandleRunStarted;
            HighScoreManager.OnRunRecorded -= HandleRunRecorded;
            VoyageDirector.OnZoneStarted -= HandleZone;
            BossDirector.OnBossStarted -= HandleBossStarted;
            BossDirector.OnBossCalmed -= HandleBossCalmed;
            ActivityDirector.OnActivityStarted -= HandleActivityStarted;
            ActivityDirector.OnActivityEnded -= HandleActivityEnded;
            SeaEventDirector.OnEventStarted -= HandleSeaEvent;
            ObstacleCourse.OnSetPieceStarted -= HandleSetPiece;
            ObstacleCourse.OnSetPieceFinished -= HandleSetPieceFinished;
            ComboSystem.OnComboChanged -= HandleCombo;
            ComboSystem.OnComboEnded -= HandleComboEnded;
            AbilitySystem.OnAbilityFired -= HandleAbility;
            AbilitySystem.OnAbilityReady -= HandleAbilityReady;
            AbilitySystem.OnAbilityDenied -= HandleAbilityDenied;
            BoatController.OnHitBlocked -= HandleBlocked;
            BoatController.OnBreakFree -= HandleBreakFree;
            GameManager.OnStateChanged -= HandleState;
            WeatherManager.OnWeatherChanged -= HandleWeather;
            SeaEventDirector.OnEventEnded -= HandleSeaEventEnded;
            Pearls.OnChanged -= HandlePearls;
        }

        // ================================================================== loading

        void Request(string key)
        {
            if (tracks.ContainsKey(key) || rendering.ContainsKey(key) || failed.Contains(key)) return;
            bool boss = key.StartsWith("boss");
            int zone = int.Parse(key.Substring(4));
            rendering[key] = Task.Run(() => boss ? MusicComposer.Boss(zone) : MusicComposer.Zone(zone));
        }

        void PollLoading()
        {
            if (!fxConverting && fxTask != null && fxTask.IsCompleted)
            {
                if (fxTask.IsFaulted) { Debug.LogException(fxTask.Exception); fxTask = null; }
                else StartCoroutine(ConvertFx());
            }
            if (!loopsConverting && loopClips == null && loopsTask != null && loopsTask.IsCompleted)
            {
                if (loopsTask.IsFaulted) { Debug.LogException(loopsTask.Exception); loopsTask = null; }
                else StartCoroutine(ConvertLoops());
            }
            if (converting) return;
            foreach (var kv in rendering)
            {
                if (!kv.Value.IsCompleted) continue;
                if (kv.Value.IsFaulted) { Debug.LogException(kv.Value.Exception); failed.Add(kv.Key); rendering.Remove(kv.Key); }
                else StartCoroutine(Convert(kv.Key, kv.Value.Result));
                break;
            }
        }

        // The effects become playable one by one as they are made (a Retry mid-way carries on where it stopped).
        IEnumerator ConvertFx()
        {
            fxConverting = true;
            if (fx == null) { fx = new Dictionary<string, AudioClip[]>(); LoadRecordings(); }
            foreach (var kv in fxTask.Result)
            {
                if (fx.ContainsKey(kv.Key)) continue;
                var clips = new AudioClip[kv.Value.Count];
                for (int i = 0; i < clips.Length; i++)
                {
                    int slot = i;
                    IEnumerator job = MakeClip(kv.Key, kv.Value[i], c => clips[slot] = c);
                    while (job.MoveNext()) yield return job.Current;
                }
                fx[kv.Key] = clips;
            }
            fxTask = null;
            fxConverting = false;
        }

        IEnumerator ConvertLoops()
        {
            loopsConverting = true;
            float[][] l = loopsTask.Result;
            string[] names = { "Sea", "Wind", "Rain", "Boat Water" };
            var clips = new AudioClip[4];
            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                IEnumerator job = MakeClip(names[i], l[i], c => clips[slot] = c);
                while (job.MoveNext()) yield return job.Current;
            }
            loopClips = clips;
            loopsTask = null;
            loopsConverting = false;
            StartLoops();
        }

        void StartLoops()
        {
            if (loopsReady) return;
            StartLoop(wavesSource, loopClips[0]);
            StartLoop(windSource, loopClips[1]);
            StartLoop(rainSource, loopClips[2]);
            StartLoop(boatSource, loopClips[3]);
            loopsReady = true;
        }

        // A piece's clips, a slice per frame, so turning it into sound never hitches. It stays in 'rendering'
        // until it is done, so a Retry part-way through starts the conversion again rather than losing it.
        IEnumerator Convert(string key, RenderedTrack r)
        {
            converting = true;
            Track t = new Track();
            IEnumerator job = MakeClip(key + " bed", r.bed, c => t.bed = c);
            while (job.MoveNext()) yield return job.Current;
            job = MakeClip(key + " drive", r.drive, c => t.drive = c);
            while (job.MoveNext()) yield return job.Current;
            job = MakeClip(key + " ambience", r.ambience, c => t.amb = c);
            while (job.MoveNext()) yield return job.Current;
            job = MakeClip(key + " sting", r.sting, c => t.sting = c);
            while (job.MoveNext()) yield return job.Current;
            job = MakeClip(key + " sting 2", r.sting2, c => t.sting2 = c);
            while (job.MoveNext()) yield return job.Current;
            t.bpm = r.bpm;
            t.keyShift = r.keyShift; t.chordShift = r.chordShift; t.chordSeconds = r.chordSeconds;
            rendering.Remove(key);
            tracks[key] = t;
            converting = false;
        }

        static void StartLoop(AudioSource source, AudioClip clip)
        {
            if (clip == null) return;
            source.clip = clip;
            source.Play();
        }

        void Evict(params string[] keep)
        {
            var drop = new List<string>();
            foreach (string key in tracks.Keys)
            {
                if (System.Array.IndexOf(keep, key) >= 0) continue;
                if (decks[0].active && decks[0].key == key || decks[1].active && decks[1].key == key || zoneAmbKey == key) continue;
                drop.Add(key);
            }
            foreach (string key in drop)
            {
                Track t = tracks[key];
                tracks.Remove(key);
                foreach (AudioClip c in new[] { t.bed, t.drive, t.sting, t.sting2, t.amb }) if (c != null) Destroy(c);
            }
        }

        // ================================================================== mix

        void Update()
        {
            PollLoading();
            float dt = Time.unscaledDeltaTime;
            GameManager game = GameManager.Instance;
            GameState state = game != null ? game.State : GameState.Menu;
            bool menu = state == GameState.Menu || state == GameState.Intro;
            VoyageDirector voyage = VoyageDirector.Instance;
            int zone = menu || voyage == null ? 0 : Mathf.Clamp(voyage.ZoneIndex, 0, LastZone);
            BossDirector boss = BossDirector.Instance;
            bool bossOn = !menu && boss != null && boss.Busy;

            // ---- which piece
            string want = bossOn ? "boss" + bossZone : "zone" + zone;
            if (state == GameState.GameOver && live >= 0) want = decks[live].key;   // the music stays, muffled
            Request(want);
            if (!menu)
            {
                Request("zone" + NextZone(zone));
                Request("boss" + zone);
            }
            bool waitForBoss = bossOn && Time.unscaledTime < bossMusicAt;
            Track track;
            if (!waitForBoss && (live < 0 || decks[live].key != want) && tracks.TryGetValue(want, out track))
                StartDeck(want, track, bossOn ? 0.6f : live < 0 ? 2f : 3.5f);

            // ---- how intense
            float driveTarget = 0f;
            if (bossOn && boss.Current != null)
            {
                int phases = Mathf.Max(2, boss.Current.PhaseCount);
                driveTarget = boss.Rage > 0 ? 1f : Mathf.Clamp01(0.25f + 0.75f * boss.Phase / (phases - 1f));
            }
            else if (!menu && state != GameState.GameOver) driveTarget = Heat();

            // ---- muffle for menus, pauses, level-ups and game over
            float duckTarget = 1f, cutTarget = 22000f;
            if (state == GameState.LevelUp || state == GameState.Paused) { duckTarget = 0.6f; cutTarget = 1500f; }
            else if (state == GameState.GameOver) { duckTarget = 0.45f; cutTarget = 1100f; }
            else if (menu) duckTarget = 0.85f;
            if (SettingsOpen) { duckTarget = 1f; cutTarget = 22000f; }
            if (waitForBoss) duckTarget *= 0.35f;
            duck = Mathf.MoveTowards(duck, duckTarget, dt * 0.8f);
            cutoff = Mathf.Lerp(cutoff, cutTarget, 1f - Mathf.Exp(-3f * dt));

            // Side-chain style dip under big moments: down in ~150 ms, back up over ~1.5 s.
            if (Time.unscaledTime >= duckUntil) duckDepth = 1f;
            fxDuck = fxDuck > duckDepth ? Mathf.MoveTowards(fxDuck, duckDepth, dt * 2.5f) : Mathf.MoveTowards(fxDuck, duckDepth, dt * 0.5f);
            hitMuffle = Mathf.MoveTowards(hitMuffle, 0f, dt * 1.6f);
            float musicCut = Mathf.Min(cutoff, Mathf.Lerp(22000f, 1600f, hitMuffle * hitMuffle * (3f - 2f * hitMuffle)));

            // Rain is the focus while it falls: the zone's music drops about 7.5 dB behind it. A boss piece
            // drops 4.5, so the fight keeps its drive with the rain still in front.
            float dipTarget = SettingsOpen ? 1f : Mathf.Lerp(1f, bossOn ? 0.6f : 0.42f, Storm());
            rainDip = Mathf.MoveTowards(rainDip, dipTarget, dt * 0.4f);

            for (int i = 0; i < 2; i++)
            {
                Deck d = decks[i];
                if (!d.active) continue;
                bool isLive = i == live;
                d.level = Mathf.MoveTowards(d.level, isLive ? 1f : 0f, dt / (isLive ? d.fadeIn : 2.5f));
                if (isLive) d.drivel = Mathf.MoveTowards(d.drivel, driveTarget, dt * (bossOn ? 0.4f : 0.22f));
                if (!isLive && d.level <= 0f) { d.bed.Stop(); d.drive.Stop(); d.active = false; continue; }
                // Squared: two pieces in different keys pass each other low instead of both at half volume.
                float v = musicVolume * d.level * d.level * duck * fxDuck * rainDip;
                d.bed.volume = v * 0.77f;   // bed averages about -28 dB at the default slider
                d.drive.volume = v * d.drivel;
                d.lpBed.cutoffFrequency = d.lpDrive.cutoffFrequency = musicCut;
            }

            UpdateFades(dt);
            UpdateAmbience(dt, game, state, zone);
            UpdateCues(state);

            if (Time.unscaledTime > nextBusCheck)
            {
                nextBusCheck = Time.unscaledTime + 3f;
                MasterBus.Ensure();
            }

            if (Time.unscaledTime > nextEvict)
            {
                nextEvict = Time.unscaledTime + 5f;
                Evict(want, "zone" + zone, "zone" + NextZone(zone), "boss" + zone, menu ? "zone0" : "zone" + zone);
            }
        }

        static int NextZone(int zone) { return zone >= LastZone ? 1 : zone + 1; }

        void StartDeck(string key, Track t, float fadeIn)
        {
            int next = live < 0 ? 0 : 1 - live;
            Deck d = decks[next];
            d.bed.Stop(); d.drive.Stop();
            d.key = key;
            d.bed.clip = t.bed; d.drive.clip = t.drive;
            d.level = 0f;
            d.drivel = live >= 0 ? decks[live].drivel * 0.6f : 0f;
            d.fadeIn = fadeIn;
            d.active = true;
            d.bed.volume = d.drive.volume = 0f;
            double start = AudioSettings.dspTime + 0.08;   // both stems on the same sample
            d.startDsp = start;
            d.bpm = t.bpm;
            d.track = t;
            if (t.bed != null) d.bed.PlayScheduled(start);
            if (t.drive != null) d.drive.PlayScheduled(start);
            live = next;
        }

        // How "exciting" the moment is (0..1) decides how much of the drive stem plays.
        float Heat()
        {
            float target = 0f;
            PacingDirector pacing = PacingDirector.Instance;
            if (DifficultyManager.Instance != null) target += DifficultyManager.Instance.Level * (pacing != null ? 0.25f : 0.45f);
            if (pacing != null) target += pacing.Intensity * 0.35f;
            if (ComboSystem.Instance != null) target += Mathf.Clamp01(ComboSystem.Instance.Combo / 20f) * 0.3f;
            target += Storm() * 0.3f;
            if (PowerUpManager.Instance != null && PowerUpManager.Instance.StarburstActive) target += 0.4f;
            if (ObstacleCourse.Instance != null && ObstacleCourse.Instance.InSetPiece) target += 0.25f;
            return Mathf.Clamp01(target * 0.6f);   // kept low: the voyage music swells, it never races
        }

        static float Storm() { return SkyController.Instance != null ? SkyController.Instance.storm : 0f; }

        void UpdateAmbience(float dt, GameManager game, GameState state, int zone)
        {
            bool playing = game != null && game.IsPlaying;
            bool over = state == GameState.GameOver;
            float storm = Storm();

            // The boat through the water: louder, brighter and a touch higher with speed; a hard turn adds spray.
            BoatController boat = BoatController.Instance;
            float tideNow = OceanController.Instance != null ? OceanController.Instance.tideSpeed : 3f;
            float speed01 = Mathf.Clamp01((tideNow - 3f) / 19f);
            float turn = boat != null ? Mathf.Clamp01((Mathf.Abs(boat.Velocity.x) - 4f) / 12f) : 0f;
            // Loops are rendered at Loudness.LoopRef (-20 dB average); these gains place them in the mix:
            // hull -37 dB at rest to -33 at full speed, open sea -32 (the bed everything rests on), wind -41
            // calm to -34 in a storm, the zone's own layer -35. Rain is -25 at its heaviest: while it falls it is
            // the loudest steady sound, over the sea and the music (see rainDip).
            float boatTarget = over ? 0f : ambienceVolume * (playing ? 0.22f + 0.12f * speed01 + 0.05f * turn : 0.12f);
            boatSource.volume = Mathf.MoveTowards(boatSource.volume, boatTarget, dt * 0.6f);
            boatSource.pitch = 0.95f + 0.1f * speed01;
            boatFilter.cutoffFrequency = Mathf.Lerp(boatFilter.cutoffFrequency, 700f + 2600f * Mathf.Max(speed01, turn), 1f - Mathf.Exp(-2f * dt));

            // The ambience dips half as far as the music under big moments, and sits back a little in menus.
            float ambDuck = Mathf.Lerp(1f, fxDuck, 0.5f) * (state == GameState.Paused || state == GameState.LevelUp ? 0.7f : 1f);
            float waveScale = OceanController.Instance != null ? OceanController.Instance.waveScale : 1f;
            wavesSource.volume = ambienceVolume * ambDuck * 0.6f * Mathf.Clamp01(0.5f + waveScale * 0.2f + storm * 0.2f) * (1f - 0.25f * storm);
            windSource.volume = ambienceVolume * ambDuck * (0.15f + storm * 0.2f);
            rainSource.volume = ambienceVolume * ambDuck * storm * 0.94f;   // the drops fall at storm squared; loudness goes with its root

            // The zone's own layer crossfades as the zones change.
            string key = "zone" + zone;
            Track t;
            if (key != zoneAmbKey && tracks.TryGetValue(key, out t) && t.amb != null)
            {
                zoneAmbLive = 1 - zoneAmbLive;
                AudioSource s = zoneAmb[zoneAmbLive];
                s.clip = t.amb;
                s.Play();
                zoneAmbLevel[zoneAmbLive] = 0f;
                zoneAmbKey = key;
            }
            for (int i = 0; i < 2; i++)
            {
                zoneAmbLevel[i] = Mathf.MoveTowards(zoneAmbLevel[i], i == zoneAmbLive ? 1f : 0f, dt / 4f);
                zoneAmb[i].volume = ambienceVolume * 0.29f * ambDuck * zoneAmbLevel[i] * (over ? 0.6f : 1f);
                if (i != zoneAmbLive && zoneAmbLevel[i] <= 0f && zoneAmb[i].isPlaying) zoneAmb[i].Stop();
            }
        }

        // Things that have no event of their own: caution signs, low light, being held, boss phases, carving.
        void UpdateCues(GameState state)
        {
            if (state != GameState.Playing) { wasHeld = false; return; }
            float w = AttackDirector.LastWarnTime;
            if (w > warnSeen + 0.6f) Play("warn", 1f, KeyPitch());
            warnSeen = Mathf.Max(warnSeen, w);

            GameManager game = GameManager.Instance;
            BoatController boat = BoatController.Instance;

            // Low light: a far buoy bell every few seconds, a little sooner and clearer the lower it gets.
            LightMeter meter = game != null ? game.lightMeter : null;
            if (meter != null && !meter.IsEmpty)
            {
                float frac = meter.Value / Mathf.Max(0.01f, meter.MaxValue);
                if (frac < meter.lowWarning && Time.unscaledTime > nextLowLight)
                {
                    float low = 1f - frac / Mathf.Max(0.01f, meter.lowWarning);
                    Play("low_light", 0.7f + 0.3f * low, KeyPitch());
                    nextLowLight = Time.unscaledTime + Mathf.Lerp(5f, 3.2f, low);
                }
                else if (frac >= meter.lowWarning) nextLowLight = Mathf.Max(nextLowLight, Time.unscaledTime + 0.8f);
            }

            // A tentacle takes hold.
            bool held = boat != null && boat.IsHeld;
            if (held && !wasHeld) Play("grab", 1f, Random.Range(0.95f, 1.03f));
            wasHeld = held;

            // Boss phases and rage.
            BossDirector bd = BossDirector.Instance;
            Boss b = bd != null ? bd.Current : null;
            if (b != lastBoss) { lastBoss = b; lastBossPhase = b != null ? bd.Phase : -1; lastBossRage = b != null ? bd.Rage : 0; }
            else if (b != null)
            {
                if (bd.Rage > lastBossRage) { PlayOnBeat("boss_rage", 1f, 0.4f, 0.75f, 2f, false); }
                else if (bd.Phase > lastBossPhase && bd.Phase > 0) PlayOnBeat("boss_phase", 1f, 0.4f, 0.8f, 1.6f, false);
                lastBossPhase = bd.Phase; lastBossRage = bd.Rage;
            }

            // The combo clock running out on a long chain: two dry ticks, the second higher.
            ComboSystem cs = ComboSystem.Instance;
            if (cs != null && cs.Combo >= 10)
            {
                float left = cs.TimeLeft01;
                if (left < 0.3f && comboLeftSeen >= 0.3f) Play("combo_tick", 1f, 1f);
                else if (left < 0.14f && comboLeftSeen >= 0.14f) Play("combo_tick", 1f, 1.26f);
                comboLeftSeen = left;
            }

            // Every kilometre: a buoy bell goes by.
            ScoreManager score = ScoreManager.Instance;
            if (score != null)
            {
                int km = Mathf.FloorToInt(score.Distance / 1000f);
                if (km > lastKm && km > 0) Play("milestone", 1f, ChordPitch(), 0.35f);
                lastKm = Mathf.Max(lastKm, km);
            }

            // Backing water.
            bool braking = boat != null && boat.IsBraking;
            if (braking && !wasBraking && Time.unscaledTime - lastBrake > 0.8f && !boat.IsDashing)
            {
                lastBrake = Time.unscaledTime;
                Play("brake", 1f, Random.Range(0.95f, 1.05f));
            }
            wasBraking = braking;

            // Carving a hard turn: water peeling off the hull, on the side you lean into.
            if (boat != null)
            {
                float vx = boat.Velocity.x;
                bool hard = Mathf.Abs(vx) > 8.5f && Mathf.Abs(lastVelX) <= 8.5f;
                bool flip = Mathf.Abs(vx) > 6f && Mathf.Sign(vx) != Mathf.Sign(lastVelX) && Mathf.Abs(lastVelX) > 6f;
                if ((hard || flip) && Time.unscaledTime - lastCarve > 1f && !boat.IsDashing)
                {
                    lastCarve = Time.unscaledTime;
                    Play("carve", 1f, Random.Range(0.93f, 1.06f), Mathf.Clamp(vx / 16f, -0.45f, 0.45f));
                }
                lastVelX = vx;
                UpdateGates(boat);
            }
        }

        // Threading a gap: two obstacles pass the boat's line together, one each side, both close.
        // Gates in a row climb the scale (reset after 5 s without one).
        void UpdateGates(BoatController boat)
        {
            Vector3 b = boat.transform.position;
            float now = Time.time;
            IReadOnlyList<DriftingObject> list = DriftingObject.Active;
            for (int i = 0; i < list.Count; i++)
            {
                Obstacle o = list[i] as Obstacle;
                if (o == null || o.IsCreature) continue;
                Vector3 p = o.transform.position;
                if (p.z > b.z + 2f) { crossed.Remove(o); continue; }   // ahead (or pooled and reused)
                if (p.z > b.z || !crossed.Add(o)) continue;
                if (p.z < b.z - 3f || o.HasHitBoat) continue;          // was already behind, or it hit us
                if (Mathf.Abs(p.x - b.x) - o.radius > 4.5f) continue;    // too far to the side to count
                if (p.x < b.x) gateLeft = now; else gateRight = now;
                if (Mathf.Abs(gateLeft - gateRight) < 0.45f && now - lastGate > 0.6f)
                {
                    gateStep = now - lastGate < 5f ? Mathf.Min(gateStep + 1, GateSteps.Length - 1) : 0;
                    lastGate = now;
                    gateLeft = gateRight = -9f;
                    Play("gate", 1f, KeyPitch(GateSteps[gateStep]));
                }
            }
            if (crossed.Count > 400) crossed.Clear();
        }

        // ================================================================== playing

        // ================================================================== the mix table
        //
        // How loud each sound is in the game: its short-term loudness (loudest 400 ms, dB of full scale)
        // at the listener with the sliders at their defaults. Every clip is rendered at Loudness.ClipRef,
        // so this table alone sets the balance. Reference points: the music bed averages about -28 dB
        // (about -24 LUFS for the whole mix, the console guideline), the open sea about -33.
        // The mix is meant to soothe: effects sit in and under the music and the sea rather than on top
        // of them, the loudest sound is only ~8 dB above the quietest everyday one, and the sounds that
        // repeat all run long (orbs, the combo, carving) are the softest of their group.
        //   -20..-22  big moments and the sounds you must not miss (a collision, a level up, a boss)
        //   -22..-25  your own actions, abilities and events
        //   -25..-28  rewards that repeat (orbs, gates, the multiplier), creatures and the sea, menus
        //   -28..-34  quiet confirmations (ability ready, carving, hover)
        static readonly Dictionary<string, float> Mix = new Dictionary<string, float>
        {
            // rewards and your own actions
            { "orb", -27f }, { "dare_orb", -26.5f }, { "gate", -25f }, { "combo_step", -27f }, { "combo", -25f },
            { "combo_max", -23f }, { "combo_tick", -31f }, { "brake", -30f }, { "milestone", -25f }, { "log_goal", -23.5f },
            { "calm_gain", -25f }, { "encounter_clear", -27f }, { "star_fall", -26f }, { "strike_impact", -21.5f },
            { "combo_end", -27f }, { "perfect_chain", -23.5f }, { "near_miss", -25f }, { "dash", -24f },
            { "carve", -32f }, { "ability_ready", -29f }, { "stun", -25f },
            // being hurt, warned, held
            { "hit_rock", -20.5f }, { "hit_creature", -20.5f }, { "shield_block", -22f }, { "warn", -23f },
            { "grab", -22f }, { "break_free", -23f }, { "low_light", -26f },
            // abilities
            { "flare", -23f }, { "wisp", -26f }, { "moonbeam", -22.5f }, { "starcall", -23f }, { "glow_trail", -27f },
            { "bubble_shield", -23.5f }, { "firefly", -24f }, { "cranes", -24.5f }, { "siren", -23.5f }, { "undertow", -24f }, { "lotus", -24f }, { "breakwater", -22.5f }, { "moon_mirror", -25f }, { "mirror_turn", -21.5f }, { "bottle_pour", -23.5f }, { "lantern_shut", -24f }, { "mimic", -25.5f }, { "tide_back", -22f },
            // moments (most land on the beat and duck the music)
            { "level_up", -21f }, { "cards_open", -24f }, { "card_pick", -23f }, { "reveal_legendary", -21.5f }, { "reveal_mythic", -21f },
            { "starburst", -22f }, { "starburst_end", -26f }, { "activity_start", -23f }, { "activity_win", -21.5f },
            { "activity_fail", -24f }, { "event_start", -23f }, { "event_end", -25f }, { "setpiece_start", -22f },
            { "boss_phase", -22f }, { "boss_rage", -21f }, { "set_sail", -22.5f }, { "relight", -21f }, { "game_over", -21f },
            { "new_best", -20.5f }, { "weather_storm", -26f }, { "weather_clear", -25.5f }, { "pause", -27f }, { "resume", -28f },
            { "zone_sting", -21f }, { "boss_intro", -20.5f }, { "boss_calmed", -20.5f },
            // creatures and the sea (before distance)
            { "splash_s", -26f }, { "splash_m", -24.5f }, { "splash_b", -23f }, { "whale_song", -22f }, { "whale_breach", -23f },
            { "whale_splashdown", -21.5f }, { "whale_warning", -22f }, { "bubble_net", -25f }, { "orca", -24.5f }, { "dolphin_blow", -26.5f }, { "orca_clicks", -31f },
            { "breath", -25f }, { "wave_sweep", -23.5f }, { "thunder", -25.5f }, { "ring_flash", -26f }, { "jet", -25.5f },
            { "ink", -25f }, { "arm_rise", -24f }, { "slam", -21.5f }, { "eye_open", -22.5f },
            // menus
            { "click", -28f }, { "ui_hover", -34f }, { "ui_back", -28f }, { "ui_open", -26.5f }, { "ui_close", -27.5f },
            { "ui_tab", -28.5f }, { "ui_page", -29f }, { "ui_toggle_on", -28f }, { "ui_toggle_off", -28.5f }, { "ui_buy", -24f },
            { "ui_deny", -28f }, { "ui_claim", -24f }, { "ui_refund", -25f }, { "ui_equip", -25f },
        };

        /// <summary>Gain that puts a clip at its mix-table loudness (before the Effects slider).</summary>
        public static float Level(string name)
        {
            float db;
            if (!Mix.TryGetValue(name, out db)) db = -25.5f;
            // The Effects slider sits at SettingsManager's SfxMix (0.8) by default: the table is measured there.
            return Mathf.Min(1f, Mathf.Pow(10f, (db - Loudness.ClipRef) / 20f) / 0.8f);
        }

        // Everything sounding together shares one budget, about one big moment's worth (-20 dB). While there is
        // room a sound plays at its table level; joining a pile-up it comes in softer (at most 4.5 dB), so five
        // things at once are one busy moment instead of five full-volume sounds stacked on the music.
        float Crowding(float volume)
        {
            if (volume <= 0f) return 1f;
            float budget = Mathf.Pow(10f, (-20f - Loudness.ClipRef) / 10f) * (sfxVolume / 0.8f) * (sfxVolume / 0.8f);
            float room = budget - sfx.Power() - sea.Power() - stings.Power();
            return Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0f, room) / (volume * volume)), 0.6f, 1f);
        }

        // What must always be heard: being hurt, held or warned.
        static bool Vital(string name)
        {
            return name == "hit_rock" || name == "hit_creature" || name == "shield_block" || name == "warn" || name == "grab" || name == "low_light";
        }

        /// <summary>Plays a clip on a free source of a pool, at its own pitch, pan and volume.</summary>
        int Fire(Pool pool, AudioClip clip, float volume, float pitch, float pan, bool vital = false)
        {
            if (clip == null) return -1;
            pitch = Mathf.Max(0.1f, pitch);
            volume = Mathf.Clamp01(volume);
            if (!vital) volume *= Crowding(volume);
            int index = pool.Free();
            pool.Book(index, volume, 0f, clip.length / pitch + 0.05f);
            AudioSource source = pool.sources[index];
            DropFade(source);
            source.Stop();
            source.clip = clip;
            source.pitch = pitch;
            source.panStereo = pan;
            source.volume = volume;
            source.Play();
            return index;
        }

        void DropFade(AudioSource source)
        {
            for (int i = fades.Count - 1; i >= 0; i--) if (fades[i].source == source) fades.RemoveAt(i);
        }

        /// <summary>Eases a sound that is still ringing down to 'share' of its volume, making way for the next one.</summary>
        void FadeTo(AudioSource source, float share, float seconds)
        {
            if (source == null || !source.isPlaying) return;
            DropFade(source);
            float to = source.volume * share;
            fades.Add(new Fade { source = source, to = to, rate = (source.volume - to) / Mathf.Max(0.01f, seconds) });
        }

        void UpdateFades(float dt)
        {
            for (int i = fades.Count - 1; i >= 0; i--)
            {
                Fade f = fades[i];
                f.source.volume = Mathf.MoveTowards(f.source.volume, f.to, f.rate * dt);
                if (f.source.volume <= f.to + 0.0001f || !f.source.isPlaying) fades.RemoveAt(i);
            }
        }

        // ---- distance
        //
        // Sounds out on the sea change with distance, not only in level: close by you hear every crack and
        // droplet; far off the top is soaked up by the air and spray (a low-pass on the source) and, for the
        // splashes, what reaches you is mostly the wash of it rolling over the water (a "far" recording,
        // blended in as the near one fades).
        const float NearDistance = 12f, FarDistance = 75f;

        struct Placement { public float atten, pan, far, cutoff; }

        Placement Place(Vector3 at, float panRange = 0.6f, float panShift = 0f)
        {
            Vector3 listener = BoatController.Instance != null ? BoatController.Instance.transform.position : at;
            Vector3 offset = at - listener; offset.y = 0f;
            float d = offset.magnitude;
            Placement p;
            p.atten = Mathf.Clamp(1f / (1f + d / 28f), 0.15f, 1f);
            p.pan = Mathf.Clamp(offset.x / 30f + panShift, -panRange, panRange);
            float t = Mathf.Clamp01((d - NearDistance) / (FarDistance - NearDistance));
            p.far = t * t * (3f - 2f * t);
            p.cutoff = 22000f * Mathf.Pow(2600f / 22000f, p.far);   // 22 kHz close, 2.6 kHz far out
            return p;
        }

        /// <summary>Plays on the sea pool with the placement's distance filter.</summary>
        void FireSea(AudioClip clip, float volume, float pitch, Placement p)
        {
            int i = Fire(sea, clip, volume, pitch, p.pan);
            if (i >= 0 && seaFilters != null) seaFilters[i].cutoffFrequency = p.cutoff;
        }

        /// <summary>
        /// Recorded sounds in Resources/Audio/&lt;group&gt;/ named key_0, key_1 ... replace the generated
        /// sound of the same key (the splashes: splash_s, splash_m, splash_b and their _far versions).
        /// </summary>
        void LoadRecordings()
        {
            var groups = new Dictionary<string, SortedDictionary<int, AudioClip>>();
            foreach (AudioClip clip in Resources.LoadAll<AudioClip>("Audio/Splash"))
            {
                int cut = clip.name.LastIndexOf('_');
                int take;
                if (cut <= 0 || !int.TryParse(clip.name.Substring(cut + 1), out take)) continue;
                string key = clip.name.Substring(0, cut);
                SortedDictionary<int, AudioClip> g;
                if (!groups.TryGetValue(key, out g)) groups[key] = g = new SortedDictionary<int, AudioClip>();
                g[take] = clip;
            }
            foreach (var kv in groups)
            {
                var list = new List<AudioClip>(kv.Value.Values);
                foreach (AudioClip c in list) c.hideFlags |= HideFlags.DontUnloadUnusedAsset;   // (fx outlives a Retry)
                fx[kv.Key] = list.ToArray();
            }
        }

        /// <summary>Plays a sound effect by name (a random variant) at its mix-table level times 'volume'.</summary>
        public void Play(string name, float volume, float pitch = 1f, float pan = 0f)
        {
            AudioClip[] clips;
            if (fx == null || !fx.TryGetValue(name, out clips) || clips.Length == 0) return;
            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip == null) return;
            Fire(sfx, clip, Level(name) * volume * sfxVolume, pitch * Mathf.Pow(2f, Random.Range(-4f, 4f) / 1200f), pan, Vital(name));
        }

        /// <summary>Plays one particular take of a sound (the orb ladder's rungs), at its mix-table level.</summary>
        public AudioSource PlayTake(string name, int take, float volume, float pitch = 1f, float pan = 0f)
        {
            AudioClip[] clips;
            if (fx == null || !fx.TryGetValue(name, out clips) || clips.Length == 0) return null;
            AudioClip clip = clips[Mathf.Clamp(take, 0, clips.Length - 1)];
            if (clip == null) return null;
            return sfx.sources[Fire(sfx, clip, Level(name) * volume * sfxVolume, pitch, pan)];
        }

        /// <summary>A menu sound: always the same take at the same pitch (in the zone's key).</summary>
        public void PlayUi(Ui kind)
        {
            string name; float vol;
            switch (kind)
            {
                case Ui.Hover: if (!Ready("ui_hover", 0.07f)) return; name = "ui_hover"; vol = 1f; break;
                case Ui.Back: name = "ui_back"; vol = 1f; break;
                case Ui.Open: name = "ui_open"; vol = 1f; break;
                case Ui.Close: name = "ui_close"; vol = 1f; break;
                case Ui.Tab: name = "ui_tab"; vol = 1f; break;
                case Ui.Page: name = "ui_page"; vol = 1f; break;
                case Ui.ToggleOn: name = "ui_toggle_on"; vol = 1f; break;
                case Ui.ToggleOff: name = "ui_toggle_off"; vol = 1f; break;
                case Ui.Buy: name = "ui_buy"; vol = 1f; break;
                case Ui.Deny: name = "ui_deny"; vol = 1f; break;
                case Ui.Claim: name = "ui_claim"; vol = 1f; break;
                case Ui.Refund: name = "ui_refund"; vol = 1f; break;
                case Ui.Equip: name = "ui_equip"; vol = 1f; break;
                default: name = "click"; vol = 1f; break;
            }
            AudioClip[] clips;
            if (fx == null || !fx.TryGetValue(name, out clips) || clips.Length == 0 || clips[0] == null) return;
            Fire(sfx, clips[0], Level(name) * vol * sfxVolume, KeyPitch(), 0f, true);
        }

        /// <summary>A sound at a place in the world: panned by where it is, quieter far away, rate-limited.</summary>
        public void PlayAt(string name, Vector3 at, float volume, float gap, bool tonal = true)
        {
            if (!Ready(name, gap)) return;
            Vector3 listener = BoatController.Instance != null ? BoatController.Instance.transform.position : at;
            Vector3 offset = at - listener; offset.y = 0f;
            Play(name, volume * Mathf.Max(0.32f, 1f / (1f + offset.magnitude / 40f)), tonal ? ChordPitch() : Random.Range(0.95f, 1.05f), Mathf.Clamp(offset.x / 30f, -0.5f, 0.5f));
        }

        /// <summary>Dips the music (and half as much the ambience) to 'gain' for 'seconds'.</summary>
        public void Duck(float gain, float seconds)
        {
            duckDepth = Mathf.Min(duckDepth, Mathf.Lerp(1f, gain, 0.6f));   // a gentle lean, not a pump
            duckUntil = Mathf.Max(duckUntil, Time.unscaledTime + seconds);
        }

        /// <summary>
        /// The dsp time of the music's next beat if it comes within 'maxWait' seconds (else the next
        /// eighth, else now). Musical moments land on the grid of whatever piece is playing.
        /// </summary>
        double NextBeat(float maxWait)
        {
            double now = AudioSettings.dspTime + 0.02;
            for (int div = 1; div <= 2; div *= 2)
            {
                double next = NextStep(now, div);
                if (next - now <= maxWait) return next;
            }
            return now;
        }

        /// <summary>The first grid point at or after 'from' (div 1 = beats, 4 = sixteenths); 'from' itself with no music.</summary>
        double NextStep(double from, int div)
        {
            if (live < 0) return from;
            Deck d = decks[live];
            if (!d.active || d.bpm <= 0f || from < d.startDsp || d.level < 0.3f) return from;
            double grid = 60.0 / d.bpm / div;
            return d.startDsp + System.Math.Ceiling((from - d.startDsp) / grid) * grid;
        }

        /// <summary>Plays a sound on the music's next beat, in the chord sounding then, ducking the music under it.</summary>
        public void PlayOnBeat(string name, float volume, float maxWait, float duckTo = 0.8f, float duckFor = 1.2f, bool chord = true)
        {
            AudioClip[] clips;
            if (fx == null || !fx.TryGetValue(name, out clips) || clips.Length == 0) return;
            double at = NextBeat(maxWait);
            Schedule(clips[Random.Range(0, clips.Length)], Level(name) * volume, chord ? ChordPitch(at) : KeyPitch(), at);
            Duck(duckTo, (float)(at - AudioSettings.dspTime) + duckFor);
        }

        AudioSource Schedule(AudioClip clip, float volume, float pitch, double at)
        {
            if (clip == null) return null;
            volume = Mathf.Clamp01(volume * sfxVolume);
            volume *= Crowding(volume);
            int i = stings.Free();
            stings.Book(i, volume, (float)(at - AudioSettings.dspTime), clip.length / Mathf.Max(0.1f, pitch) + 0.05f);
            AudioSource source = stings.sources[i];
            DropFade(source);
            source.Stop();
            source.clip = clip;
            source.pitch = pitch;
            source.volume = volume;
            source.PlayScheduled(at);
            return source;
        }

        /// <summary>
        /// The reward jingles (the combo family, a perfect chain) share one voice. The orb itself rings on the
        /// catch; the jingle answers it on the music's next sixteenth. When one catch earns several, only the
        /// one with the highest rank plays; a later one makes the last fade as it takes over.
        /// </summary>
        void PlayReward(string name, int rank)
        {
            AudioClip[] clips;
            if (fx == null || !fx.TryGetValue(name, out clips) || clips.Length == 0) return;
            double now = AudioSettings.dspTime;
            bool mine = rewardSource != null && rewardAt > now - 0.45;   // still waiting, or only just begun
            if (mine && rank <= rewardRank) return;
            if (rewardSource != null && rewardSource.clip == rewardClip)
            {
                if (rewardAt > now) rewardSource.Stop();
                else if (rewardAt > now - 3.0) FadeTo(rewardSource, 0.25f, 0.12f);
            }
            double at = NextStep(now + 0.045, 4);
            rewardSource = Schedule(clips[0], Level(name), ChordPitch(at), at);
            rewardClip = clips[0];
            rewardRank = rank;
            rewardAt = at;
            Duck(rank >= 3 ? 0.75f : 0.85f, (float)(at - now) + 0.35f);
        }

        public void PlaySfx(AudioClip clip, float volume, float pitch = 1f)
        {
            if (clip == null) return;
            Fire(sfx, clip, volume * sfxVolume, pitch, 0f, true);
        }

        bool Ready(string name, float gap)
        {
            float last;
            if (lastPlayed.TryGetValue(name, out last) && Time.unscaledTime - last < gap) return false;
            lastPlayed[name] = Time.unscaledTime;
            return true;
        }

        /// <summary>
        /// Semitones from A to the key of the piece that is playing. Asked of the music, not of the zone: a
        /// boss piece is minor in every zone, and a new zone's piece may still be on its way in.
        /// </summary>
        int KeyNow()
        {
            if (live >= 0 && decks[live].track != null) return decks[live].track.keyShift;
            int zone = 0;
            GameManager game = GameManager.Instance;
            if (VoyageDirector.Instance != null && game != null && game.State != GameState.Menu && game.State != GameState.Intro)
                zone = Mathf.Clamp(VoyageDirector.Instance.ZoneIndex, 0, LastZone);
            return KeyShift[zone];
        }

        /// <summary>
        /// The orb chimes are rendered in F#; this moves them into the key by the shortest way
        /// (at most a few semitones), so they stay high and bright in every zone. (KeyPitch would drop
        /// them a fifth in Lantern Bay, which is in D.) They keep to the key, not the chord: the ladder has
        /// to climb.
        /// </summary>
        float OrbPitch()
        {
            int shift = KeyNow() - SoundBank.OrbKeyFromA;
            shift = ((shift % 12) + 12) % 12;
            if (shift > 5) shift -= 12;
            return Mathf.Pow(2f, shift / 12f);
        }

        /// <summary>Pitch that moves a sound rendered in A into the music's key (plus 'semitones'): signals, menus and
        /// sounds that climb a scale of their own, which must sound the same whatever the chord.</summary>
        public float KeyPitch(int semitones = 0) { return Mathf.Pow(2f, (KeyNow() + semitones) / 12f); }

        /// <summary>Pitch that moves a sound rendered in A onto the chord the music is playing now.</summary>
        public float ChordPitch() { return ChordPitch(AudioSettings.dspTime); }

        /// <summary>The same, for the chord at a dsp time (a sound scheduled ahead).</summary>
        float ChordPitch(double at)
        {
            Deck d = live >= 0 ? decks[live] : null;
            Track t = d != null ? d.track : null;
            if (t == null || t.chordShift == null || t.chordShift.Length == 0 || t.chordSeconds <= 0f || at < d.startDsp) return KeyPitch();
            int slot = (int)((long)((at - d.startDsp) / t.chordSeconds + 0.02) % t.chordShift.Length);   // (a hair before the change counts as after it)
            return Mathf.Pow(2f, t.chordShift[slot] / 12f);
        }

        /// <summary>
        /// A sea sound at a place in the world: quieter with distance from the boat and panned by where it
        /// is. Each kind is rate-limited so a porpoising pod or a storm of splashes stays gentle.
        /// </summary>
        public void PlayCue(SeaCue cue, Vector3 at, float intensity = 1f)
        {
            if (fx == null) return;
            string name; float vol, gap;
            switch (cue)
            {
                case SeaCue.SmallSplash: name = "splash_s"; vol = 1f; gap = 0.7f; break;
                case SeaCue.MediumSplash: name = "splash_m"; vol = 1f; gap = 0.3f; break;
                case SeaCue.BigSplash: name = "splash_b"; vol = 1f; gap = 0.3f; break;
                case SeaCue.WhaleSong: name = "whale_song"; vol = 1f; gap = 3f; break;
                case SeaCue.BubbleNet: name = "bubble_net"; vol = 1f; gap = 1.5f; break;
                case SeaCue.OrcaCall: name = "orca"; vol = 1f; gap = 2.5f; break;
                case SeaCue.DolphinCall: name = "dolphin_blow"; vol = 1f; gap = 1.8f; break;
                case SeaCue.WaveSweep: name = "wave_sweep"; vol = 1f; gap = 1f; break;
                case SeaCue.RingFlash: name = "ring_flash"; vol = 1f; gap = 0.25f; break;
                case SeaCue.Jet: name = "jet"; vol = 1f; gap = 0.3f; break;
                case SeaCue.Ink: name = "ink"; vol = 1f; gap = 0.5f; break;
                case SeaCue.ArmRise: name = "arm_rise"; vol = 1f; gap = 0.6f; break;
                case SeaCue.Slam: name = "slam"; vol = 1f; gap = 0.35f; break;
                case SeaCue.EyeOpen: name = "eye_open"; vol = 1f; gap = 2f; break;
                default: name = "breath"; vol = 1f; gap = 1.2f; break;
            }
            if (cue == SeaCue.OrcaCall || cue == SeaCue.DolphinCall || cue == SeaCue.WhaleSong || cue == SeaCue.Breath)
            {
                bool sighting;
                if (!CreatureMayCall(cue, out sighting)) return;
                Voice(name, at, Mathf.Min(1.4f, intensity), 0.04f);
                if (cue == SeaCue.WhaleSong) Duck(0.72f, 3.5f);   // a whale lives in the music's own range: make room for it
                // A sighting is a moment: the pod answers. After that only now and then.
                if (cue != SeaCue.Breath && (sighting || Random.value < 0.3f)) StartCoroutine(PodAnswers(cue, at, Mathf.Min(1.4f, intensity)));
                return;
            }
            if (!Ready(name, gap)) return;
            AudioClip[] clips;
            if (!fx.TryGetValue(name, out clips) || clips.Length == 0) return;
            Placement p = Place(at);
            float level = Level(name) * vol * Mathf.Min(1.4f, intensity) * p.atten * sfxVolume;
            float pitch = Random.Range(0.96f, 1.04f);
            int take = FreshTake(name, clips.Length);
            // A splash with a far recording: near and far crossfade (equal power) with distance.
            AudioClip[] farClips;
            if (fx.TryGetValue(name + "_far", out farClips) && farClips.Length > 0)
            {
                float nearGain = Mathf.Cos(p.far * Mathf.PI * 0.5f), farGain = Mathf.Sin(p.far * Mathf.PI * 0.5f);
                if (nearGain > 0.05f) FireSea(clips[take], level * nearGain, pitch, p);
                if (farGain > 0.05f) FireSea(farClips[take % farClips.Length], level * farGain, pitch, p);
                return;
            }
            FireSea(clips[take], level, pitch, p);
        }

        // ---- creature voices
        //
        // The creature scripts ask for a call whenever one surfaces, hunts or swims by, which is often.
        // Real pods are quieter than that: they call when they first show up, then fall silent and call
        // again now and then, at no fixed rhythm. So the first request after a quiet spell is a sighting
        // and always plays (with the pod answering); after that a call needs a random gap to have passed
        // (different every time) and then a coin toss, so calls arrive as events, not as a loop.
        readonly Dictionary<SeaCue, float> creatureLast = new Dictionary<SeaCue, float>();
        readonly Dictionary<SeaCue, float> creatureNext = new Dictionary<SeaCue, float>();

        bool CreatureMayCall(SeaCue cue, out bool sighting)
        {
            float now = Time.time, last, next;
            if (!creatureLast.TryGetValue(cue, out last)) last = -999f;
            if (!creatureNext.TryGetValue(cue, out next)) next = 0f;
            float quiet = cue == SeaCue.WhaleSong ? 45f : cue == SeaCue.Breath ? 12f : 30f;
            sighting = now - last > quiet;
            if (!sighting)
            {
                if (now < next) return false;
                if (Random.value > (cue == SeaCue.Breath ? 0.5f : 0.35f)) { creatureNext[cue] = now + Random.Range(1.5f, 4f); return false; }
            }
            creatureLast[cue] = now;
            switch (cue)
            {
                case SeaCue.WhaleSong: creatureNext[cue] = now + Random.Range(16f, 32f); break;
                case SeaCue.Breath: creatureNext[cue] = now + Random.Range(5f, 11f); break;
                default: creatureNext[cue] = now + Random.Range(9f, 20f); break;
            }
            return true;
        }

        readonly Dictionary<string, Vector2Int> recentTakes = new Dictionary<string, Vector2Int>();

        /// <summary>A random take that is neither of the last two played (so a pod never says the same thing twice running).</summary>
        int FreshTake(string name, int count)
        {
            Vector2Int recent;
            if (!recentTakes.TryGetValue(name, out recent)) recent = new Vector2Int(-1, -1);
            int pick = Random.Range(0, count);
            for (int tries = 0; tries < 8 && count > 2 && (pick == recent.x || pick == recent.y); tries++) pick = Random.Range(0, count);
            if (count == 2 && pick == recent.x) pick = 1 - pick;
            recentTakes[name] = new Vector2Int(pick, recent.x);
            return pick;
        }

        /// <summary>A creature sound at a place: panned, quieter with distance, a fresh take, a little pitch spread.</summary>
        void Voice(string name, Vector3 at, float volume, float pitchSpread, float panShift = 0f)
        {
            AudioClip[] clips;
            if (fx == null || !fx.TryGetValue(name, out clips) || clips.Length == 0) return;
            Placement p = Place(at, 0.7f, panShift);
            p.atten = Mathf.Max(0.3f, p.atten);   // a call carries over the water further than a splash
            FireSea(clips[FreshTake(name, clips.Length)], Level(name) * volume * p.atten * sfxVolume, Random.Range(1f - pitchSpread, 1f + pitchSpread), p);
        }

        // The rest of the pod joins in: orcas answer each other and click, another dolphin surfaces and
        // blows, a second whale sings from far off.
        IEnumerator PodAnswers(SeaCue cue, Vector3 at, float intensity)
        {
            switch (cue)
            {
                case SeaCue.OrcaCall:
                {
                    int replies = Random.Range(0, 3);
                    for (int i = 0; i < replies; i++)
                    {
                        yield return new WaitForSeconds(Random.Range(0.5f, 1.4f));
                        Voice("orca", at + new Vector3(Random.Range(-14f, 14f), 0f, Random.Range(-8f, 8f)), intensity * Random.Range(0.6f, 0.85f), 0.08f, Random.Range(-0.3f, 0.3f));
                    }
                    if (Random.value < 0.2f) { yield return new WaitForSeconds(Random.Range(0.2f, 0.8f)); Voice("orca_clicks", at, intensity, 0.05f); }
                    break;
                }
                case SeaCue.DolphinCall:
                {
                    // Another of the pod surfaces beside it and blows too.
                    if (Random.value < 0.6f)
                    {
                        yield return new WaitForSeconds(Random.Range(0.35f, 0.9f));
                        Voice("dolphin_blow", at + new Vector3(Random.Range(-8f, 8f), 0f, Random.Range(-4f, 4f)), intensity * Random.Range(0.6f, 0.85f), 0.08f, Random.Range(-0.35f, 0.35f));
                    }
                    break;
                }
                case SeaCue.WhaleSong:
                {
                    if (Random.value < 0.5f)
                    {
                        yield return new WaitForSeconds(Random.Range(2.5f, 4.5f));
                        float side = Random.value < 0.5f ? -1f : 1f;
                        Voice("whale_song", at + new Vector3(side * 50f, 0f, Random.Range(20f, 60f)), intensity * 0.7f, 0.06f, side * 0.35f);
                        Duck(0.8f, 3f);
                    }
                    break;
                }
            }
        }

        // Menu buttons call this.
        public void PlayClick() { Play("click", 1f, Random.Range(0.97f, 1.03f)); }

        public void PlayLevelUp(int level) { Play("level_up", 1f, ChordPitch()); }

        /// <summary>The cards fan out; a Legendary or Mythic among them rings a bell.</summary>
        public void PlayCardsOpen(Rarity best, bool special)
        {
            Play("cards_open", 1f, ChordPitch());
            if (special) return;
            if (best == Rarity.Mythic) Play("reveal_mythic", 1f, ChordPitch());
            else if (best >= Rarity.Legendary) Play("reveal_legendary", 1f, ChordPitch());
        }

        public void PlayCardPicked() { Play("card_pick", 1f, ChordPitch()); }

        void PlaySting(string key, bool second, string fallback, float volume)
        {
            Track t;
            AudioClip clip = tracks.TryGetValue(key, out t) ? (second ? t.sting2 : t.sting) : null;
            string level = key.StartsWith("boss") ? (second ? "boss_calmed" : "boss_intro") : "zone_sting";
            if (clip != null) { PlaySfx(clip, Level(level) * volume); Duck(0.75f, 2f); }
            else if (fallback != null) PlayOnBeat(fallback, volume, 0.6f, 0.75f, 2f);
        }

        // ================================================================== events

        // Each orb of a chain is the next glass up the scale: eight real steps up, then an endless rising
        // (Shepard) scale, so it keeps climbing however long the chain gets. A broken chain starts again
        // from the first note.
        void HandleOrb(Orb orb)
        {
            orbRung++;
            int take = orbRung < SoundBank.OrbRungs ? orbRung : SoundBank.OrbRungs + (orbRung - SoundBank.OrbRungs) % SoundBank.OrbLoop;
            // Panned toward where the orb was caught: the chain walks across the stereo field as you weave.
            float pan = 0f;
            if (orb != null && BoatController.Instance != null)
                pan = Mathf.Clamp((orb.transform.position.x - BoatController.Instance.transform.position.x) / 6f, -0.3f, 0.3f);
            if (lastOrb != null && lastOrb.clip == lastOrbClip) FadeTo(lastOrb, 0.4f, 0.25f);   // the glass before it steps back, or neighbouring notes ring on as a cluster
            lastOrb = PlayTake(orb != null && orb.IsDare ? "dare_orb" : "orb", take, 1f, OrbPitch(), pan);
            lastOrbClip = lastOrb != null ? lastOrb.clip : null;
        }

        /// <summary>Every orb of a chain caught (OrbSpawner).</summary>
        public void PlayPerfectChain() { PlayReward("perfect_chain", 2); }

        /// <summary>Second Wind relights the lantern (LightMeter).</summary>
        public void PlayRelight() { Play("relight", 1f, ChordPitch()); Duck(0.7f, 2f); }

        /// <summary>A creature lulled by an ability (AbilityFx.StunBurst).</summary>
        public void PlayStun(Vector3 at) { PlayAt("stun", at, 1f, 0.35f); }

        float lastMultiplier = 1f;
        void HandleCombo(int combo, float multiplier)
        {
            ComboSystem cs = ComboSystem.Instance;
            bool maxed = cs != null && multiplier >= cs.maxMultiplier - 0.001f;
            if (maxed && lastMultiplier < cs.maxMultiplier - 0.001f) PlayReward("combo_max", 4);
            else if (combo > 0 && combo % 10 == 0) PlayReward("combo", 3);
            else if (multiplier > lastMultiplier + 0.01f && combo > 0) PlayReward("combo_step", 1);
            lastMultiplier = multiplier;
            if (combo <= 0) orbRung = -1;
            comboLeftSeen = 1f;
        }

        void HandleComboEnded(int lost)
        {
            orbRung = -1;
            if (lost >= 5) Play("combo_end", 1f, ChordPitch());
        }

        /// <summary>A boss calmed a little (BossDirector.AddCalm); the last push plays the calmed sting instead.</summary>
        public void PlayCalmGain(float calm01)
        {
            if (calm01 >= 0.999f || !Ready("calm_gain", 0.4f)) return;
            Play("calm_gain", 1f, KeyPitch(CalmSteps[Mathf.Clamp((int)(calm01 * CalmSteps.Length), 0, CalmSteps.Length - 1)]));   // climbs as the meter fills
        }

        /// <summary>A sky strike: the falling whistle (when a star drops) and the landing.</summary>
        public void PlayStrikeFall(Vector3 at) { PlayAt("star_fall", at, 1f, 0.1f, false); }
        public void PlayStrikeImpact(Vector3 at) { PlayAt("strike_impact", at, 1f, 0.12f, false); }

        // A Captain's Log goal finished during a run.
        void HandleLog()
        {
            GameManager game = GameManager.Instance;
            if (game == null || !game.IsPlaying) return;
            int n = VoyageLog.Claimable;
            if (lastClaimable >= 0 && n > lastClaimable) PlayOnBeat("log_goal", 1f, 0.25f, 0.9f, 0.8f);
            lastClaimable = n;
        }

        void HandleEncounterEnded(EncounterKind kind)
        {
            GameManager game = GameManager.Instance;
            if (game != null && game.IsPlaying && Ready("encounter_clear", 4f)) Play("encounter_clear", 1f, ChordPitch());
        }

        void HandleDash() { Play("dash", 1f, Random.Range(0.95f, 1.05f)); }

        void HandleHit(Obstacle obstacle)
        {
            bool creature = obstacle != null && obstacle.IsCreature;
            Play(creature ? "hit_creature" : "hit_rock", 0.48f, Random.Range(0.92f, 1.05f));
            hitMuffle = 1f;          // the music goes under for a moment, like a jolt, instead of the hit shouting over it
            Duck(0.7f, 0.25f);
        }

        void HandleNearMiss(int points) { if (Ready("near_miss", 0.25f)) Play("near_miss", 1f, ChordPitch()); }
        void HandleStarburst() { Play("starburst", 1f, ChordPitch()); Duck(0.75f, 1.6f); }
        void HandleStarburstEnded() { Play("starburst_end", 1f, ChordPitch()); }
        void HandleWhaleWarning() { Play("whale_warning", 1f); Duck(0.8f, 2.5f); }
        void HandleWhale() { Play("whale_breach", 1f); Play("whale_song", 1f, Random.Range(0.92f, 1.02f)); }
        void HandleSplash() { Play("whale_splashdown", 1f); }
        void HandleRunStarted()
        {
            bossMusicAt = -1f;
            lastMultiplier = 1f; lastBoss = null; nextLowLight = 0f;
            orbRung = -1; comboLeftSeen = 1f; lastKm = 0; lastClaimable = VoyageLog.Claimable;
            Play("set_sail", 1f, ChordPitch());
            Duck(0.8f, 1.5f);
        }

        void HandleGameOver() { Play("game_over", 1f, ChordPitch()); Duck(0.7f, 3f); }

        void HandleRunRecorded(bool best)
        {
            if (best) StartCoroutine(After(2.4f, () => PlayOnBeat("new_best", 1f, 0.9f, 0.7f, 3f)));
        }

        void HandleZone(VoyageDirector.Zone zone, int voyage)
        {
            VoyageDirector v = VoyageDirector.Instance;
            if (v == null || v.Stage == 0) return;
            PlaySting("zone" + Mathf.Clamp(v.ZoneIndex, 0, LastZone), false, "activity_start", 1f);
        }

        void HandleBossStarted(Boss b)
        {
            bossZone = VoyageDirector.Instance != null ? Mathf.Clamp(VoyageDirector.Instance.ZoneIndex, 0, LastZone) : 0;
            bossMusicAt = Time.unscaledTime + 2.3f;   // the boss piece comes in on the last taiko
            Request("boss" + bossZone);
            PlaySting("boss" + bossZone, false, "event_start", 1f);
        }

        void HandleBossCalmed(Boss b) { PlaySting("boss" + bossZone, true, "activity_win", 1f); }

        void HandleActivityStarted(Activity a) { PlayOnBeat("activity_start", 1f, 0.6f); }
        void HandleActivityEnded(Activity a, bool won) { PlayOnBeat(won ? "activity_win" : "activity_fail", won ? 0.5f : 0.38f, 0.6f, 0.75f, 2f); }
        void HandleSeaEvent(SeaEvent e) { PlayOnBeat("event_start", 1f, 0.6f, 0.8f, 2f); }
        void HandleSeaEventEnded(SeaEvent e) { if (GameManager.Instance != null && GameManager.Instance.IsPlaying) PlayOnBeat("event_end", 1f, 0.6f, 0.9f, 1.2f); }
        void HandleSetPiece(string title) { PlayOnBeat("setpiece_start", 1f, 0.6f, 0.75f, 2.5f); }
        void HandleSetPieceFinished(bool clean) { if (clean) PlayOnBeat("activity_win", 1f, 0.6f, 0.75f, 2f); }

        void HandleAbilityReady(string id) { if (Ready("ability_ready", 1.5f)) Play("ability_ready", 1f, ChordPitch()); }
        void HandleAbilityDenied(string id) { if (Ready("ability_denied", 0.25f)) Play("ui_deny", 0.7f, ChordPitch()); }
        void HandleBlocked(Obstacle o)
        {
            if (o != null && !o.isActiveAndEnabled) return;   // it burst: Breakwater has its own sound
            if (Time.time - MoonMirror.LastTurned < 0.05f) { Play("mirror_turn", 1f, ChordPitch()); return; }
            Play("shield_block", 1f, ChordPitch());
        }
        void HandleBreakFree() { Play("break_free", 1f, ChordPitch()); }

        void HandleState(GameState state)
        {
            if (state == GameState.Paused) Play("pause", 1f, KeyPitch());
            else if (state == GameState.Playing && lastState == GameState.Paused) Play("resume", 1f, KeyPitch());
            lastState = state;
        }

        void HandleWeather(Weather w)
        {
            GameManager game = GameManager.Instance;
            if (game == null || !game.IsPlaying) return;
            if (w == Weather.Storm) Play("weather_storm", 1f, 1f);
            else if (Storm() > 0.2f) PlayOnBeat("weather_clear", 1f, 0.9f, 1f, 0f);
        }

        // Pearls found at sea (bosses, activities, distance at game over): a little cascade. In the
        // harbour the buttons play their own sounds.
        void HandlePearls()
        {
            int now = Pearls.Total;
            GameManager game = GameManager.Instance;
            bool atSea = game != null && game.State != GameState.Menu && game.State != GameState.Intro;
            if (now > lastPearls && lastPearls >= 0 && atSea && Ready("pearls", 0.4f)) Play("ui_claim", 1f, ChordPitch());
            lastPearls = now;
        }

        void HandleAbility(string id)
        {
            switch (id)
            {
                case "lantern_flare": Play("flare", 1f, ChordPitch()); break;
                case "wisp_orbit": if (Ready("wisp", 0.3f)) Play("wisp", 1f, ChordPitch()); break;
                case "moonbeam": Play("moonbeam", 1f, ChordPitch()); break;
                case "starcall": Play("starcall", 1f, ChordPitch()); break;
                case "glow_trail": Play("glow_trail", 1f, ChordPitch()); break;
                case "bubble_shield": Play("bubble_shield", 1f, ChordPitch()); break;
                case "firefly_lure": Play("firefly", 1f, ChordPitch()); break;
                case "paper_double": Play("cranes", 1f, ChordPitch()); break;
                case "siren_song": Play("siren", 1f, ChordPitch()); break;
                case "lotus_bloom": Play("lotus", 1f, ChordPitch()); break;
                case "breakwater": Play("breakwater", 1f, ChordPitch()); break;
                case "moon_mirror": Play("moon_mirror", 1f, ChordPitch()); break;
                case "bottled_light": Play("bottle_pour", 1f, ChordPitch()); break;
                case "dark_lantern": Play("lantern_shut", 1f, ChordPitch()); break;
                case "little_mimic": Play("mimic", 1f, ChordPitch()); break;
                case "tide_memory": Play("tide_back", 1f, ChordPitch()); break;
                case "whale_leap": Play("whale_song", 1f); Play("undertow", 0.5f); break;
                case WaveRide.CardId: Play("undertow", 0.7f, 1.25f); break;
                case BulletTime.CardId: Play("undertow", 0.9f, 0.7f); break;
                case IceRoad.CardId: Play("moon_mirror", 1f, 0.8f); Play("glow_trail", 0.7f, 1.2f); break;
                case KrakensDebt.CardId: Play("arm_rise", 1f, 0.9f); Play("undertow", 0.8f, 0.8f); break;
                case DragonWakes.CardId: Play("thunder", 1f, 0.8f); Play("whale_song", 0.9f, 0.6f); break;
            }
        }

        void HandleLightning(float strength)
        {
            StartCoroutine(After(Random.Range(0.3f, 1.4f), () => Play("thunder", 0.75f + 0.25f * strength, Random.Range(0.85f, 1f))));
        }

        static IEnumerator After(float seconds, System.Action action)
        {
            yield return new WaitForSecondsRealtime(seconds);   // light travels faster than sound
            action();
        }
    }
}
