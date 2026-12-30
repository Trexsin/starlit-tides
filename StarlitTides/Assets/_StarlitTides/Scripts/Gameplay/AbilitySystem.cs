// AbilitySystem: runs the boat's abilities.
//
// Abilities are cards (Cards.cs) with up to 5 ranks. The active ones are the big moments, where when you
// use them matters: they wait for their key (StarlitInput, RunCards.KeyOf). The passive ones work by
// themselves: they are always on, or act when there is something to do. Each has a job no other one has;
// Abilities.cs lists them. Recharges are long on purpose: they are a safety net, not a shield.
//
//   Active    Lantern Flare, Breakwater, Siren Song, Whale Leap, Moon Mirror, Bottled Light, Dark Lantern,
//             Tide Memory
//   Passive   Firefly Lure, Moonbeam, Starcall, Lotus Bloom, Wisp Orbit, Glow Trail, Paper Double,
//             Bubble Shield, Little Mimic
//
// Wisp Orbit and Glow Trail (and Second Wind) stun (Obstacle.Stun): it stops an attack mid-strike, costs
// the hunter one attempt and leaves orbs behind. Lantern Flare pushes (Obstacle.Shove), Siren Song charms
// (Obstacle.Charm) and Paper Double draws an attack off (AttackDirector.Decoy).
// Dark Lantern makes every attack aim at where the boat last was (AttackDirector.LoseSight). Little Mimic is
// told of each active card used (Saw) and casts it again through Ability.Repeat.
//
// The light itself is drawn with StarlitTides/AbilityGlow (Resources), on
// spheres and an open cylinder generated here; the flashes, shockwaves,
// sparks and motes around it come from AbilityFx. The cards you hold also tint
// the boat's own lantern (its light and the glow through the paper) toward
// their colours, so a build shows on the boat.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlitTides
{
    public class AbilitySystem : MonoBehaviour
    {
        public static AbilitySystem Instance { get; private set; }
        /// <summary>An ability went off (its card id).</summary>
        public static event System.Action<string> OnAbilityFired;
        /// <summary>A held ability finished recharging (its card id).</summary>
        public static event System.Action<string> OnAbilityReady;
        /// <summary>An active ability's key was pressed before it had recharged (its card id).</summary>
        public static event System.Action<string> OnAbilityDenied;
        readonly Dictionary<Ability, float> lastReady = new Dictionary<Ability, float>();

        readonly List<Ability> abilities = new List<Ability>();
        readonly Dictionary<string, Ability> byId = new Dictionary<string, Ability>();
        readonly List<Material> materials = new List<Material>();
        readonly Dictionary<Ability, float> lastSeenFire = new Dictionary<Ability, float>();
        bool secondWindUsed;
        Shader glowShader;
        Mesh sphere, column;
        LightMeter tinted;
        Color baseGlow, baseLight;

        void Awake()
        {
            Instance = this;
            glowShader = Resources.Load<Shader>("StarlitAbilityGlow");
            if (glowShader == null) Debug.LogWarning("[Abilities] StarlitAbilityGlow shader not found in Resources.");
            sphere = MakeSphere(20, 14);
            column = MakeColumn(28);
            AbilityFx.Ensure();
            // (blocking order: a rock Breakwater smashes, an attack the mirror turns or a hit an ally takes doesn't cost the bubble)
            Add(new DragonWakes(this));
            Add(new WaveRide(this));
            Add(new BulletTime(this));
            Add(new IceRoad(this));
            Add(new KrakensDebt(this));
            Add(ashes = new FromTheAshes(this));
            Add(new Breakwater(this));
            Add(new MoonMirror(this));
            Add(new SirenSong(this));
            Add(new BubbleShield(this));
            Add(new LanternFlare(this));
            Add(new WhaleLeap(this));
            Add(new WispOrbit(this));
            Add(new GlowTrail(this));
            Add(new PaperDouble(this));
            Add(new Moonbeam(this));
            Add(new LotusBloom(this));
            Add(new FireflyLure(this));
            Add(new Starcall(this));
            Add(bottled = new BottledLight(this));
            Add(new DarkLantern(this));
            Add(new TideMemory(this));
            Add(mimic = new LittleMimic(this));
        }

        FromTheAshes ashes;
        LittleMimic mimic;
        BottledLight bottled;
        /// <summary>An orb brought 'light' more than the lantern can hold (Bottled Light keeps some of it).</summary>
        public void Spill(float light) { if (bottled != null && bottled.Rank > 0) bottled.Spill(light); }

        void Add(Ability a) { abilities.Add(a); byId[a.Id] = a; }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (hurtMeter != null) hurtMeter.OnDamaged -= HandleHurt;
            if (BoatController.BlockHit == TryBlock) BoatController.BlockHit = null;
            foreach (Material m in materials) if (m != null) Destroy(m);
            if (sphere != null) Destroy(sphere);
            if (column != null) Destroy(column);
        }

        void OnEnable()
        {
            RunCards.OnChanged += Sync;
            GameManager.OnRunStarted += HandleRunStarted;
            GameManager.OnRunStarted += ResetSecondWind;
            VoyageDirector.OnZoneStarted += HandleZone;
            BoatController.OnDash += HandleDash;
            BoatController.BlockHit = TryBlock;
            LightMeter.Relight = Relight;
        }

        void OnDisable()
        {
            RunCards.OnChanged -= Sync;
            GameManager.OnRunStarted -= HandleRunStarted;
            GameManager.OnRunStarted -= ResetSecondWind;
            VoyageDirector.OnZoneStarted -= HandleZone;
            BoatController.OnDash -= HandleDash;
            if (LightMeter.Relight == Relight) LightMeter.Relight = null;
            if (BoatController.BlockHit == TryBlock) BoatController.BlockHit = null;
        }

        void HandleRunStarted()
        {
            foreach (Ability a in abilities) if (!a.FromCard) a.SetRank(0);   // the skin's own ability starts a voyage ready
            Sync();
        }

        void Sync()
        {
            foreach (Ability a in abilities)
            {
                a.SetRank(a.HeldRank);
                Card evolution = Cards.EvolutionOf(a.Id);
                a.Evolved = a.Rank > 0 && evolution != null && RunCards.Rank(evolution) > 0;
            }
            UpdateBoatTint();
        }

        void Update()
        {
            GameManager game = GameManager.Instance;
            bool live = game != null && (game.State == GameState.Playing || game.State == GameState.LevelUp || game.State == GameState.Paused);
            bool playing = game != null && game.State == GameState.Playing;
            BoatController boat = BoatController.Instance;
            LightMeter meter = game != null ? game.lightMeter : null;
            if (meter != hurtMeter)
            {
                if (hurtMeter != null) hurtMeter.OnDamaged -= HandleHurt;
                hurtMeter = meter;
                if (meter != null) meter.OnDamaged += HandleHurt;
            }
            if (playing && meter != null) SkinForms.Watch(Time.deltaTime, meter);
            if (playing && boat != null) ReadKeys();
            foreach (Ability a in abilities)
            {
                if (a.Rank <= 0 || !live || boat == null) { a.Hide(); continue; }
                a.Tick(Time.deltaTime, playing, boat);

                // Echo Lantern: a fresh firing may recharge at once.
                float seen;
                if (!lastSeenFire.TryGetValue(a, out seen)) seen = a.LastFired;
                if (a.LastFired > seen && OnAbilityFired != null) OnAbilityFired(a.Id);
                if (a.LastFired > seen && mimic.Rank > 0 && a.FromCard && a.Key >= 0) mimic.Saw(a);
                if (a.LastFired > seen && a.Echoes && RunModifiers.EchoChance > 0f && Random.value < RunModifiers.EchoChance)
                {
                    a.Echo();
                    Vector3 p = boat.transform.position;
                    AbilityFx.Shockwave(p, 3f, new Color(2.4f, 1.8f, 1f), 0.4f);
                    AbilityFx.Motes(p, 8, new Color(1.6f, 1.2f, 0.6f), 1.2f, 1.4f, 0.3f);
                }
                lastSeenFire[a] = a.LastFired;

                // Recharged: tell the audio (only while sailing, and only for a real wait, not a flicker).
                float ready = a.Ready01, before;
                if (!lastReady.TryGetValue(a, out before)) before = ready;
                if (playing && ready >= 0.999f && before < 0.95f && Time.time - a.LastFired > 2f && OnAbilityReady != null) OnAbilityReady(a.Id);
                lastReady[a] = ready;
            }
        }

        void ReadKeys()
        {
            StarlitInput input = StarlitInput.Instance;
            if (input == null) return;
            foreach (Ability a in abilities)
            {
                if (a.Rank <= 0 || !input.AbilityPressed(a.Key)) continue;
                if (!a.Press() && OnAbilityDenied != null) OnAbilityDenied(a.Id);
            }
        }

        LightMeter hurtMeter;
        void HandleHurt(float amount)
        {
            BoatController boat = BoatController.Instance;
            GameManager game = GameManager.Instance;
            if (boat == null || game == null || !game.IsPlaying) return;
            foreach (Ability a in abilities) if (a.Rank > 0) a.OnHurt(amount, boat);
        }

        /// <summary>Starcall: every other ability held gets 'share' of its recharge back.</summary>
        public void FeedOthers(Ability giver, float share)
        {
            foreach (Ability a in abilities) if (a != giver && a.Rank > 0 && a.FromCard) a.Refund(share);
        }

        /// <summary>True once any ability card is held.</summary>
        public bool HasAny { get { foreach (Ability a in abilities) if (a.Rank > 0 && a.FromCard) return true; return false; } }

        /// <summary>True while another ability is recharging, so a blue star has something to feed.</summary>
        public bool AnyRecharging(Ability giver)
        {
            foreach (Ability a in abilities) if (a != giver && a.Rank > 0 && a.Recharges && a.Ready01 < 0.9f) return true;
            return false;
        }

        void ResetSecondWind() { secondWindUsed = false; }
        void HandleZone(VoyageDirector.Zone zone, int voyage) { secondWindUsed = false; }

        // The light has run out: Second Wind if it is held and unspent, else the phoenix's own fire.
        float Relight()
        {
            float relit = SecondWind();
            if (relit > 0f) return relit;
            GameManager game = GameManager.Instance;
            return game != null && game.IsPlaying && ashes.Catch(game.lightMeter) ? 0.01f : 0f;
        }

        // Second Wind: once per zone the lantern relights instead of going out.
        float SecondWind()
        {
            GameManager game = GameManager.Instance;
            if (!RunModifiers.SecondWind || secondWindUsed || game == null || !game.IsPlaying) return 0f;
            secondWindUsed = true;
            BoatController boat = BoatController.Instance;
            if (boat != null)
            {
                boat.GrantInvulnerability(2f);
                Vector3 p = boat.transform.position;
                Color warm = new Color(2.8f, 2f, 1.1f);
                AbilityFx.Flare(p + Vector3.up, 9f, warm, 0.5f);
                AbilityFx.Shockwave(p, 10f, warm * 0.6f, 0.8f);
                AbilityFx.Pillar(p, 20f, 2f, warm * 0.8f, 0.8f);
                AbilitySystem.StunAround(p, 8f, 2f);
            }
            if (HitFeedback.Instance != null) HitFeedback.Instance.Flash(0.35f, 0.5f);
            if (HudView.Instance != null) HudView.Instance.Popup("Second wind");
            return 0.3f;
        }

        void HandleDash()
        {
            GameManager game = GameManager.Instance;
            BoatController boat = BoatController.Instance;
            if (game == null || !game.IsPlaying || boat == null) return;
            foreach (Ability a in abilities) if (a.Rank > 0) a.OnDash(boat);
        }

        bool TryBlock(Obstacle obstacle)
        {
            foreach (Ability a in abilities) if (a.Rank > 0 && a.TryBlock(obstacle)) return true;
            return SeaPrizes.TryBlock(obstacle);   // a ward won from a sea event, last: it is used up for good
        }

        // The boat's lantern takes on the colours of the cards held (weighted by rank).
        void UpdateBoatTint()
        {
            GameManager game = GameManager.Instance;
            LightMeter meter = game != null ? game.lightMeter : null;
            if (meter == null) return;
            if (tinted != meter)
            {
                tinted = meter;
                baseGlow = meter.glowColor;
                baseLight = meter.boatLight != null ? meter.boatLight.color : Color.white;
            }
            Color sum = Color.black;
            float weight = 0f;
            foreach (KeyValuePair<Card, int> held in RunCards.Held)
            {
                float w = held.Key.kind == CardKind.Evolution ? 3f : held.Value;
                sum += held.Key.color * w;
                weight += w;
            }
            if (weight <= 0f)
            {
                meter.glowColor = baseGlow;
                if (meter.boatLight != null) meter.boatLight.color = baseLight;
                return;
            }
            Color tint = sum / weight;
            float amount = Mathf.Clamp01(weight / 12f) * 0.45f;   // a few cards: a hint; a full build: clearly coloured
            float glowLevel = Mathf.Max(baseGlow.r, Mathf.Max(baseGlow.g, baseGlow.b));
            meter.glowColor = Color.Lerp(baseGlow, tint * glowLevel, amount);
            if (meter.boatLight != null) meter.boatLight.color = Color.Lerp(baseLight, tint, amount);
        }

        // ------------------------------------------------------------------ for the HUD

        public float Cooldown01(string id) { Ability a; return byId.TryGetValue(id, out a) ? a.Ready01 : 1f; }
        public float SinceFired(string id) { Ability a; return byId.TryGetValue(id, out a) ? Time.time - a.LastFired : 99f; }

        public float SinceDenied(string id) { Ability a; return byId.TryGetValue(id, out a) ? Time.time - a.LastDenied : 99f; }
        public bool Usable(string id) { Ability a; return byId.TryGetValue(id, out a) && a.Usable; }
        /// <summary>This is a good moment to cast this active ability.</summary>
        public bool WouldCatch(string id)
        {
            Ability a;
            BoatController boat = BoatController.Instance;
            return boat != null && byId.TryGetValue(id, out a) && a.WouldCatch(boat.transform.position);
        }

        // ------------------------------------------------------------------ helpers for abilities

        /// <summary>Stuns every stunnable creature whose edge is within 'radius' of 'centre' (on the water).
        /// 'already' (optional) skips creatures this effect has hit before. Returns how many were stunned.</summary>
        public static int StunAround(Vector3 centre, float radius, float seconds, HashSet<Obstacle> already = null)
        {
            // Reuse one list (Wisp Orbit calls this for every wisp, every frame);
            // a stun that sets off another StunAround gets a list of its own.
            bool owned = !stunListBusy;
            List<Obstacle> hits = owned ? stunList : new List<Obstacle>();
            if (owned) { hits.Clear(); stunListBusy = true; }
            try { return StunAll(hits, centre, radius, seconds, already); }
            finally { if (owned) { hits.Clear(); stunListBusy = false; } }
        }

        public static readonly int FadeId = Shader.PropertyToID("_Fade");
        static readonly List<Obstacle> stunList = new List<Obstacle>();
        static bool stunListBusy;

        static int StunAll(List<Obstacle> hits, Vector3 centre, float radius, float seconds, HashSet<Obstacle> already)
        {
            int count = 0;
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || !o.Stunnable) continue;
                if (already != null && already.Contains(o)) continue;
                Vector3 d = o.transform.position - centre; d.y = 0f;
                if (d.magnitude - o.radius * 0.6f <= radius) hits.Add(o);
            }
            foreach (Obstacle o in hits)   // (stunning can change the active list)
            {
                o.Stun(seconds, centre);
                AbilityFx.StunBurst(o.transform.position);
                if (already != null) already.Add(o);
                count++;
            }
            return count;
        }

        /// <summary>How many hostile creatures light could stun within 'radius' of 'centre', and how many
        /// of them are winding up or striking.</summary>
        public static int CountHostile(Vector3 centre, float radius, out int attacking)
        {
            int count = 0;
            attacking = 0;
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || !o.Stunnable || !o.IsHostile) continue;
                Vector3 d = o.transform.position - centre; d.y = 0f;
                if (d.magnitude - o.radius * 0.6f > radius) continue;
                count++;
                if (o.IsThreatening) attacking++;
            }
            return count;
        }

        public Material Glow(Color color, float core, float rim, float edge, float beam = 0f, float shimmer = 0.3f)
        {
            Material m = new Material(glowShader != null ? glowShader : Shader.Find("Hidden/InternalErrorShader"));
            m.SetColor("_Color", color);
            m.SetFloat("_Core", core);
            m.SetFloat("_Rim", rim);
            m.SetFloat("_Edge", edge);
            m.SetFloat("_Beam", beam);
            m.SetFloat("_Shimmer", shimmer);
            materials.Add(m);
            return m;
        }

        public GameObject Shape(string name, Material material, bool isColumn = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = isColumn ? column : sphere;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.SetActive(false);
            return go;
        }

        public Light PointLight(GameObject parent, Color color, float range, float intensity)
        {
            Light l = parent.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        public static float WaterHeight(Vector3 p)
        {
            return OceanController.Instance != null ? OceanController.Instance.GetWaterHeight(p) : 0f;
        }

        public static void Ripple(Vector3 p, float radius, float strength, float life)
        {
            OceanController ocean = OceanController.Instance;
            if (ocean != null) ocean.AddRipple(new Vector3(p.x, ocean.GetWaterHeight(p), p.z), radius, strength, life);
        }

        // A UV sphere of radius 0.5 (like Unity's primitive).
        static Mesh MakeSphere(int segments, int rings)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float theta = v * Mathf.PI;
                for (int s = 0; s <= segments; s++)
                {
                    float u = s / (float)segments;
                    float phi = u * Mathf.PI * 2f;
                    Vector3 n = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                    verts.Add(n * 0.5f); normals.Add(n); uvs.Add(new Vector2(u, 1f - v));
                }
            }
            int row = segments + 1;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segments; s++)
                {
                    int a = r * row + s, b = a + row;
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                }
            Mesh m = new Mesh { name = "Ability Sphere" };
            m.SetVertices(verts); m.SetNormals(normals); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        // An open cylinder, radius 1, from y = 0 (V = 0) to y = 1 (V = 1): the moonbeam.
        static Mesh MakeColumn(int segments)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int s = 0; s <= segments; s++)
            {
                float u = s / (float)segments;
                float phi = u * Mathf.PI * 2f;
                Vector3 n = new Vector3(Mathf.Cos(phi), 0f, Mathf.Sin(phi));
                verts.Add(n); normals.Add(n); uvs.Add(new Vector2(u, 0f));
                verts.Add(n + Vector3.up); normals.Add(n); uvs.Add(new Vector2(u, 1f));
            }
            for (int s = 0; s < segments; s++)
            {
                int a = s * 2;
                tris.Add(a); tris.Add(a + 1); tris.Add(a + 2);
                tris.Add(a + 1); tris.Add(a + 3); tris.Add(a + 2);
            }
            Mesh m = new Mesh { name = "Ability Column" };
            m.SetVertices(verts); m.SetNormals(normals); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 2f));
            return m;
        }
    }
}
