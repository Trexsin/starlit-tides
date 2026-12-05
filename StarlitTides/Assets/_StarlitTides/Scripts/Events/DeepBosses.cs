// The puppet bosses (see BossDirector): one big creature (PuppetBoss) that
// cruises ahead of the boat between its attacks, and for the whales a pair of
// calves. Every attack is marked on the water first (BossMoves.Mark): an
// outline of the exact danger plus a second ring that closes in on it as the
// moment comes, and the outline turns white when it stops following you. The
// mark stays on the water until the hit lands, even while the creature is in
// the air. After an attack that ends at the boat the creature sounds (dives),
// and comes back far ahead, so nothing ever surfaces from behind the boat.
//
//   MantaMatriarch  Sunset Channel. A huge manta. Her shadow and ring follow
//                   your course, then hold: she leaps from ahead of the ring
//                   and belly-flops on it. Two daughters join in, then she
//                   glides close alongside (stun her) and breaches twice, fast.
//   Frostfin        Orca Strait. An old orca matriarch. Her pod circles and
//                   takes turns to charge, then she charges herself down a line
//                   of lights (it follows your course, then locks white). Then
//                   she spyhops beside you (stun her) and tail-slaps: her tail
//                   rises over a ring and comes down on it.
//   StormSinger     Storm Reach. A humpback and her two calves. The calves
//                   surface across the lane, showing their backs (steer round
//                   them, or through the gap between two). She breaches high
//                   out of the storm and comes down on her mark, a bolt
//                   following where you'd dodge; she rests at the surface
//                   (stun her), then one great net closes round you and she
//                   lunges up through it.
//   StarWhale       Aurora Deep, the finale. A vast whale and her pod. She sings
//                   rows of stars down across the lane (find the gap), her pod
//                   surfaces around you (backs across the lane, a calf in the
//                   air, her own 24 m back), then she breaches on you twice,
//                   glides close (stun her) and breaches once more, faster.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static class BossMoves
    {
        public static readonly Color Gold = new Color(2.4f, 1.9f, 0.6f);
        public static readonly Color Spout = new Color(1.4f, 1.7f, 2f);
        static readonly int GlowId = Shader.PropertyToID("_GlowColor"), RimId = Shader.PropertyToID("_RimColor");

        public static Vector3 Flat(Vector3 p) { return new Vector3(p.x, 0f, p.z); }
        static float ClampX(float x) { return Mathf.Clamp(x, -BossKit.Lane, BossKit.Lane); }
        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        static float Sign() { return GameRandom.Encounter.Value < 0.5f ? -1f : 1f; }

        // ------------------------------------------------------------------ marks on the water

        /// <summary>The exact danger, outlined on the water (an ellipse: rx across the lane, rz along it). It drifts in
        /// with the tide and reaches the boat's row when 'total' seconds are up; a second ring closes in on it as that
        /// moment comes. Lock() stops it following you (it turns white).</summary>
        public class Mark
        {
            public Vector3 at;
            public readonly float rx, rz;
            public bool Locked { get; private set; }

            readonly EventProps props;
            readonly List<EventProps.Prop> edge = new List<EventProps.Prop>(), closer = new List<EventProps.Prop>();
            readonly EventProps.Prop core;
            readonly Color color;
            readonly float born, total;
            float spin;
            bool open = true;

            public float Progress { get { return Mathf.Clamp01((Time.time - born) / total); } }
            public float Left { get { return Mathf.Max(0f, total - (Time.time - born)); } }

            public Mark(BossDirector d, float x, float rx, float rz, Color color, float total)
            {
                props = d.Props;
                this.rx = rx; this.rz = rz; this.color = color;
                this.total = Mathf.Max(0.3f, total);
                born = Time.time;
                at = new Vector3(ClampX(x), 0f, SeaEventDirector.BoatZ + BossKit.Tide * this.total);
                float perimeter = Mathf.PI * 2f * Mathf.Sqrt((rx * rx + rz * rz) * 0.5f);
                int n = Mathf.Clamp(Mathf.RoundToInt(perimeter / 1.5f), 14, 40);
                for (int i = 0; i < n; i++) Add(edge, props.Glow(at, color, 0.5f, 0f, Vector3.zero, 1.6f, 0.4f, PropShape.Shard));
                Color dim = new Color(color.r * 0.6f, color.g * 0.6f, color.b * 0.6f, 1f);
                for (int i = 0; i < 16; i++) Add(closer, props.Glow(at, dim, 0.32f, 0f, Vector3.zero, 1.4f, 0.4f, PropShape.Shard));
                core = props.Glow(at, color, 0.6f, 0f, Vector3.zero, 1.2f, 0.6f, PropShape.Chevron);
                if (core != null) core.withTide = false;
                Place();
            }

            static void Add(List<EventProps.Prop> list, EventProps.Prop p)
            {
                if (p == null) return;
                p.withTide = false;
                list.Add(p);
            }

            /// <summary>Drifts in with the tide (call once a frame).</summary>
            public void Step()
            {
                if (!open) return;
                at.z -= BossKit.Tide * Time.deltaTime;
                spin += Time.deltaTime * 0.9f;
                Place();
                BossDirector.Warn(at, Progress, Left, rx + 0.4f);
            }

            /// <summary>Slides toward where the boat will be in 'seconds' (until locked).</summary>
            public void Follow(float seconds, AttackDirector.AimMode mode)
            {
                if (!Locked) at.x = Mathf.MoveTowards(at.x, ClampX(SeaEventDirector.AimX(seconds, mode)), 9f * Time.deltaTime);
            }

            public void Lock()
            {
                if (Locked) return;
                Locked = true;
                Color hot = Color.Lerp(color, new Color(3.2f, 3.2f, 3.2f), 0.4f);
                foreach (var p in edge) props.Recolor(p, hot, 1.8f, 0.4f);
            }

            void Place()
            {
                for (int k = 0; k < edge.Count; k++)
                {
                    float a = k / (float)edge.Count * Mathf.PI * 2f;
                    if (edge[k].Alive) edge[k].t.position = at + new Vector3(Mathf.Cos(a) * rx, 0.15f, Mathf.Sin(a) * rz);
                }
                float margin = (1f - Progress) * 7f;
                for (int k = 0; k < closer.Count; k++)
                {
                    float a = k / (float)closer.Count * Mathf.PI * 2f + spin;
                    if (closer[k].Alive) closer[k].t.position = at + new Vector3(Mathf.Cos(a) * (rx + margin), 0.12f, Mathf.Sin(a) * (rz + margin));
                }
                if (core != null && core.Alive)
                {
                    core.t.position = at + Vector3.up * 0.25f;
                    core.size = 0.3f + Progress * 1.1f;
                }
            }

            public bool Hits(Vector3 p, float pad = 0.8f)
            {
                float dx = (p.x - at.x) / (rx + pad), dz = (p.z - at.z) / (rz + pad);
                return dx * dx + dz * dz <= 1f;
            }

            public void Close()
            {
                open = false;
                foreach (var p in edge) props.Kill(p);
                foreach (var p in closer) props.Kill(p);
                props.Kill(core);
            }
        }

        // ------------------------------------------------------------------ puppets

        /// <summary>A puppet creature and its pose (yaw/pitch/roll in degrees, depth of its centre below the water).</summary>
        public class Rig
        {
            public GameObject go;
            public Boss owner;
            public float length = 8f;
            public Vector3 pos;
            public float yaw, pitch, roll, depth = -3f;
            public int token;   // the move that owns it now (a newer move stops an older one's tail end)

            public bool Alive { get { return go != null; } }
            public Vector3 Forward { get { return Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; } }
            public bool Live(BossDirector d) { return go != null && d.Current == owner && d.Calm < 1f; }

            public static Rig Make(BossDirector d, Boss owner, GameObject prefab, float scale, string name, Color glow, bool shown)
            {
                var r = new Rig { owner = owner };
                if (prefab == null) return r;
                r.go = d.Puppet(prefab, scale, name);
                if (r.go == null) return r;
                SeaCreature c = prefab.GetComponent<SeaCreature>();
                r.length = (c != null ? c.bodyLength : 6f) * scale;
                Tint(r.go, glow, scale);
                if (!shown) r.go.SetActive(false);
                return r;
            }

            public void Show(bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }

            public void Apply()
            {
                if (go == null) return;
                Vector3 p = Flat(pos); p.y = BossDirector.Water(p) + depth;
                BossKit.Pose(go, p, yaw, pitch, roll);
            }

            /// <summary>Poses it directly ('world.y' is the height above the water).</summary>
            public void Set(Vector3 world, Quaternion rotation)
            {
                pos = Flat(world); depth = world.y;
                if (go != null) go.transform.SetPositionAndRotation(new Vector3(world.x, BossDirector.Water(world) + world.y, world.z), rotation);
            }
        }

        /// <summary>Gives a puppet its own glow (so each boss reads as itself, not as a big copy of a creature) and a light to match.</summary>
        public static void Tint(GameObject go, Color glow, float scale)
        {
            if (go == null || glow.maxColorComponent <= 0f) return;
            var block = new MaterialPropertyBlock();
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material m = r.sharedMaterial;
                if (m == null || !m.HasProperty(GlowId)) continue;
                r.GetPropertyBlock(block);
                block.SetColor(GlowId, glow);
                if (m.HasProperty(RimId)) block.SetColor(RimId, glow * 0.7f);
                r.SetPropertyBlock(block);
            }
            float max = glow.maxColorComponent;
            foreach (Light l in go.GetComponentsInChildren<Light>(true))
            {
                l.color = new Color(glow.r / max, glow.g / max, glow.b / max);
                l.range *= Mathf.Sqrt(Mathf.Max(1f, scale));
                l.intensity *= 1.3f;
            }
        }

        // ------------------------------------------------------------------ feedback

        public static void Splash(Vector3 at)
        {
            VfxLibrary v = VfxLibrary.Instance;
            if (v != null && v.splash != null) v.Play(v.splash, new Vector3(at.x, BossDirector.Water(at), at.z));
        }

        public static void Rumble(float force) { if (HitFeedback.Instance != null) HitFeedback.Instance.Rumble(force); }

        /// <summary>The wave off a big landing shoves a boat that was close (a dash cuts through it).</summary>
        public static void Wash(Vector3 from, float reach, float push)
        {
            BoatController boat = BoatController.Instance;
            if (boat == null || boat.IsDashing) return;
            float dx = SeaEventDirector.BoatX - from.x;
            if (Mathf.Abs(dx) > reach || Mathf.Abs(SeaEventDirector.BoatZ - from.z) > 12f) return;
            boat.Push(new Vector3(Mathf.Sign(dx) * push * (1f - Mathf.Abs(dx) / reach), 0f, 0f));
        }

        static void Strike(BossDirector d, Rig r, Mark m, float damage, float pad)
        {
            if (!r.Live(d)) return;
            if (m.Hits(BossKit.Boat, pad)) d.StrikeAt(BossKit.Boat, 1f, damage);
            else
            {
                BossKit.Orb(m.at + new Vector3(-m.rx - 1.5f, 0f, 3f));
                BossKit.Orb(m.at + new Vector3(m.rx + 1.5f, 0f, 5f));
            }
        }

        // ------------------------------------------------------------------ whale moves

        /// <summary>How long a whale of this length (and gravity) is in the air before it slams down.</summary>
        public static float FlightTime(float length, float gravity)
        {
            return BreachMotion.Create(length, 0.72f, 78f, 0f, 9.81f * gravity).SlamTime;
        }

        /// <summary>A whale breaches high and comes down on a mark. The mark (whale-shaped, along the lane) follows your
        /// course for most of 'warn' while the water boils over her, locks as she leaves the water, and stays until she
        /// lands on it: the whole flight is your time to get out. Higher gravity: a quicker fall.</summary>
        public static IEnumerator SkyBreach(BossDirector d, Rig r, Color color, float damage, float warn, float gravity, AttackDirector.AimMode mode)
        {
            if (!r.Alive) yield break;
            int token = ++r.token;
            float L = r.length;
            BreachMotion motion = BreachMotion.Create(L, 0.72f, 78f, Sign() * GameRandom.Encounter.Range(100f, 160f), 9.81f * gravity);
            float flight = motion.SlamTime;
            float yaw = GameRandom.Encounter.Range(-25f, 25f);
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            motion.Evaluate(flight, out Vector3 slamOffset, out _, out _);
            Vector3 back = fwd * slamOffset.z;   // the breach starts this far behind the spot she lands on
            var m = new Mark(d, SeaEventDirector.AimX(warn + flight, mode), L * 0.2f + 1.3f, L * 0.42f, color, warn + flight);
            if (!r.go.activeSelf) { r.pos = m.at - back; r.depth = -L * 0.6f; r.yaw = yaw; r.pitch = 0f; r.roll = 0f; r.Apply(); }
            r.Show(true);
            float start = Time.time, nextRipple = 0f;
            while (Time.time - start < warn)
            {
                if (!r.Live(d) || r.token != token) { m.Close(); yield break; }
                float dt = Time.deltaTime, t = (Time.time - start) / warn;
                if (t < 0.85f) m.Follow(m.Left, mode); else m.Lock();
                m.Step();
                Vector3 origin = m.at - back;
                r.pos = Vector3.MoveTowards(Flat(r.pos), origin, (BossKit.Tide + 30f) * dt);
                r.yaw = Mathf.LerpAngle(r.yaw, yaw, 1f - Mathf.Exp(-4f * dt));
                float rise = Smooth((t - 0.55f) / 0.45f);
                r.depth = Mathf.MoveTowards(r.depth, Mathf.Lerp(-L * 0.5f, motion.startY, rise), L * 0.6f * dt);
                r.pitch = Mathf.Lerp(0f, motion.exitPitch, rise);
                r.roll = Mathf.MoveTowards(r.roll, 0f, 120f * dt);
                r.Apply();
                if (t > 0.4f && Time.time >= nextRipple)
                {
                    // The water boils over her as she comes up.
                    nextRipple = Time.time + 0.12f;
                    Vector3 p = m.at + new Vector3(GameRandom.Encounter.Range(-m.rx, m.rx) * 0.6f, 0f, GameRandom.Encounter.Range(-m.rz, m.rz) * 0.6f);
                    SeaEventDirector.Ripple(p, 3f, 1.2f + 2f * t, 0.45f);
                }
                yield return null;
            }
            m.Lock();
            Splash(m.at - back);
            SeaEventDirector.Ripple(m.at - back, L * 0.4f, 2.5f, 0.8f);
            BossKit.Cue(AudioManager.SeaCue.MediumSplash, m.at - back, 1f);
            BossKit.Cue(AudioManager.SeaCue.WhaleSong, m.at, 0.7f);
            Vector3 centre = m.at;
            float s = 0f;
            bool slammed = false;
            while (s < motion.Duration)
            {
                if (!r.Alive || r.token != token) { m.Close(); yield break; }
                s += Time.deltaTime;
                if (!slammed) { m.Step(); centre = m.at; }
                else centre.z -= BossKit.Tide * Time.deltaTime;
                motion.Pose(s, centre - back, yaw, out Vector3 p, out Quaternion q);
                r.Set(p, q);
                if (!slammed && s >= flight)
                {
                    slammed = true;
                    for (int k = -1; k <= 1; k++) Splash(centre + fwd * (L * 0.3f * k));
                    SeaEventDirector.Burst(centre);
                    SeaEventDirector.Ripple(centre, L * 0.9f, 4f, 1.8f);
                    BossKit.Cue(AudioManager.SeaCue.BigSplash, centre, 1.2f);
                    Rumble(0.4f + L * 0.02f);
                    Strike(d, r, m, damage, 0.8f);
                    if (r.Live(d)) Wash(centre, m.rx + 7f, 6f);
                    m.Close();
                }
                yield return null;
            }
            r.yaw = yaw; r.pitch = 0f; r.roll = motion.roll;
        }

        /// <summary>Seconds a whale of this length takes to roll its back over at the surface.</summary>
        public static float RollTime(float length) { return 1.4f + length * 0.05f; }

        /// <summary>A whale crossing the lane surfaces to breathe: a row of lights marks where her back will rise
        /// (x is its middle, 'dir' the way she swims), she blows as her head breaks the surface, her back rolls over
        /// as the row reaches you, then her flukes lift and she dives. Steer round her. 'inline': wait for the dive
        /// (otherwise the move returns as her back goes under).</summary>
        public static IEnumerator BackRoll(BossDirector d, Rig r, Color color, float damage, float x, float warn, float dir, bool inline)
        {
            if (!r.Alive) yield break;
            int token = ++r.token;
            float L = r.length, T = RollTime(L);
            float yaw = dir >= 0f ? 90f : -90f;
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var m = new Mark(d, x, L * 0.5f + 0.6f, 2.2f, color, warn + T * 0.5f);
            r.yaw = yaw; r.pitch = 0f; r.roll = 0f;
            r.pos = m.at - fwd * (L * 0.35f); r.depth = -L * 0.35f;
            r.Apply();
            r.Show(true);
            float start = Time.time, nextRipple = 0f;
            while (Time.time - start < warn)
            {
                if (!r.Live(d) || r.token != token) { m.Close(); yield break; }
                float t = (Time.time - start) / warn;
                if (t > 0.6f) m.Lock();
                m.Step();
                r.pos = m.at - fwd * (L * Mathf.Lerp(0.35f, 0.25f, t));
                r.depth = Mathf.Lerp(-L * 0.35f, -L * 0.24f, t);
                r.pitch = Mathf.Lerp(0f, 20f, t);
                r.Apply();
                if (t > 0.3f && Time.time >= nextRipple)
                {
                    // Bubbles along the line where she'll come up.
                    nextRipple = Time.time + 0.16f;
                    SeaEventDirector.Ripple(m.at + fwd * GameRandom.Encounter.Range(-L * 0.5f, L * 0.5f), 2.5f, 1f + 1.5f * t, 0.45f);
                }
                yield return null;
            }
            m.Lock();
            Vector3 head = m.at + fwd * (L * 0.22f);
            d.Props.Column(head, Spout, 0.4f + L * 0.012f, 4f + L * 0.12f, 1.1f);
            Splash(head);
            BossKit.Cue(AudioManager.SeaCue.Breath, head, 1f);
            Vector3 centre = m.at;
            bool crossed = false;
            float s = 0f;
            while (s < T)
            {
                if (!r.Alive || r.token != token) { m.Close(); yield break; }
                float dt = Time.deltaTime, u;
                s += dt; u = Mathf.Clamp01(s / T);
                if (!crossed) { m.Step(); centre = m.at; }
                else centre.z -= BossKit.Tide * dt;
                // Head up, over the top like the rim of a turning wheel, head down: the hump shows last.
                r.pos = centre + fwd * (L * 0.5f * (u - 0.5f));
                r.depth = -L * 0.24f + L * 0.2f * Mathf.Sin(u * Mathf.PI);
                r.pitch = Mathf.Lerp(20f, -24f, u);
                r.roll = Mathf.Sin(u * Mathf.PI) * 6f * dir;
                r.Apply();
                if (!crossed && u >= 0.5f)
                {
                    crossed = true;
                    SeaEventDirector.Ripple(centre, L * 0.6f, 2f, 1f);
                    Strike(d, r, m, damage, 0.6f);
                    m.Close();
                }
                yield return null;
            }
            if (inline) yield return Flukes(r, centre, fwd, token);
            else d.StartCoroutine(Flukes(r, centre, fwd, token));
        }

        // Flukes up, and down she goes; then she's out of sight.
        static IEnumerator Flukes(Rig r, Vector3 centre, Vector3 fwd, int token)
        {
            float L = r.length, f = 0f;
            bool splashed = false;
            while (f < 1.3f)
            {
                if (!r.Alive || r.token != token) yield break;
                float dt = Time.deltaTime, v;
                f += dt; v = Mathf.Clamp01(f / 1.3f);
                centre.z -= BossKit.Tide * dt;
                r.pos = centre + fwd * (L * (0.25f + 0.2f * v));
                r.pitch = Mathf.Lerp(-24f, -75f, Smooth(v));
                r.depth = -L * 0.24f - L * 0.25f * v * v;
                r.Apply();
                if (!splashed && v > 0.9f) { splashed = true; Splash(r.pos - fwd * (L * 0.15f)); }
                yield return null;
            }
            if (r.token == token) r.Show(false);
        }

        /// <summary>Two whales surface side by side, backs across the lane with a gap between them (golden posts):
        /// thread it, or go round the outside.</summary>
        public static IEnumerator BackPair(BossDirector d, Rig a, Rig b, Color color, float damage, float warn)
        {
            float L = Mathf.Max(a.length, b.length), T = RollTime(L);
            const float GapHalf = 2.9f;
            float off = L * 0.5f + GapHalf;
            float mid = Mathf.Clamp(SeaEventDirector.AimX(warn + T * 0.5f) + GameRandom.Encounter.Range(-5f, 5f), -BossKit.Lane + off, BossKit.Lane - off);
            float z = SeaEventDirector.BoatZ + BossKit.Tide * (warn + T * 0.5f);
            d.Props.Column(new Vector3(mid - GapHalf, 0f, z), Gold, 0.25f, 3f, warn + T * 0.5f + 0.3f);
            d.Props.Column(new Vector3(mid + GapHalf, 0f, z), Gold, 0.25f, 3f, warn + T * 0.5f + 0.3f);
            BossKit.Orb(new Vector3(mid, 0f, z + 2f));
            d.StartCoroutine(BackRoll(d, b, color, damage, mid + off, warn, 1f, false));
            yield return BackRoll(d, a, color, damage, mid - off, warn, -1f, false);
        }

        // ------------------------------------------------------------------ other helpers

        /// <summary>A humpback blows a bubble net ahead; it lunges up through it after 'ring' seconds.</summary>
        public static SeaCreature Net(BossDirector d, float ring, AttackDirector.AimMode mode, float offsetX)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            if (enc == null || enc.humpback == null) return null;
            float x = Mathf.Clamp(SeaEventDirector.AimX(ring, mode) + offsetX, -BossKit.Lane + 4f, BossKit.Lane - 4f);
            SeaCreature h = d.Minion<SeaCreature>(enc.humpback, new Vector3(x, 0f, SeaEventDirector.BoatZ + 1f + BossKit.Tide * (ring + 0.2f)));
            if (h != null) h.BeginBubbleNet(ring, mode);
            return h;
        }

        public static AttackDirector.AimMode PickAim()
        {
            return AttackDirector.Instance != null ? AttackDirector.Instance.PickAim() : AttackDirector.AimMode.Lead;
        }

        /// <summary>Orcas that circle ahead and take turns to charge.</summary>
        public static void Carousel(BossDirector d, List<Obstacle> into, int count, int attempts)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            if (enc == null) return;
            float side = Sign();
            for (int i = 0; i < count; i++)
            {
                GameObject prefab = i == 0 && enc.orcaMale != null ? enc.orcaMale : enc.orcaFemale;
                if (prefab == null) continue;
                float s = i % 2 == 0 ? side : -side;
                SeaCreature o = d.Minion<SeaCreature>(prefab, new Vector3(s * (BossKit.Lane + 6f), 0f, SeaEventDirector.BoatZ + 34f + i * 5f));
                if (o == null) continue;
                o.BeginCarousel(s, i / 2, attempts);
                into.Add(o);
            }
        }
    }

    /// <summary>A boss that is one big puppet: it cruises ahead between attacks, breaches out of marks and comes
    /// alongside the boat (the moment to stun it). Whale bosses add calves (extra rigs, hidden when idle).</summary>
    public abstract class PuppetBoss : Boss
    {
        protected BossMoves.Rig rig;
        protected BossBody body;
        protected bool scripted;   // an attack is moving it; otherwise it cruises ahead
        protected readonly List<BossMoves.Rig> calves = new List<BossMoves.Rig>();

        protected abstract GameObject Prefab(EncounterDirector enc);
        protected abstract float Scale { get; }
        protected abstract Color Glow { get; }
        protected virtual float BodyRadius { get { return 5f; } }
        protected virtual float CruiseDepth { get { return -2f; } }
        protected virtual void Extras(BossDirector d, EncounterDirector enc) { }

        public override bool Quiet { get { return scripted; } }

        protected int Rage { get { return BossDirector.Instance != null ? BossDirector.Instance.Rage : 0; } }

        public override IEnumerator Intro(BossDirector d)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            rig = BossMoves.Rig.Make(d, this, enc != null ? Prefab(enc) : null, Scale, Title, Glow, true);
            body = d.Body(BodyRadius);
            rig.pos = new Vector3(BossKit.Lane * 0.4f, 0f, SeaEventDirector.BoatZ + 80f);
            rig.depth = CruiseDepth;
            rig.yaw = 180f;
            if (enc != null) Extras(d, enc);
            d.StartCoroutine(Cruise(d));
            yield return SeaEventDirector.Wait(2.5f);
        }

        protected BossMoves.Rig Calf(BossDirector d, GameObject prefab, float scale, Color glow)
        {
            BossMoves.Rig c = BossMoves.Rig.Make(d, this, prefab, scale, Title + " Calf", glow, false);
            calves.Add(c);
            return c;
        }

        IEnumerator Cruise(BossDirector d)
        {
            while (d.Current == this && rig.Alive)
            {
                float dt = Time.deltaTime;
                if (!scripted)
                {
                    Vector3 hold = new Vector3(Mathf.Sin(Time.time * 0.3f) * BossKit.Lane * 0.5f, 0f, SeaEventDirector.BoatZ + 34f);
                    Vector3 to = hold - BossMoves.Flat(rig.pos);
                    float face = to.sqrMagnitude > 4f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : 0f;
                    rig.yaw = Mathf.LerpAngle(rig.yaw, face, 1f - Mathf.Exp(-2f * dt));
                    rig.pos = Vector3.MoveTowards(BossMoves.Flat(rig.pos), hold, (BossKit.Tide * 0.3f + 8f) * dt);
                    rig.depth = Mathf.MoveTowards(rig.depth, CruiseDepth + Mathf.Sin(Time.time * 0.7f) * 0.4f, 2f * dt);
                    rig.pitch = Mathf.MoveTowards(rig.pitch, 0f, 60f * dt);
                    rig.roll = Mathf.MoveTowards(rig.roll, Mathf.Sin(Time.time * 0.6f) * 8f, 60f * dt);
                    rig.Apply();
                }
                if (body != null) body.transform.position = BossMoves.Flat(rig.pos);
                yield return null;
            }
        }

        /// <summary>It dives where it is and comes back far ahead (never back up through the boat).</summary>
        protected IEnumerator Sound(BossDirector d)
        {
            scripted = true;
            float s = 0f, L = rig.length;
            while (s < 1.1f && rig.Alive)
            {
                float dt = Time.deltaTime;
                s += dt;
                rig.depth = Mathf.MoveTowards(rig.depth, -L * 0.6f, L * 0.6f * dt);
                rig.pitch = Mathf.MoveTowards(rig.pitch, -30f, 80f * dt);
                rig.roll = Mathf.MoveTowards(rig.roll, 0f, 150f * dt);
                rig.pos.z -= BossKit.Tide * dt;
                rig.Apply();
                yield return null;
            }
            Relocate();
            scripted = false;
        }

        protected void Relocate()
        {
            rig.Show(false);
            rig.pos = new Vector3(GameRandom.Encounter.Range(-0.5f, 0.5f) * BossKit.Lane, 0f, SeaEventDirector.BoatZ + 80f);
            rig.depth = -rig.length * 0.5f; rig.yaw = 180f; rig.pitch = 0f; rig.roll = 0f;
            rig.Apply();
            rig.Show(true);
        }

        /// <summary>A whale breach onto a mark (BossMoves.SkyBreach), then it sounds.</summary>
        protected IEnumerator Leap(BossDirector d, Color color, float damage, float warn, float gravity, AttackDirector.AimMode mode)
        {
            scripted = true;
            yield return BossMoves.SkyBreach(d, rig, color, damage, warn, gravity, mode);
            yield return Sound(d);
        }

        /// <summary>Its own back across the lane (BossMoves.BackRoll), then it comes back far ahead.</summary>
        protected IEnumerator Surface(BossDirector d, Color color, float damage, float warn)
        {
            scripted = true;
            rig.Show(false);   // (out of sight while it takes its place under the mark)
            float T = BossMoves.RollTime(rig.length);
            float dir = SeaEventDirector.BoatX > 0f ? -1f : 1f;
            yield return BossMoves.BackRoll(d, rig, color, damage, SeaEventDirector.AimX(warn + T * 0.5f), warn, dir, true);
            Relocate();
            scripted = false;
        }

        /// <summary>An arcing leap (mantas, orcas): its shadow and mark follow your course for 'follow' of the warning,
        /// then hold; it leaps from ahead of the mark and comes down on it. The mark stays until it lands.</summary>
        protected IEnumerator Breach(BossDirector d, Color color, float radius, float speed, float follow, float leap, float height, float damage)
        {
            scripted = true;
            float warn = (BossDirector.Telegraph * 1.4f + 0.7f) * speed;
            float run = rig.length * 0.8f;
            var m = new BossMoves.Mark(d, SeaEventDirector.AimX(warn + leap), radius, radius, color, warn + leap);
            float start = Time.time;
            while (Time.time - start < warn)
            {
                if (!rig.Live(d)) { m.Close(); yield break; }
                float dt = Time.deltaTime, t = (Time.time - start) / warn;
                if (t < follow) m.Follow(m.Left, AttackDirector.AimMode.Lead); else m.Lock();
                m.Step();
                Vector3 launch = m.at + Vector3.forward * run;
                rig.yaw = Mathf.LerpAngle(rig.yaw, 180f, 1f - Mathf.Exp(-5f * dt));
                rig.pos = Vector3.MoveTowards(BossMoves.Flat(rig.pos), launch, (BossKit.Tide + 25f) * dt);
                rig.depth = Mathf.MoveTowards(rig.depth, Mathf.Lerp(CruiseDepth, CruiseDepth * 0.4f, t), 4f * dt);
                rig.pitch = Mathf.MoveTowards(rig.pitch, 0f, 90f * dt);
                rig.roll = Mathf.MoveTowards(rig.roll, 0f, 90f * dt);
                rig.Apply();
                yield return null;
            }
            m.Lock();
            BossMoves.Splash(m.at + Vector3.forward * run);
            SeaEventDirector.Ripple(m.at + Vector3.forward * run, radius + 1f, 2.5f, 0.6f);
            BossKit.Cue(AudioManager.SeaCue.MediumSplash, m.at, 0.8f);
            float s = 0f, spin = GameRandom.Encounter.Value < 0.5f ? -1f : 1f;
            while (s < leap)
            {
                if (!rig.Alive) { m.Close(); yield break; }
                s += Time.deltaTime;
                float lt = Mathf.Clamp01(s / leap);
                m.Step();
                rig.pos = m.at + Vector3.forward * (run * (1f - lt));
                rig.depth = CruiseDepth * 0.4f * (1f - lt) + 4f * height * lt * (1f - lt);
                rig.yaw = 180f;
                rig.pitch = Mathf.Lerp(55f, -45f, lt);
                rig.roll = Mathf.Sin(lt * Mathf.PI) * 25f * spin;
                rig.Apply();
                yield return null;
            }
            rig.depth = -0.2f; rig.pitch = 0f; rig.roll = 0f;
            rig.Apply();
            BossMoves.Splash(m.at);
            SeaEventDirector.Burst(m.at);
            SeaEventDirector.Ripple(m.at, radius * 2.2f, 3.5f, 1.6f);
            BossKit.Cue(AudioManager.SeaCue.BigSplash, m.at, 1f);
            BossMoves.Rumble(0.3f);
            if (rig.Live(d))
            {
                if (m.Hits(BossKit.Boat)) d.StrikeAt(BossKit.Boat, 1f, damage);
                else { BossKit.Orb(m.at + new Vector3(-2f, 0f, 4f)); BossKit.Orb(m.at + new Vector3(2f, 0f, 6f)); }
            }
            m.Close();
            yield return Sound(d);
        }

        /// <summary>It comes up alongside the boat, ringed in gold: in reach of your light.</summary>
        protected IEnumerator Alongside(BossDirector d, float seconds, float sideDistance, float depthTo, float pitchTo, bool blows)
        {
            scripted = true;
            float side = SeaEventDirector.BoatX > 0f ? -1f : 1f;
            var halo = d.Props.Ring(BossMoves.Flat(rig.pos), 3.5f, BossMoves.Gold, 0f, 14);
            foreach (var p in halo) p.withTide = false;
            // The clock starts once it's beside you (it may be coming from far ahead).
            float begin = Time.time, start = Time.time, nextBlow = 0.8f;
            bool arrived = false;
            while ((!arrived || Time.time - start < seconds) && Time.time - begin < seconds + 4f)
            {
                float dt = Time.deltaTime, t = Time.time - begin;
                Vector3 want = new Vector3(Mathf.Clamp(SeaEventDirector.BoatX + side * sideDistance, -BossKit.Lane, BossKit.Lane), 0f, SeaEventDirector.BoatZ + 4f + Mathf.Sin(t * 0.8f) * 2f);
                rig.pos = Vector3.MoveTowards(BossMoves.Flat(rig.pos), want, (BossKit.Tide + 24f) * dt);
                if (!arrived && (BossMoves.Flat(rig.pos) - want).sqrMagnitude < 36f) { arrived = true; start = Time.time; nextBlow = t + 0.6f; }
                rig.yaw = Mathf.LerpAngle(rig.yaw, 0f, 1f - Mathf.Exp(-3f * dt));
                rig.depth = Mathf.MoveTowards(rig.depth, depthTo, 4f * dt);
                rig.pitch = Mathf.MoveTowards(rig.pitch, pitchTo, 50f * dt);
                rig.roll = Mathf.MoveTowards(rig.roll, Mathf.Sin(t * 1.5f) * 8f, 90f * dt);
                rig.Apply();
                for (int k = 0; k < halo.Count; k++)
                {
                    float a = k / (float)halo.Count * Mathf.PI * 2f + t;
                    if (halo[k].Alive) halo[k].t.position = BossMoves.Flat(rig.pos) + new Vector3(Mathf.Cos(a) * 3.5f, 0.3f, Mathf.Sin(a) * 3.5f);
                }
                if (blows && arrived && t >= nextBlow)
                {
                    nextBlow += 1.6f;
                    d.Props.Column(BossMoves.Flat(rig.pos) + rig.Forward * (rig.length * 0.25f), BossMoves.Spout, 0.35f + rig.length * 0.01f, 4f + rig.length * 0.1f, 0.8f);
                    BossKit.Cue(AudioManager.SeaCue.Breath, rig.pos, 0.9f);
                }
                yield return null;
            }
            foreach (var p in halo) d.Props.Kill(p);
            scripted = false;
        }

        public override void Stunned(BossDirector d)
        {
            SeaEventDirector.Burst(BossMoves.Flat(rig.pos) + Vector3.up * 0.5f);
        }

        public override IEnumerator Outro(BossDirector d)
        {
            // It dives and swims away ahead; the calves go with it.
            scripted = true;
            foreach (var c in calves) { c.token++; c.Show(false); }
            float start = Time.time;
            while (Time.time - start < 2.5f && rig.Alive)
            {
                rig.depth = Mathf.MoveTowards(rig.depth, -rig.length * 0.6f, 4f * Time.deltaTime);
                rig.pitch = Mathf.MoveTowards(rig.pitch, -15f, 30f * Time.deltaTime);
                rig.roll = Mathf.MoveTowards(rig.roll, 0f, 90f * Time.deltaTime);
                rig.pos += new Vector3(0f, 0f, (BossKit.Tide + 8f) * Time.deltaTime);
                rig.Apply();
                yield return null;
            }
        }
    }

    // ------------------------------------------------------------------ Sunset Channel

    public class MantaMatriarch : PuppetBoss
    {
        public override string Title { get { return "The Manta Matriarch"; } }
        public override Color Tint { get { return new Color(1f, 0.7f, 0.45f); } }
        public override int PhaseCount { get { return 3; } }
        protected override GameObject Prefab(EncounterDirector enc) { return enc.manta; }
        protected override float Scale { get { return 2.4f; } }
        protected override Color Glow { get { return new Color(3f, 1.5f, 0.55f); } }
        protected override float CruiseDepth { get { return -1.4f; } }

        const float Radius = 4.2f, LeapTime = 1.5f, LeapHeight = 7f;
        static readonly Color Mark = new Color(2.6f, 1.2f, 0.4f);

        public override string PhaseHint(int phase)
        {
            switch (phase)
            {
                case 0: return "Her shadow follows you. Leave the ring before she lands";
                case 1: return "Her daughters join the hunt";
                default: return "She glides close. Stun her, then dodge";
            }
        }

        public override float PhaseCalm(int phase) { return phase == 0 ? 0.4f : 0.3f; }

        public override IEnumerator Phase(int phase, BossDirector d)
        {
            switch (phase)
            {
                case 0:
                    for (int i = 0; i < 3; i++) yield return Breach(d, Mark, Radius, i < 2 ? 1f : 0.85f, 0.6f, LeapTime, LeapHeight, 0.16f);
                    break;
                case 1:
                {
                    EncounterDirector enc = EncounterDirector.Instance;
                    var daughters = new List<Obstacle>();
                    float side = GameRandom.Encounter.Value < 0.5f ? -1f : 1f;
                    if (enc != null && enc.manta != null)
                        for (int i = 0; i < 2 + Mathf.Min(1, Rage); i++)
                        {
                            float s = i % 2 == 0 ? side : -side;
                            SeaCreature m = d.Minion<SeaCreature>(enc.manta, new Vector3(s * (BossKit.Lane + 4f), 0f, SeaEventDirector.BoatZ + 40f + i * 12f));
                            if (m != null) { m.BeginBreacher(s, 2); daughters.Add(m); }
                        }
                    yield return SeaEventDirector.Wait(2.5f);
                    for (int i = 0; i < 2; i++) { yield return Breach(d, Mark, Radius, 0.9f, 0.6f, LeapTime, LeapHeight, 0.16f); yield return SeaEventDirector.Wait(0.6f); }
                    yield return d.WaitGone(daughters, 12f);
                    break;
                }
                default:
                    yield return Alongside(d, 4.5f, 6.5f, -0.45f, 0f, false);
                    for (int i = 0; i < 2 + Mathf.Min(1, Rage); i++) yield return Breach(d, Mark, Radius, 0.75f, 0.6f, LeapTime, LeapHeight, 0.16f);
                    break;
            }
        }
    }

    // ------------------------------------------------------------------ Orca Strait

    public class Frostfin : PuppetBoss
    {
        public override string Title { get { return "Frostfin"; } }
        public override Color Tint { get { return new Color(0.75f, 0.9f, 1f); } }
        public override int PhaseCount { get { return 3; } }
        protected override GameObject Prefab(EncounterDirector enc) { return enc.orcaFemale; }
        protected override float Scale { get { return 1.6f; } }
        protected override Color Glow { get { return new Color(1.5f, 2.4f, 3.4f); } }
        protected override float BodyRadius { get { return 3.5f; } }
        protected override float CruiseDepth { get { return -1.2f; } }

        static readonly Color Line = new Color(1.6f, 2.2f, 2.8f), Slap = new Color(2.2f, 2.6f, 3f);
        const float ChargeAhead = 46f, ChargeWidth = 2.6f;

        public override string PhaseHint(int phase)
        {
            switch (phase)
            {
                case 0: return "Her pod circles. Step aside when one turns to charge";
                case 1: return "She charges! Leave the line of lights before it turns white";
                default: return "She spyhops beside you. Stun her, then dodge her tail";
            }
        }

        public override float PhaseCalm(int phase) { return 0.3f; }

        public override IEnumerator Phase(int phase, BossDirector d)
        {
            var pod = new List<Obstacle>();
            switch (phase)
            {
                case 0:
                    BossMoves.Carousel(d, pod, 3 + Mathf.Min(1, Rage), 2);
                    if (pod.Count > 0) BossKit.Cue(AudioManager.SeaCue.OrcaCall, pod[0].transform.position);
                    yield return d.WaitGone(pod, 30f);
                    break;
                case 1:
                    for (int i = 0; i < 4; i++) { yield return Charge(d, i < 2 ? 1f : 0.85f); yield return SeaEventDirector.Wait(0.5f); }
                    break;
                default:
                    yield return Alongside(d, 4.5f, 6.5f, -2.2f, 75f, false);
                    if (Rage > 0) BossMoves.Carousel(d, pod, 1, 1);
                    for (int i = 0; i < 3; i++) yield return TailSlap(d, i < 2 ? 1f : 0.8f);
                    yield return Sound(d);
                    yield return d.WaitGone(pod, 10f);
                    break;
            }
        }

        // A line of lights runs down the lane from her to your row, following your course and then locking (it turns
        // white). Then she rams straight down it, fin cutting the water, and sounds once past you.
        IEnumerator Charge(BossDirector d, float speed)
        {
            scripted = true;
            float warn = (BossDirector.Telegraph * 1.3f + 0.9f) * speed;
            float lineX = Mathf.Clamp(SeaEventDirector.AimX(warn), -BossKit.Lane + 1f, BossKit.Lane - 1f);
            var dots = new List<EventProps.Prop>();
            for (int k = 0; k < 16; k++)
            {
                var p = d.Props.Glow(BossKit.Boat, Line, 0.45f, 0f, Vector3.zero, 1.6f, 0.4f, PropShape.Shard);
                if (p != null) { p.withTide = false; dots.Add(p); }
            }
            float start = Time.time;
            bool locked = false;
            while (Time.time - start < warn)
            {
                if (!rig.Live(d)) yield break;
                float dt = Time.deltaTime, el = Time.time - start, t = el / warn;
                if (t < 0.6f) lineX = Mathf.MoveTowards(lineX, Mathf.Clamp(SeaEventDirector.AimX(warn - el), -BossKit.Lane + 1f, BossKit.Lane - 1f), 8f * dt);
                else if (!locked)
                {
                    locked = true;
                    foreach (var p in dots) d.Props.Recolor(p, new Color(3.2f, 3.2f, 3.4f), 1.8f, 0.4f);
                    BossKit.Cue(AudioManager.SeaCue.OrcaCall, rig.pos, 0.8f);
                }
                for (int k = 0; k < dots.Count; k++)
                {
                    float z = SeaEventDirector.BoatZ - 6f + k * (ChargeAhead + 6f) / (dots.Count - 1);
                    if (dots[k].Alive) dots[k].t.position = new Vector3(lineX, 0.25f + Mathf.Max(0f, Mathf.Sin(k * 0.6f - t * 14f)) * 0.35f * t, z);
                }
                // She lines up at the head of the line, fin cutting the surface, facing you.
                Vector3 head = new Vector3(lineX, 0f, SeaEventDirector.BoatZ + ChargeAhead);
                rig.pos = Vector3.MoveTowards(BossMoves.Flat(rig.pos), head, (BossKit.Tide + 30f) * dt);
                rig.yaw = Mathf.LerpAngle(rig.yaw, 180f, 1f - Mathf.Exp(-5f * dt));
                rig.depth = Mathf.MoveTowards(rig.depth, rig.pos.z < SeaEventDirector.BoatZ + 14f ? -6f : -0.4f, 4f * dt);
                rig.pitch = 0f; rig.roll = 0f;
                rig.Apply();
                BossDirector.Warn(new Vector3(lineX, 0f, SeaEventDirector.BoatZ + ChargeAhead * (1f - t)), t, warn - el, Mathf.Max(0f, ChargeWidth - Mathf.Abs(SeaEventDirector.BoatX - lineX)) + 0.3f);
                yield return null;
            }
            foreach (var p in dots) d.Props.Kill(p);
            BossKit.Cue(AudioManager.SeaCue.OrcaCall, rig.pos, 1.1f);
            BossMoves.Splash(rig.pos);
            float rel = ChargeAhead, nextWake = 0f;
            bool passed = false;
            while (rel > -6f)
            {
                if (!rig.Alive) yield break;
                rel -= 46f * Time.deltaTime;
                rig.pos = new Vector3(lineX, 0f, SeaEventDirector.BoatZ + rel);
                rig.yaw = 180f; rig.depth = -0.3f; rig.pitch = Mathf.Sin(Time.time * 12f) * 4f; rig.roll = 0f;
                rig.Apply();
                if (Time.time >= nextWake) { nextWake = Time.time + 0.06f; SeaEventDirector.Ripple(rig.pos, 2.2f, 1.6f, 0.5f); }
                if (!passed && rel <= 0f)
                {
                    passed = true;
                    SeaEventDirector.Ripple(BossMoves.Flat(rig.pos), 5f, 2.5f, 0.8f);
                    BossKit.Cue(AudioManager.SeaCue.MediumSplash, rig.pos, 0.9f);
                    if (rig.Live(d) && Mathf.Abs(SeaEventDirector.BoatX - lineX) < ChargeWidth) d.StrikeAt(BossKit.Boat, 1f, 0.17f);
                    else BossKit.Orb(new Vector3(lineX, 0f, SeaEventDirector.BoatZ + 10f));
                }
                yield return null;
            }
            yield return Sound(d);
        }

        // She lies beside the mark, head down, her tail rising high over it; when the mark reaches you the tail
        // comes down on it.
        IEnumerator TailSlap(BossDirector d, float speed)
        {
            scripted = true;
            const float Radius = 3.4f;
            float L = rig.length;
            float warn = (BossDirector.Telegraph * 1.3f + 0.8f) * speed;
            var m = new BossMoves.Mark(d, SeaEventDirector.AimX(warn), Radius, Radius, Slap, warn);
            float side = m.at.x > 0f ? -1f : 1f;   // she lies toward the middle of the lane
            float yaw = side > 0f ? 90f : -90f;    // head away from the mark, tail over it
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float start = Time.time;
            while (Time.time - start < warn)
            {
                if (!rig.Live(d)) { m.Close(); yield break; }
                float dt = Time.deltaTime, t = (Time.time - start) / warn;
                if (t < 0.55f) m.Follow(m.Left, AttackDirector.AimMode.Lead); else m.Lock();
                m.Step();
                Vector3 centre = m.at + fwd * (L * 0.45f);
                rig.pos = Vector3.MoveTowards(BossMoves.Flat(rig.pos), centre, (BossKit.Tide + 30f) * dt);
                rig.yaw = Mathf.LerpAngle(rig.yaw, yaw, 1f - Mathf.Exp(-6f * dt));
                rig.depth = Mathf.MoveTowards(rig.depth, -L * 0.12f, 3f * dt);
                rig.pitch = Mathf.Lerp(rig.pitch, -58f * Mathf.Clamp01(t * 1.4f), 1f - Mathf.Exp(-6f * dt));
                rig.roll = Mathf.Sin(Time.time * 3f) * 4f;
                rig.Apply();
                yield return null;
            }
            // The slap.
            float s = 0f;
            Vector3 c = m.at;
            while (s < 0.22f)
            {
                s += Time.deltaTime;
                c.z -= BossKit.Tide * Time.deltaTime;
                rig.pos = c + fwd * (L * 0.45f);
                rig.pitch = Mathf.Lerp(-58f, 6f, s / 0.22f);
                rig.Apply();
                yield return null;
            }
            m.at = c;
            BossMoves.Splash(c);
            BossMoves.Splash(c + new Vector3(0f, 0f, 1.5f));
            SeaEventDirector.Ripple(c, Radius * 2.4f, 3.5f, 1.2f);
            BossKit.Cue(AudioManager.SeaCue.BigSplash, c, 0.9f);
            BossMoves.Rumble(0.3f);
            if (rig.Live(d))
            {
                if (m.Hits(BossKit.Boat)) d.StrikeAt(BossKit.Boat, 1f, 0.16f);
                else BossKit.Orb(c + new Vector3(-side * (Radius + 1.5f), 0f, 3f));
            }
            m.Close();
            yield return SeaEventDirector.Wait(0.3f);
        }
    }

    // ------------------------------------------------------------------ Storm Reach

    public class StormSinger : PuppetBoss
    {
        public override string Title { get { return "The Storm Singer"; } }
        public override Color Tint { get { return new Color(0.65f, 0.8f, 1f); } }
        public override int PhaseCount { get { return 3; } }
        protected override GameObject Prefab(EncounterDirector enc) { return enc.humpback; }
        protected override float Scale { get { return 1.3f; } }
        protected override Color Glow { get { return new Color(1.1f, 1.7f, 3.6f); } }
        protected override float BodyRadius { get { return 6f; } }
        protected override float CruiseDepth { get { return -3f; } }

        static readonly Color Mark = new Color(1.4f, 1.8f, 2.6f), Back = new Color(1.2f, 2.4f, 3.2f), Bolt = new Color(2.2f, 2.4f, 3.2f), NetGlow = new Color(1.2f, 3.2f, 3.8f);

        BossMoves.Rig calfA, calfB;

        protected override void Extras(BossDirector d, EncounterDirector enc)
        {
            Color glow = new Color(0.9f, 1.5f, 3.2f);
            calfA = Calf(d, enc.humpback, 0.7f, glow);
            calfB = Calf(d, enc.humpback, 0.7f, glow);
        }

        public override string PhaseHint(int phase)
        {
            switch (phase)
            {
                case 0: return "Her calves surface. Steer round their backs";
                case 1: return "She breaches! Get out of her shadow before she lands";
                default: return "She sings at the surface. Stun her, then flee the great net";
            }
        }

        public override float PhaseCalm(int phase) { return 0.3f; }

        static float RollWarn { get { return BossDirector.Telegraph * 1.3f + 0.9f; } }
        static float LeapWarn { get { return BossDirector.Telegraph * 1.2f + 0.8f; } }

        public override IEnumerator Phase(int phase, BossDirector d)
        {
            switch (phase)
            {
                case 0:
                    BossKit.Cue(AudioManager.SeaCue.WhaleSong, rig.pos, 1f);
                    yield return Calves(d, false);
                    if (Rage > 0) { yield return SeaEventDirector.Wait(0.5f); yield return BossMoves.BackPair(d, calfA, calfB, Back, 0.14f, RollWarn); }
                    yield return SeaEventDirector.Wait(1.5f);
                    break;
                case 1:
                    for (int i = 0; i < 3; i++)
                    {
                        float g = 1f + 0.12f * i + 0.15f * Rage;
                        // From the second breach a bolt follows, landing just after her, where you'd dodge to.
                        if (i > 0) d.StartCoroutine(Lightning(d, LeapWarn + BossMoves.FlightTime(rig.length, g) + 0.7f));
                        yield return Leap(d, Mark, 0.18f, LeapWarn, g, i == 2 ? AttackDirector.AimMode.Read : AttackDirector.AimMode.Lead);
                        yield return SeaEventDirector.Wait(0.4f);
                    }
                    break;
                default:
                    yield return Alongside(d, 4.5f, 8f, -2.2f, 0f, true);
                    yield return GreatNet(d);
                    if (Rage > 0) yield return BossMoves.BackPair(d, calfA, calfB, Back, 0.14f, RollWarn);
                    break;
            }
        }

        // The calves take turns to surface across the lane, then side by side with a gap between them.
        IEnumerator Calves(BossDirector d, bool fast)
        {
            float warn = RollWarn * (fast ? 0.85f : 1f);
            float T = BossMoves.RollTime(calfA.length);
            float dir = SeaEventDirector.BoatX > 0f ? -1f : 1f;
            yield return BossMoves.BackRoll(d, calfA, Back, 0.14f, SeaEventDirector.AimX(warn + T * 0.5f), warn, dir, false);
            yield return SeaEventDirector.Wait(0.4f);
            yield return BossMoves.BackRoll(d, calfB, Back, 0.14f, SeaEventDirector.AimX(warn + T * 0.5f, AttackDirector.AimMode.Read), warn, -dir, false);
            yield return SeaEventDirector.Wait(0.5f);
            yield return BossMoves.BackPair(d, calfA, calfB, Back, 0.14f, warn);
            yield return SeaEventDirector.Wait(0.4f);
            yield return BossMoves.BackRoll(d, calfB, Back, 0.14f, SeaEventDirector.AimX(warn + T * 0.5f), warn, dir, false);
        }

        // A bolt from the storm that lands 'landIn' seconds from now, aimed where you'd dodge to.
        IEnumerator Lightning(BossDirector d, float landIn)
        {
            System.Func<bool> live = () => d.Current == this && d.Calm < 1f;
            float warn = BossDirector.Telegraph * 1.2f + 0.6f;
            yield return SeaEventDirector.Wait(Mathf.Max(0.2f, landIn - warn));
            if (!live()) yield break;
            yield return SeaEventDirector.Slam(d.Props, SeaEventDirector.AimX(warn, AttackDirector.AimMode.Read), 3f, Bolt, warn, 0.12f, live);
            if (live() && SkyController.Instance != null) SkyController.Instance.TriggerLightning(1f);
        }

        // One great net closes around your row; she lunges up through the middle of it and falls back on her side.
        IEnumerator GreatNet(BossDirector d)
        {
            scripted = true;
            const float Radius = 7f, Up = 1.1f, Fall = 1.5f;
            float L = rig.length;
            float warn = BossDirector.Telegraph * 1.6f + 1.4f;
            var m = new BossMoves.Mark(d, SeaEventDirector.AimX(warn), Radius, Radius, NetGlow, warn + 0.25f);
            BossKit.Cue(AudioManager.SeaCue.BubbleNet, BossKit.Boat, 1f);
            float start = Time.time, nextRipple = 0f;
            while (Time.time - start < warn)
            {
                if (!rig.Live(d)) { m.Close(); yield break; }
                float dt = Time.deltaTime, t = (Time.time - start) / warn;
                if (t < 0.35f) m.Follow(m.Left, AttackDirector.AimMode.Lead); else m.Lock();
                m.Step();
                rig.pos = Vector3.MoveTowards(BossMoves.Flat(rig.pos), m.at, (BossKit.Tide + 25f) * dt);
                rig.depth = Mathf.MoveTowards(rig.depth, -L * 0.75f, L * 0.5f * dt);
                rig.pitch = Mathf.MoveTowards(rig.pitch, 85f, 60f * dt);
                rig.roll = Mathf.MoveTowards(rig.roll, 0f, 90f * dt);
                rig.Apply();
                if (Time.time >= nextRipple)
                {
                    // The net: bubbles boil up all round the ring.
                    nextRipple = Time.time + 0.08f;
                    float a = GameRandom.Encounter.Range(0f, Mathf.PI * 2f);
                    SeaEventDirector.Ripple(m.at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Radius, 2.2f, 1.5f + 2f * t, 0.5f);
                }
                yield return null;
            }
            BossKit.Cue(AudioManager.SeaCue.BigSplash, m.at, 1f);
            BossMoves.Splash(m.at);
            Vector3 c = m.at, fwd = rig.Forward;
            float s = 0f, spin = GameRandom.Encounter.Value < 0.5f ? -1f : 1f;
            bool struck = false, landed = false;
            while (s < Up + Fall)
            {
                if (!rig.Alive) { m.Close(); yield break; }
                float dt = Time.deltaTime;
                s += dt;
                if (!struck) { m.Step(); c = m.at; } else c.z -= BossKit.Tide * dt;
                if (s < Up)
                {
                    rig.pos = c;
                    rig.depth = Mathf.Lerp(-L * 0.75f, L * 0.15f, Mathf.Sin(s / Up * Mathf.PI * 0.5f));
                    rig.pitch = 85f;
                }
                else
                {
                    float v = (s - Up) / Fall;
                    rig.pos = c + fwd * (L * 0.35f * v);
                    rig.depth = Mathf.Lerp(L * 0.15f, -L * 0.3f, v * v);
                    rig.pitch = Mathf.Lerp(85f, 10f, v * v);
                    rig.roll = Mathf.Lerp(0f, 100f * spin, v);
                    if (!landed && v > 0.85f)
                    {
                        landed = true;
                        BossMoves.Splash(rig.pos);
                        BossMoves.Splash(rig.pos + fwd * (L * 0.3f));
                        SeaEventDirector.Ripple(rig.pos, L * 0.8f, 3.5f, 1.5f);
                        BossKit.Cue(AudioManager.SeaCue.BigSplash, rig.pos, 1f);
                        BossMoves.Rumble(0.5f);
                    }
                }
                rig.Apply();
                if (!struck && s >= 0.25f)
                {
                    struck = true;
                    SeaEventDirector.Burst(c);
                    SeaEventDirector.Ripple(c, Radius * 2f, 4f, 1.8f);
                    if (rig.Live(d))
                    {
                        if (m.Hits(BossKit.Boat)) d.StrikeAt(BossKit.Boat, 1f, 0.2f);
                        else for (int i = 0; i < 3; i++) BossKit.Orb(c + new Vector3(-4f + i * 4f, 0f, 9f));
                    }
                    m.Close();
                }
                yield return null;
            }
            yield return Sound(d);
        }
    }

    // ------------------------------------------------------------------ Aurora Deep

    public class StarWhale : PuppetBoss
    {
        public override string Title { get { return "The Star Whale"; } }
        public override Color Tint { get { return new Color(0.55f, 1f, 0.8f); } }
        public override int PhaseCount { get { return 3; } }
        protected override GameObject Prefab(EncounterDirector enc) { return enc.humpback; }
        protected override float Scale { get { return 1.7f; } }
        protected override Color Glow { get { return new Color(0.7f, 3.4f, 2.2f); } }
        protected override float BodyRadius { get { return 7f; } }
        protected override float CruiseDepth { get { return -3.5f; } }

        static readonly Color Star = new Color(1.6f, 2.6f, 2f), Rise = new Color(1.4f, 2.6f, 2.2f), Back = new Color(1.2f, 2.8f, 2.6f);

        BossMoves.Rig calfA, calfB;

        protected override void Extras(BossDirector d, EncounterDirector enc)
        {
            Color glow = new Color(0.6f, 2.8f, 2.4f);
            calfA = Calf(d, enc.humpback, 0.75f, glow);
            calfB = Calf(d, enc.humpback, 0.75f, glow);
        }

        public override string PhaseHint(int phase)
        {
            switch (phase)
            {
                case 0: return "She sings the stars down. Find the gap in each row";
                case 1: return "Her pod surfaces around you. Steer round their backs";
                default: return "She breaches on you. Leave her shadow, stun her when she's close";
            }
        }

        public override float PhaseCalm(int phase) { return phase == 0 ? 0.25f : 0.3f; }

        static float RollWarn { get { return BossDirector.Telegraph * 1.3f + 0.9f; } }
        static float LeapWarn { get { return BossDirector.Telegraph * 1.2f + 0.8f; } }

        public override IEnumerator Phase(int phase, BossDirector d)
        {
            switch (phase)
            {
                case 0:
                    BossKit.Cue(AudioManager.SeaCue.WhaleSong, rig.pos, 1f);
                    for (int row = 0; row < 4 + Mathf.Min(1, Rage); row++) yield return Starfall(d, row);
                    yield return SeaEventDirector.Wait(1.5f);
                    break;
                case 1:
                {
                    float T = BossMoves.RollTime(calfA.length);
                    float dir = SeaEventDirector.BoatX > 0f ? -1f : 1f;
                    yield return BossMoves.BackRoll(d, calfA, Back, 0.15f, SeaEventDirector.AimX(RollWarn + T * 0.5f), RollWarn, dir, false);
                    yield return SeaEventDirector.Wait(0.3f);
                    yield return BossMoves.SkyBreach(d, calfB, Rise, 0.16f, LeapWarn, 1.1f, AttackDirector.AimMode.Lead);
                    calfB.Show(false);
                    yield return SeaEventDirector.Wait(0.3f);
                    yield return Surface(d, Back, 0.18f, RollWarn + 0.6f);
                    yield return SeaEventDirector.Wait(0.3f);
                    yield return BossMoves.BackPair(d, calfA, calfB, Back, 0.15f, RollWarn);
                    if (Rage > 0)
                    {
                        yield return SeaEventDirector.Wait(0.3f);
                        yield return BossMoves.SkyBreach(d, calfA, Rise, 0.16f, LeapWarn, 1.25f, AttackDirector.AimMode.Read);
                        calfA.Show(false);
                    }
                    yield return SeaEventDirector.Wait(1f);
                    break;
                }
                default:
                    yield return Leap(d, Rise, 0.2f, LeapWarn, 1f, AttackDirector.AimMode.Lead);
                    yield return Leap(d, Rise, 0.2f, LeapWarn, 1.12f, BossMoves.PickAim());
                    yield return Alongside(d, 4.5f, 9f, -2.6f, 0f, true);
                    if (Rage > 0)
                    {
                        // Her calf surfaces just as she leaps: one back to steer round, then her shadow to leave.
                        float T = BossMoves.RollTime(calfA.length);
                        d.StartCoroutine(BossMoves.BackRoll(d, calfA, Back, 0.15f, SeaEventDirector.AimX(RollWarn + T * 0.5f), RollWarn, SeaEventDirector.BoatX > 0f ? -1f : 1f, false));
                    }
                    yield return Leap(d, Rise, 0.2f, LeapWarn * 0.85f, 1.3f, AttackDirector.AimMode.Read);
                    break;
            }
        }

        // A row of stars marked across the lane drifts in to your row; the stars fall out of the sky onto every mark
        // but the gap.
        IEnumerator Starfall(BossDirector d, int row)
        {
            const float Radius = 2.4f, Height = 28f;
            float warn = BossDirector.Telegraph * 1.4f + 0.8f;
            float gapWidth = row < 2 ? 8f : 6.5f;
            float gap = Mathf.Clamp(SeaEventDirector.AimX(warn) + GameRandom.Encounter.Range(-9f, 9f), -BossKit.Lane + gapWidth * 0.5f, BossKit.Lane - gapWidth * 0.5f);
            System.Func<bool> live = () => d.Current == this && d.Calm < 1f;
            float z = SeaEventDirector.BoatZ + BossKit.Tide * warn;
            for (float x = -BossKit.Lane; x <= BossKit.Lane + 0.1f; x += Radius * 1.8f)
                if (Mathf.Abs(x - gap) > gapWidth * 0.5f + Radius)
                {
                    d.StartCoroutine(SeaEventDirector.Slam(d.Props, x, Radius, Star, warn, 0.14f, live));
                    // The star itself, falling to land on its mark as the mark reaches you.
                    d.Props.Glow(new Vector3(x, Height, z), Star, 1.2f, warn / 0.75f, Vector3.down * (Height / warn), 1.8f, 0.5f, PropShape.Star);
                }
            d.Props.Column(new Vector3(gap - gapWidth * 0.5f, 0f, z), BossMoves.Gold, 0.25f, 3f, warn + 0.3f);
            d.Props.Column(new Vector3(gap + gapWidth * 0.5f, 0f, z), BossMoves.Gold, 0.25f, 3f, warn + 0.3f);
            BossKit.Orb(new Vector3(gap, 0f, z + 3f));
            yield return SeaEventDirector.Wait(warn * 0.65f + 0.6f);
        }
    }
}
