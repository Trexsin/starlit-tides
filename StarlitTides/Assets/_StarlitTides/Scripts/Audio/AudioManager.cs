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
// Effects: water by size, creatures (whale songs, breaths, orca and dolphin calls, bubble nets), boat
// hits on rock and on creatures, dashes, near misses, abilities, cards, level-ups, activities, sea
// events, set pieces, a soft knock for caution signs, thunder after lightning.
// Tonal effects are pitched into the current zone's key, so they always sit inside the music.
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

        public enum SeaCue { SmallSplash, MediumSplash, BigSplash, WhaleSong, BubbleNet, OrcaCall, DolphinCall, WaveSweep, Breath }

        // Semitones from A down (or up) to each zone's major key (minor zones use their relative major).
        static readonly int[] KeyShift = { -7, -5, -2, -5, -4, -4 };
        static readonly int[] OrbSteps = { 0, 2, 4, 7, 9, 12, 14 };

        class Deck
        {
            public string key;
            public AudioSource bed, drive;
            public AudioLowPassFilter lpBed, lpDrive;
            public float level, drivel, fadeIn = 3.5f;
            public bool active;
        }

        class Track { public AudioClip bed, drive, sting, sting2, amb; }

        readonly Deck[] decks = new Deck[2];
        int live = -1;
        readonly Dictionary<string, Track> tracks = new Dictionary<string, Track>();
        readonly Dictionary<string, Task<RenderedTrack>> rendering = new Dictionary<string, Task<RenderedTrack>>();
        readonly HashSet<string> failed = new HashSet<string>();
        bool converting;

        AudioSource wavesSource, windSource, rainSource, boatSource;
        AudioLowPassFilter boatFilter;
        readonly AudioSource[] zoneAmb = new AudioSource[2];
        readonly float[] zoneAmbLevel = new float[2];
        int zoneAmbLive;
        string zoneAmbKey;

        AudioSource[] sfx, sea;
        int nextSfx, nextSea;
        Dictionary<string, AudioClip[]> fx;
        Task<Dictionary<string, List<float[]>>> fxTask;
        Task<float[][]> loopsTask;
        bool loopsReady;

        float duck = 1f, cutoff = 22000f;
        int bossZone;
        float bossMusicAt = -1f;
        readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        float warnSeen = -10f, nextEvict;

        // ================================================================== setup

        void Awake()
        {
            Instance = this;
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
            sfx = new AudioSource[14];
            for (int i = 0; i < sfx.Length; i++) sfx[i] = MakeSource("SFX " + i, false);
            sea = new AudioSource[8];
            for (int i = 0; i < sea.Length; i++) sea[i] = MakeSource("Sea " + i, false);

            // Pure maths only, so it runs off the main thread (no hitch at startup).
            fxTask = Task.Run(() => SoundBank.Effects());
            loopsTask = Task.Run(() => new[] { SoundBank.Waves(), SoundBank.Wind(), SoundBank.Rain(), SoundBank.BoatWater() });
            Request("zone0");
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
            source.spatialBlend = 0f;
            source.volume = 0f;
            return source;
        }

        static AudioClip MakeClip(string name, float[] interleaved)
        {
            if (interleaved == null || interleaved.Length < 4) return null;
            AudioClip clip = AudioClip.Create(name, interleaved.Length / 2, 2, Synth.Rate, false);
            clip.SetData(interleaved, 0);
            return clip;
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
        }

        void OnDisable()
        {
            Orb.OnCollected -= HandleOrb;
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
            if (fx == null && fxTask != null && fxTask.IsCompleted)
            {
                if (fxTask.IsFaulted) Debug.LogException(fxTask.Exception);
                else
                {
                    fx = new Dictionary<string, AudioClip[]>();
                    foreach (var kv in fxTask.Result)
                    {
                        AudioClip[] clips = new AudioClip[kv.Value.Count];
                        for (int i = 0; i < clips.Length; i++) clips[i] = MakeClip(kv.Key, kv.Value[i]);
                        fx[kv.Key] = clips;
                    }
                }
                fxTask = null;
            }
            if (!loopsReady && loopsTask != null && loopsTask.IsCompleted)
            {
                if (loopsTask.IsFaulted) Debug.LogException(loopsTask.Exception);
                else
                {
                    float[][] l = loopsTask.Result;
                    StartLoop(wavesSource, MakeClip("Sea", l[0]));
                    StartLoop(windSource, MakeClip("Wind", l[1]));
                    StartLoop(rainSource, MakeClip("Rain", l[2]));
                    StartLoop(boatSource, MakeClip("Boat Water", l[3]));
                    loopsReady = true;
                }
                loopsTask = null;
            }
            if (converting) return;
            foreach (var kv in rendering)
            {
                if (!kv.Value.IsCompleted) continue;
                string key = kv.Key;
                Task<RenderedTrack> task = kv.Value;
                rendering.Remove(key);
                if (task.IsFaulted) { Debug.LogException(task.Exception); failed.Add(key); }
                else StartCoroutine(Convert(key, task.Result));
                break;
            }
        }

        // One clip per frame, so turning a piece into clips never hitches.
        IEnumerator Convert(string key, RenderedTrack r)
        {
            converting = true;
            Track t = new Track();
            t.bed = MakeClip(key + " bed", r.bed); r.bed = null; yield return null;
            t.drive = MakeClip(key + " drive", r.drive); r.drive = null; yield return null;
            t.amb = MakeClip(key + " ambience", r.ambience); r.ambience = null; yield return null;
            t.sting = MakeClip(key + " sting", r.sting);
            t.sting2 = MakeClip(key + " sting 2", r.sting2);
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
            int zone = menu || voyage == null ? 0 : Mathf.Clamp(voyage.ZoneIndex, 0, 5);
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

            for (int i = 0; i < 2; i++)
            {
                Deck d = decks[i];
                if (!d.active) continue;
                bool isLive = i == live;
                d.level = Mathf.MoveTowards(d.level, isLive ? 1f : 0f, dt / (isLive ? d.fadeIn : 2.5f));
                if (isLive) d.drivel = Mathf.MoveTowards(d.drivel, driveTarget, dt * (bossOn ? 0.4f : 0.22f));
                if (!isLive && d.level <= 0f) { d.bed.Stop(); d.drive.Stop(); d.active = false; continue; }
                float v = musicVolume * d.level * duck;
                d.bed.volume = v * 0.85f;
                d.drive.volume = v * d.drivel;
                d.lpBed.cutoffFrequency = d.lpDrive.cutoffFrequency = cutoff;
            }

            UpdateAmbience(dt, game, state, zone);
            UpdateCues(state);

            if (Time.unscaledTime > nextEvict)
            {
                nextEvict = Time.unscaledTime + 5f;
                Evict(want, "zone" + zone, "zone" + NextZone(zone), "boss" + zone, menu ? "zone0" : "zone" + zone);
            }
        }

        static int NextZone(int zone) { return zone >= 5 ? 1 : zone + 1; }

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
            return Mathf.Clamp01(target * 0.8f);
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
            float boatTarget = over ? 0f : ambienceVolume * (playing ? 0.12f + 0.2f * speed01 + 0.1f * turn : 0.06f);
            boatSource.volume = Mathf.MoveTowards(boatSource.volume, boatTarget, dt * 0.6f);
            boatSource.pitch = 0.95f + 0.1f * speed01;
            boatFilter.cutoffFrequency = Mathf.Lerp(boatFilter.cutoffFrequency, 700f + 2600f * Mathf.Max(speed01, turn), 1f - Mathf.Exp(-2f * dt));

            float waveScale = OceanController.Instance != null ? OceanController.Instance.waveScale : 1f;
            wavesSource.volume = ambienceVolume * Mathf.Clamp01(0.5f + waveScale * 0.2f + storm * 0.2f);
            windSource.volume = ambienceVolume * (0.06f + storm * 0.5f);
            rainSource.volume = ambienceVolume * storm * storm * 0.65f;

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
                zoneAmb[i].volume = ambienceVolume * 0.5f * zoneAmbLevel[i] * (over ? 0.6f : 1f);
                if (i != zoneAmbLive && zoneAmbLevel[i] <= 0f && zoneAmb[i].isPlaying) zoneAmb[i].Stop();
            }
        }

        // A soft knock when a caution sign appears.
        void UpdateCues(GameState state)
        {
            if (state != GameState.Playing) return;
            float w = AttackDirector.LastWarnTime;
            if (w > warnSeen + 0.6f) Play("warn", 0.22f, KeyPitch());
            warnSeen = Mathf.Max(warnSeen, w);

        }

        // ================================================================== playing

        /// <summary>Plays a sound effect by name (a random variant), volume 0..1 before the SFX setting.</summary>
        public void Play(string name, float volume, float pitch = 1f, float pan = 0f)
        {
            AudioClip[] clips;
            if (fx == null || !fx.TryGetValue(name, out clips) || clips.Length == 0) return;
            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip == null) return;
            AudioSource source = sfx[nextSfx];
            nextSfx = (nextSfx + 1) % sfx.Length;   // take turns so sounds don't cut each other off
            source.pitch = pitch;
            source.panStereo = pan;
            source.PlayOneShot(clip, volume * sfxVolume);
        }

        public void PlaySfx(AudioClip clip, float volume, float pitch = 1f)
        {
            if (clip == null) return;
            AudioSource source = sfx[nextSfx];
            nextSfx = (nextSfx + 1) % sfx.Length;
            source.pitch = pitch;
            source.panStereo = 0f;
            source.PlayOneShot(clip, volume * sfxVolume);
        }

        bool Ready(string name, float gap)
        {
            float last;
            if (lastPlayed.TryGetValue(name, out last) && Time.unscaledTime - last < gap) return false;
            lastPlayed[name] = Time.unscaledTime;
            return true;
        }

        /// <summary>Pitch that moves a sound rendered in A into the current zone's key (plus 'semitones').</summary>
        public float KeyPitch(int semitones = 0)
        {
            int zone = 0;
            GameManager game = GameManager.Instance;
            if (VoyageDirector.Instance != null && game != null && game.State != GameState.Menu && game.State != GameState.Intro)
                zone = Mathf.Clamp(VoyageDirector.Instance.ZoneIndex, 0, 5);
            return Mathf.Pow(2f, (KeyShift[zone] + semitones) / 12f);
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
                case SeaCue.SmallSplash: name = "splash_s"; vol = 0.14f; gap = 0.3f; break;
                case SeaCue.MediumSplash: name = "splash_m"; vol = 0.22f; gap = 0.3f; break;
                case SeaCue.BigSplash: name = "splash_b"; vol = 0.32f; gap = 0.3f; break;
                case SeaCue.WhaleSong: name = "whale_song"; vol = 0.3f; gap = 3f; break;
                case SeaCue.BubbleNet: name = "bubble_net"; vol = 0.26f; gap = 1.5f; break;
                case SeaCue.OrcaCall: name = "orca"; vol = 0.12f; gap = 2.5f; break;
                case SeaCue.DolphinCall: name = "dolphin"; vol = 0.08f; gap = 1.8f; break;
                case SeaCue.WaveSweep: name = "wave_sweep"; vol = 0.26f; gap = 1f; break;
                default: name = "breath"; vol = 0.14f; gap = 1.2f; break;
            }
            if (!Ready(name, gap)) return;
            AudioClip[] clips;
            if (!fx.TryGetValue(name, out clips) || clips.Length == 0) return;
            Vector3 listener = BoatController.Instance != null ? BoatController.Instance.transform.position : Vector3.zero;
            Vector3 offset = at - listener; offset.y = 0f;
            float atten = 1f / (1f + offset.magnitude / 18f);
            AudioSource source = sea[nextSea];
            nextSea = (nextSea + 1) % sea.Length;
            source.panStereo = Mathf.Clamp(offset.x / 30f, -0.6f, 0.6f);
            source.pitch = Random.Range(0.94f, 1.05f);
            source.PlayOneShot(clips[Random.Range(0, clips.Length)], vol * intensity * atten * sfxVolume);
        }

        // Menu buttons call this.
        public void PlayClick() { Play("click", 0.32f, Random.Range(0.97f, 1.03f)); }

        public void PlayLevelUp(int level) { Play("level_up", 0.5f, KeyPitch()); }

        /// <summary>The cards fan out; a Legendary or Mythic among them rings a bell.</summary>
        public void PlayCardsOpen(Rarity best, bool special)
        {
            Play("cards_open", 0.4f, KeyPitch());
            if (special) return;
            if (best == Rarity.Mythic) Play("reveal_mythic", 0.55f, KeyPitch());
            else if (best >= Rarity.Legendary) Play("reveal_legendary", 0.5f, KeyPitch());
        }

        public void PlayCardPicked() { Play("card_pick", 0.45f, KeyPitch()); }

        void PlaySting(string key, bool second, string fallback, float volume)
        {
            Track t;
            AudioClip clip = tracks.TryGetValue(key, out t) ? (second ? t.sting2 : t.sting) : null;
            if (clip != null) PlaySfx(clip, volume);
            else if (fallback != null) Play(fallback, volume, KeyPitch());
        }

        // ================================================================== events

        void HandleOrb(Orb orb)
        {
            int combo = ComboSystem.Instance != null ? ComboSystem.Instance.Combo : 0;
            int step = combo < OrbSteps.Length ? OrbSteps[Mathf.Max(0, combo)] : OrbSteps[OrbSteps.Length - 1 - Random.Range(0, 3)];
            Play("orb", 0.22f, KeyPitch(step));   // orbs come about once a second: keep it a soft touch
        }

        void HandleCombo(int combo, float multiplier)
        {
            if (combo > 0 && combo % 10 == 0) Play("combo", 0.24f, KeyPitch());
        }

        void HandleComboEnded(int lost)
        {
            if (lost >= 5) Play("combo_end", 0.22f, KeyPitch());
        }

        void HandleDash() { Play("dash", 0.26f, Random.Range(0.95f, 1.05f)); }

        void HandleHit(Obstacle obstacle)
        {
            bool creature = obstacle != null && obstacle.IsCreature;
            Play(creature ? "hit_creature" : "hit_rock", 0.48f, Random.Range(0.92f, 1.05f));
        }

        void HandleNearMiss(int points) { if (Ready("near_miss", 0.25f)) Play("near_miss", 0.26f, KeyPitch()); }
        void HandleStarburst() { Play("starburst", 0.45f, KeyPitch()); }
        void HandleStarburstEnded() { Play("starburst_end", 0.3f, KeyPitch()); }
        void HandleWhaleWarning() { Play("whale_warning", 0.5f); }
        void HandleWhale() { Play("whale_breach", 0.45f); Play("whale_song", 0.38f, Random.Range(0.92f, 1.02f)); }
        void HandleSplash() { Play("whale_splashdown", 0.55f); }
        void HandleRunStarted() { bossMusicAt = -1f; }

        void HandleGameOver() { Play("game_over", 0.6f, KeyPitch()); }

        void HandleRunRecorded(bool best)
        {
            if (best) StartCoroutine(After(2.4f, () => Play("new_best", 0.6f, KeyPitch())));
        }

        void HandleZone(VoyageDirector.Zone zone, int voyage)
        {
            VoyageDirector v = VoyageDirector.Instance;
            if (v == null || v.Stage == 0) return;
            PlaySting("zone" + Mathf.Clamp(v.ZoneIndex, 0, 5), false, "activity_start", 0.5f);
        }

        void HandleBossStarted(Boss b)
        {
            bossZone = VoyageDirector.Instance != null ? Mathf.Clamp(VoyageDirector.Instance.ZoneIndex, 0, 5) : 0;
            bossMusicAt = Time.unscaledTime + 2.3f;   // the boss piece comes in on the last taiko
            Request("boss" + bossZone);
            PlaySting("boss" + bossZone, false, "event_start", 0.55f);
        }

        void HandleBossCalmed(Boss b) { PlaySting("boss" + bossZone, true, "activity_win", 0.6f); }

        void HandleActivityStarted(Activity a) { Play("activity_start", 0.42f, KeyPitch()); }
        void HandleActivityEnded(Activity a, bool won) { Play(won ? "activity_win" : "activity_fail", won ? 0.5f : 0.38f, KeyPitch()); }
        void HandleSeaEvent(SeaEvent e) { Play("event_start", 0.38f, KeyPitch()); }
        void HandleSetPiece(string title) { Play("setpiece_start", 0.4f, KeyPitch()); }
        void HandleSetPieceFinished(bool clean) { if (clean) Play("activity_win", 0.5f, KeyPitch()); }

        void HandleAbility(string id)
        {
            switch (id)
            {
                case "lantern_flare": Play("flare", 0.45f, KeyPitch()); break;
                case "wisp_orbit": if (Ready("wisp", 0.3f)) Play("wisp", 0.28f, KeyPitch()); break;
                case "moonbeam": Play("moonbeam", 0.5f, KeyPitch()); break;
                case "starcall": Play("starcall", 0.45f, KeyPitch()); break;
                case "glow_trail": Play("glow_trail", 0.22f, KeyPitch()); break;
                case "bubble_shield": Play("bubble_shield", 0.45f, KeyPitch()); break;
                case "firefly_lure": Play("firefly", 0.4f, KeyPitch()); break;
                case "paper_cranes": Play("cranes", 0.42f, KeyPitch()); break;
                case "siren_song": Play("siren", 0.4f, KeyPitch()); break;
                case "undertow": Play("undertow", 0.48f); break;
                case "whale_song": Play("whale_song", 0.45f); Play("undertow", 0.2f); break;
            }
        }

        void HandleLightning(float strength)
        {
            StartCoroutine(After(Random.Range(0.3f, 1.4f), () => Play("thunder", 0.4f + strength * 0.3f, Random.Range(0.85f, 1f))));
        }

        static IEnumerator After(float seconds, System.Action action)
        {
            yield return new WaitForSecondsRealtime(seconds);   // light travels faster than sound
            action();
        }
    }
}
