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
//                   glides close alongside and breaches twice, fast.
//   Frostfin        Orca Strait. An old orca matriarch. Her pod circles and
//                   takes turns to charge, then she charges herself down a line
//                   of lights (it follows your course, then locks white). Then
//                   she spyhops beside you and tail-slaps: her tail
//                   rises over a ring and comes down on it.
//   StormSinger     Storm Reach. A humpback and her two calves. The calves
//                   surface across the lane, showing their backs (steer round
//                   them, or through the gap between two). She breaches high
//                   out of the storm and comes down on her mark, a bolt
//                   following where you'd dodge; she rests at the surface
//                  , then one great net closes round you and she
//                   lunges up through it.
//   StarWhale       Aurora Deep, the finale. A vast whale and her pod. She sings
//                   rows of stars down across the lane (find the gap), her pod
//                   surfaces around you (backs across the lane, a calf in the
//                   air, her own 24 m back), then she breaches on you twice,
//                   glides close and breaches once more, faster.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static partial class BossMoves
    {
        public static readonly Color Gold = new Color(2.4f, 1.9f, 0.6f);
        public static readonly Color Spout = new Color(1.4f, 1.7f, 2f);
        static readonly int GlowId = Shader.PropertyToID("_GlowColor"), RimId = Shader.PropertyToID("_RimColor");

        public static Vector3 Flat(Vector3 p) { return new Vector3(p.x, 0f, p.z); }
        static float ClampX(float x) { return Mathf.Clamp(x, -BossKit.Lane, BossKit.Lane); }
        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        static float Sign() { return GameRandom.Encounter.Value < 0.5f ? -1f : 1f; }

        /// <summary>True once the caution sign is up for a danger 'escape' metres wide that lands in 'secondsLeft': time to stop following.</summary>
        public static bool SignUp(float secondsLeft, float escape)
        {
            AttackDirector a = AttackDirector.Instance;
            return a != null && secondsLeft <= a.CautionWindow(escape) * 0.7f;   // the ring locks a little after the sign shows
        }

        // A breach is quicker than a whale in a slow arc: the same height, a harder fall.
        const float BreachDrop = 1.35f;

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
                color = SeaEventDirector.Danger;   // every attack path is red, whatever the boss
                this.rx = rx; this.rz = rz; this.color = color;
                this.total = Mathf.Max(0.3f, total);
                born = Time.time;
                at = new Vector3(ClampX(x), 0f, SeaEventDirector.BoatZ + BossKit.Tide * this.total);
                float perimeter = Mathf.PI * 2f * Mathf.Sqrt((rx * rx + rz * rz) * 0.5f);
                int n = Mathf.Clamp(Mathf.RoundToInt(perimeter / 1.5f), 14, 40);
                for (int i = 0; i < n; i++) Add(edge, props.Glow(at, color, 0.5f, 0f, Vector3.zero, 0.8f, 0.6f, PropShape.Shard));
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
            public void Follow(float seconds, AttackDirector.AimMode mode, float speed = 9f)
            {
                if (!Locked) at.x = Mathf.MoveTowards(at.x, ClampX(SeaEventDirector.AimX(seconds, mode)), speed * Time.deltaTime);
            }

            public void Lock()
            {
                if (Locked) return;
                Locked = true;
                Color hot = SeaEventDirector.DangerLocked;
                foreach (var p in edge) props.Recolor(p, hot, 0.9f, 0.6f);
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

            public bool Hits(Vector3 p, float pad = 1.1f)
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
            /// <summary>0..1: banks into its turns and pitches with its climb or dive on top of the scripted pose
            /// (an orca's body language). Fades out while a move holds a steep pitch of its own.</summary>
            public float lean;
            /// <summary>0..1: the fluke beat quickens and the body flexes harder (gathering for a charge, flat out in it).</summary>
            public float thrash;
            /// <summary>A calf: it escorts its mother between moves (PuppetBoss.Escort) instead of hiding.</summary>
            public bool calf, escort;
            /// <summary>How much more the body bends than the creature's own swimming does: a whale's tail sweeps about a fifth of
            /// its length from side to side of the stroke, far more than the ambient creatures show.</summary>
            const float BodyWave = 1.8f;
            /// <summary>How it really moved over the last frame (m/s, flat, past the boat).</summary>
            public Vector3 Velocity { get; private set; }
            Vector3 slip, drift;
            int approachToken = -1;
            bool lined;
            bool settling, coasting;

            // Body motion worked out from how it actually moves: the fluke beat (through the shader's
            // animation clock, faster the faster it swims), bank and climb.
            static readonly int AnimTimeId = Shader.PropertyToID("_AnimTime"), SwimSpeedId = Shader.PropertyToID("_SwimSpeed"), SwimAmountId = Shader.PropertyToID("_SwimAmount");
            Renderer[] skin;
            MaterialPropertyBlock block;
            float shaderSwim = -1f, shaderAmount = -1f, thrashNow, cruise = 1f, heave, stroke, bank, climb, lastTime = -1f, lastYaw, lastDepth;
            Vector3 lastPos;
            float pitchVel, rollVel, depthVel;

            public bool Alive { get { return go != null; } }

            /// <summary>Eases pitch, roll and depth toward a pose the way a heavy body gets there: it gathers speed and
            /// settles in ('time' about the seconds it takes), never turning at a fixed rate or stopping dead.</summary>
            public void Ease(float wantPitch, float wantRoll, float wantDepth, float dt, float time = 0.45f)
            {
                EasePitch(wantPitch, time, dt);
                roll = Mathf.SmoothDampAngle(roll, wantRoll, ref rollVel, time, Mathf.Infinity, dt);
                EaseDepth(wantDepth, time * 1.3f, dt);
            }

            public void EasePitch(float want, float time, float dt) { pitch = Mathf.SmoothDampAngle(pitch, want, ref pitchVel, Mathf.Max(0.01f, time), Mathf.Infinity, dt); }
            public void EaseDepth(float want, float time, float dt) { depth = Mathf.SmoothDamp(depth, want, ref depthVel, Mathf.Max(0.01f, time), Mathf.Infinity, dt); }

            /// <summary>Where the centre goes (returned flat; depth is set) so that the point 'ahead' metres in front of it
            /// along the body stays at 'pivot' and 'pivotDepth' at the current yaw and pitch: the body turns about that point
            /// (its head, for a tail raised over the water) instead of see-sawing about its middle.</summary>
            public Vector3 About(Vector3 pivot, float pivotDepth, float ahead)
            {
                float p = pitch * Mathf.Deg2Rad;
                depth = pivotDepth - Mathf.Sin(p) * ahead;
                return Flat(pivot) - Forward * (Mathf.Cos(p) * ahead);
            }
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
                SwimWake wake = r.go.GetComponent<SwimWake>();
                if (wake == null) wake = r.go.AddComponent<SwimWake>();
                wake.Setup(r.length);
                if (!shown) r.go.SetActive(false);
                return r;
            }

            public void Show(bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }

            // ---- Swimming, as an animal does it: it has momentum, it turns on a radius (the body points the way it
            // really swims through the water, never sideways), and a move hands over to the next without a jump.

            /// <summary>The way it is swimming through the water: its motion past the boat plus the tide it keeps pace with.</summary>
            public Vector3 WaterVelocity { get { return Velocity + new Vector3(0f, 0f, BossKit.Tide); } }

            /// <summary>Swims toward 'target' (flat, past the boat): speeds up and slows down at 'accel' m/s2, eases in as it
            /// arrives, and (face) turns to point the way it swims.</summary>
            public void Glide(Vector3 target, float maxSpeed, float accel, float dt, bool face = true)
            {
                settling = coasting = false;
                Vector3 p = Flat(pos), to = Flat(target) - p;
                float dist = to.magnitude;
                float want = Mathf.Min(maxSpeed, Mathf.Sqrt(2f * accel * 0.7f * dist));
                Vector3 desired = dist > 0.05f ? to / dist * want : Vector3.zero;
                Vector3 v = Vector3.MoveTowards(Velocity, desired, accel * dt);
                pos = p + v * dt;
                Velocity = v;
                if (face)
                {
                    Vector3 w = WaterVelocity;
                    if (w.sqrMagnitude > 9f) Steer(Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg, dt);
                }
            }

            /// <summary>Swims in to 'target' to come through it heading along 'fwd' (yaw 'yaw'): from the side or from ahead she first
            /// swims, nose first, to a lead-in point about a body length back along that heading, then runs in along it, so she
            /// doesn't slide sideways to the mark or turn on the spot. When 'timeLeft' is too short for that detour she swims
            /// straight at the target, still nose first, and turns onto the heading only as she arrives. Once she is lined up
            /// she stays lined up for the rest of the move (no turning back if she overshoots).</summary>
            public void Approach(Vector3 target, Vector3 fwd, float yaw, float maxSpeed, float accel, float dt, float timeLeft, float turn = 1.4f)
            {
                if (approachToken != token) { approachToken = token; lined = false; }
                Vector3 p = Flat(pos), t = Flat(target), rel = p - t;
                float along = Vector3.Dot(rel, fwd), lat = (rel - fwd * along).magnitude;
                float leadDist = length * 0.9f;
                Vector3 lead = t - fwd * leadDist;
                if (!lined)
                {
                    bool facing = Vector3.Dot(Forward, fwd) > 0.3f;
                    lined = (along < 0f && lat < length * 0.45f && facing) || (p - lead).magnitude < length * 0.5f || rel.magnitude < length * 0.6f;
                }
                if (lined)
                {
                    Glide(t, maxSpeed, accel, dt, false);
                    Steer(yaw, dt, turn);
                    return;
                }
                float cruise = Mathf.Max(5f, maxSpeed * 0.6f);
                bool roomForDetour = ((p - lead).magnitude + leadDist) / cruise < timeLeft;
                Glide(roomForDetour ? lead : t, maxSpeed, accel, dt, true);
            }

            /// <summary>Where she is put when a move has to bring her in from nowhere: a little back along her heading and deep
            /// (below where the see-through water shows anything), so she is seen rising and swimming in, not appearing.</summary>
            public void Enter(Vector3 target, Vector3 fwd, float yaw, float depthWanted)
            {
                pos = Flat(target) - fwd * (length * 0.6f + 6f);
                depth = Mathf.Min(depthWanted, -6f); this.yaw = yaw; pitch = 0f; roll = 0f;
                Velocity = fwd * 8f - new Vector3(0f, 0f, BossKit.Tide);
                Apply();
            }

            /// <summary>Turns toward a heading as fast as a body this long can at the speed it is swimming (a turn radius of
            /// about half a body length; a slow swimmer is a little tighter). 'scale' > 1 is a sharper turn.</summary>
            public void Steer(float wantYaw, float dt, float scale = 1f)
            {
                float speed = WaterVelocity.magnitude;
                float rate = Mathf.Clamp(speed / Mathf.Max(2f, length * 0.55f) * Mathf.Rad2Deg, 35f, 160f) * scale;
                yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, rate * dt);
            }

            /// <summary>Stops swimming and carries on along its own momentum, slowing (a whale that has finished a breach or a charge).</summary>
            public void Coast(float dt, float drag, float maxSpeed = 30f)
            {
                if (!coasting) { coasting = true; settling = false; drift = Vector3.ClampMagnitude(Velocity, maxSpeed); }
                drift *= Mathf.Exp(-drag * dt);
                pos = Flat(pos) + drift * dt;
            }

            /// <summary>For a move that poses it exactly: the first call keeps where it really is as an offset that fades out
            /// over a moment, so taking over from the glide never jumps.</summary>
            public Vector3 Settle(Vector3 want, float dt)
            {
                want = Flat(want);
                if (!settling) { settling = true; coasting = false; slip = Flat(pos) - want; }
                slip = Vector3.Lerp(slip, Vector3.zero, 1f - Mathf.Exp(-5f * dt));
                return want + slip;
            }

            public void Apply()
            {
                if (go == null) return;
                Vector3 p = Flat(pos); p.y = BossDirector.Water(p) + depth;
                float pt = pitch, rl = roll;
                Body(ref pt, ref rl);
                p.y += heave;
                BossKit.Pose(go, p, yaw, pt, rl);
            }

            /// <summary>Poses it directly ('world.y' is the height above the water).</summary>
            public void Set(Vector3 world, Quaternion rotation)
            {
                pos = Flat(world); depth = world.y;
                float pt = 0f, rl = 0f;
                Body(ref pt, ref rl, false);
                if (go != null) go.transform.SetPositionAndRotation(new Vector3(world.x, BossDirector.Water(world) + world.y, world.z), rotation);
            }

            void Body(ref float pitchOut, ref float rollOut, bool leans = true)
            {
                float now = Time.time, dt = now - lastTime;
                Vector3 flat = Flat(pos);
                if (lastTime < 0f || dt > 0.25f || (flat - lastPos).sqrMagnitude > 400f)
                {
                    // First pose, or back after being hidden / moved far: start from rest here.
                    lastTime = now; lastPos = flat; lastDepth = depth; lastYaw = yaw;
                    bank = climb = 0f;
                    Velocity = Vector3.zero;
                }
                else if (dt > 0f)
                {
                    lastTime = now;
                    // Through the water: its move past the boat plus the tide it keeps pace with.
                    Vector3 v = (flat - lastPos) / dt; v.z += BossKit.Tide;
                    Velocity = (flat - lastPos) / dt;
                    float rise = (depth - lastDepth) / dt;
                    float yawRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
                    lastPos = flat; lastDepth = depth; lastYaw = yaw;
                    float across = new Vector2(v.x, v.z).magnitude;
                    bank = Mathf.Lerp(bank, Mathf.Clamp(-yawRate * 0.22f, -32f, 32f), 1f - Mathf.Exp(-6f * dt));
                    climb = Mathf.Lerp(climb, Mathf.Clamp(Mathf.Atan2(rise, Mathf.Max(across, 2f)) * Mathf.Rad2Deg * 1.2f, -14f, 14f), 1f - Mathf.Exp(-8f * dt));
                    float speed = Mathf.Sqrt(across * across + rise * rise);
                    thrashNow = Mathf.MoveTowards(thrashNow, thrash, (thrash > thrashNow ? 5f : 2.5f) * dt);
                    // A swimmer beats about once per body length covered... slower than that: real flukes go 0.5-2 times a second.
                    float beats = Mathf.Clamp(0.8f * speed / Mathf.Max(1f, length), 0.4f, 1.7f) * (1f + 0.45f * thrashNow);
                    cruise = Mathf.Clamp(0.6f + 0.6f * speed / Mathf.Max(1f, length), 0.65f, 1.25f);   // a lazy swimmer's tail swings less
                    stroke = Mathf.Repeat(stroke + beats * 2f * Mathf.PI * dt, 2f * Mathf.PI * 1000f);
                }
                if (leans && lean > 0f)
                {
                    float w = lean * (1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(pitchOut) - 8f) / 14f));
                    // The whole body works with each beat: the head nods against the tail, the back heaves up and down.
                    pitchOut += (climb + Mathf.Sin(stroke) * (1.4f + 1.4f * thrashNow)) * w;
                    rollOut += (bank + Mathf.Sin(stroke * 0.5f) * 1.2f) * w;
                    heave = Mathf.Cos(stroke) * length * (0.007f + 0.006f * thrashNow) * w;
                }
                else heave = 0f;
                Stroke();
            }

            // The shader's body wave runs at (time + _AnimTime) * _SwimSpeed: set the offset so its phase is ours.
            void Stroke()
            {
                if (go == null) return;
                if (skin == null)
                {
                    var list = new List<Renderer>();
                    foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        Material m = r.sharedMaterial;
                        if (m == null || !m.HasProperty(AnimTimeId)) continue;
                        list.Add(r);
                        if (shaderSwim < 0f && m.HasProperty(SwimSpeedId)) shaderSwim = Mathf.Max(0.1f, m.GetFloat(SwimSpeedId));
                    }
                    skin = list.ToArray();
                    block = new MaterialPropertyBlock();
                    if (shaderSwim < 0f) shaderSwim = 6f;
                    foreach (Renderer r in skin)
                        if (r != null && r.sharedMaterial.HasProperty(SwimAmountId)) { shaderAmount = r.sharedMaterial.GetFloat(SwimAmountId); break; }
                }
                float offset = stroke / shaderSwim - Time.timeSinceLevelLoad;
                foreach (Renderer r in skin)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(block);
                    block.SetFloat(AnimTimeId, offset);
                    if (shaderAmount >= 0f) block.SetFloat(SwimAmountId, shaderAmount * BodyWave * cruise * (1f + 0.25f * thrashNow));
                    r.SetPropertyBlock(block);
                }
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
            return BreachMotion.Create(length, 0.72f, 78f, 0f, 9.81f * gravity * BreachDrop).SlamTime;
        }

        /// <summary>A whale breaches high and comes down on a mark. The mark (whale-shaped, along the lane) follows your
        /// course for most of 'warn' while the water boils over her, locks as she leaves the water, and stays until she
        /// lands on it: the whole flight is your time to get out. Higher gravity: a quicker fall.</summary>
        public static IEnumerator SkyBreach(BossDirector d, Rig r, Color color, float damage, float warn, float gravity, AttackDirector.AimMode mode)
        {
            if (!r.Alive) yield break;
            int token = ++r.token;
            float L = r.length;
            BreachMotion motion = BreachMotion.Create(L, 0.72f, 78f, Sign() * GameRandom.Encounter.Range(100f, 160f), 9.81f * gravity * BreachDrop);
            float flight = motion.SlamTime;
            float yaw = GameRandom.Encounter.Range(-25f, 25f);
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            motion.Evaluate(flight, out Vector3 slamOffset, out _, out _);
            Vector3 back = fwd * slamOffset.z;   // the breach starts this far behind the spot she lands on
            var m = new Mark(d, SeaEventDirector.AimX(warn + flight, mode), L * 0.2f + 1.3f, L * 0.42f, color, warn + flight);
            r.escort = false;
            if (!r.go.activeSelf) r.Enter(m.at - back, fwd, yaw, -L * 0.7f);
            r.Show(true);
            // In the last moments of the warning she swims up into the breach (BreachMotion's approach),
            // so she leaves the water already moving instead of springing out of a standstill.
            float approach = Mathf.Min(motion.ApproachTime, warn * 0.5f);
            motion.Evaluate(-approach, out Vector3 dive, out float divePitch, out _);
            float start = Time.time, nextRipple = 0f;
            while (Time.time - start < warn)
            {
                if (!r.Live(d) || r.token != token) { m.Close(); yield break; }
                float dt = Time.deltaTime, t = (Time.time - start) / warn, left = warn - (Time.time - start);
                // The ring keeps following your course until the caution sign is up, then locks: a whale
                // that has been aimed at where you are going, not at where you were three seconds ago.
                if (!m.Locked && !SignUp(m.Left, m.rx + 0.5f)) m.Follow(m.Left, mode, 12f); else m.Lock();
                m.Step();
                Vector3 origin = m.at - back;
                if (left <= approach)
                {
                    motion.Pose(-left, origin, yaw, out Vector3 up, out Quaternion upRot);
                    Vector3 sp = r.Settle(up, dt);
                    up.x = sp.x; up.z = sp.z;
                    r.Set(up, upRot);
                }
                else
                {
                    // She swims in under the mark, turning to the heading she will breach on.
                    r.Approach(origin + fwd * dive.z, fwd, yaw, BossKit.Tide + 26f, 34f, dt, left - approach);
                    float rise = Smooth((t - 0.4f) / 0.6f);
                    r.depth = Mathf.MoveTowards(r.depth, Mathf.Lerp(-L * 0.5f, dive.y, rise), L * 0.6f * dt);
                    r.pitch = Mathf.Lerp(0f, divePitch, rise);
                    r.roll = Mathf.MoveTowards(r.roll, 0f, 120f * dt);
                    r.Apply();
                }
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
                if (!slammed)
                {
                    // (Still in the air, she only drifts a little: the ring slides slowly until the sign is up.)
                    if (!m.Locked && !SignUp(m.Left, m.rx + 0.5f)) m.Follow(m.Left, mode, 5f); else m.Lock();
                    m.Step(); centre = m.at;
                }
                else centre.z -= BossKit.Tide * Time.deltaTime;
                motion.Pose(s, centre - back, yaw, out Vector3 p, out Quaternion q);
                Vector3 settled = r.Settle(p, Time.deltaTime);
                p.x = settled.x; p.z = settled.z;
                r.Set(p, q);
                if (!slammed && s >= flight)
                {
                    slammed = true;
                    for (int k = -1; k <= 1; k++) Splash(centre + fwd * (L * 0.3f * k));
                    SeaEventDirector.Burst(centre);
                    SeaEventDirector.Ripple(centre, L * 0.9f, 4f, 1.8f);
                    BossKit.Cue(AudioManager.SeaCue.BigSplash, centre, 1.2f);
                    Rumble(0.4f + L * 0.02f);
                    Strike(d, r, m, damage, 1.3f);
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
            r.escort = false;
            if (!r.go.activeSelf) r.Enter(m.at - fwd * (L * 0.35f), fwd, yaw, -L * 0.6f);
            r.Show(true);
            float start = Time.time, nextRipple = 0f;
            while (Time.time - start < warn)
            {
                if (!r.Live(d) || r.token != token) { m.Close(); yield break; }
                float dt = Time.deltaTime, t = (Time.time - start) / warn;
                if (t > 0.6f) m.Lock();
                m.Step();
                // She swims in below the surface, turning broadside to the lane, and rises under the row of lights.
                r.Approach(m.at - fwd * (L * Mathf.Lerp(0.35f, 0.25f, t)), fwd, yaw, BossKit.Tide + 20f, 30f, dt, warn * (1f - t), 1.6f);
                r.depth = Mathf.MoveTowards(r.depth, Mathf.Lerp(-L * 0.45f, -L * 0.24f, t), L * 0.5f * dt);
                r.pitch = Mathf.MoveTowards(r.pitch, 20f * t, 40f * dt);
                r.roll = Mathf.MoveTowards(r.roll, 0f, 60f * dt);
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
                r.yaw = Mathf.MoveTowardsAngle(r.yaw, yaw, 120f * dt);
                r.pos = r.Settle(centre + fwd * (L * 0.5f * (u - 0.5f)), dt);
                r.depth = -L * 0.24f + L * 0.2f * Mathf.Sin(u * Mathf.PI);
                r.pitch = Mathf.Lerp(20f, -24f, u);
                r.roll = Mathf.Sin(u * Mathf.PI) * 6f * dir;
                r.Apply();
                if (!crossed && u >= 0.5f)
                {
                    crossed = true;
                    SeaEventDirector.Ripple(centre, L * 0.6f, 2f, 1f);
                    Strike(d, r, m, damage, 1.0f);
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
            if (r.token == token && r.calf) r.escort = true;   // (a calf rejoins her mother; a mother is left to swim off)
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

        public override void Arrive(BossDirector d)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            rig = BossMoves.Rig.Make(d, this, enc != null ? Prefab(enc) : null, Scale, Title, Glow, true);
            body = d.Body(BodyRadius);
            rig.pos = new Vector3(BossKit.Lane * 0.4f, 0f, SeaEventDirector.BoatZ + 80f);
            rig.depth = CruiseDepth;
            rig.yaw = 0f;   // (swimming the way the boat is going)
            rig.lean = 1f;
            if (enc != null) Extras(d, enc);
            scripted = true;   // the entrance moves it, until Station
            d.StartCoroutine(Cruise(d));
        }

        public override void Station(BossDirector d, bool snap)
        {
            rig.token++;
            rig.thrash = 0f;
            rig.lean = 1f;
            rig.Show(true);
            if (snap)
            {
                rig.pos = new Vector3(Mathf.Sin(Time.time * 0.3f) * BossKit.Lane * 0.5f, 0f, SeaEventDirector.BoatZ + 38f);
                rig.yaw = rig.pitch = rig.roll = 0f;
                rig.depth = CruiseDepth;
            }
            for (int i = 0; i < calves.Count; i++)
            {
                BossMoves.Rig c = calves[i];
                c.token++;
                c.escort = true;
                if (!snap) continue;
                c.pos = BossMoves.Flat(rig.pos) + EscortSpot(i);
                c.yaw = c.pitch = c.roll = 0f;
                c.depth = CruiseDepth + 0.8f;
            }
            scripted = false;
        }

        protected BossMoves.Rig Calf(BossDirector d, GameObject prefab, float scale, Color glow)
        {
            BossMoves.Rig c = BossMoves.Rig.Make(d, this, prefab, scale, Title + " Calf", glow, true);
            c.calf = c.escort = true;
            c.lean = 1f;
            c.pos = BossMoves.Flat(rig.pos) + EscortSpot(calves.Count);
            c.depth = CruiseDepth + 0.8f;
            calves.Add(c);
            return c;
        }

        // Where a calf swims beside its mother: out to one side and a little behind her.
        Vector3 EscortSpot(int slot)
        {
            float side = slot % 2 == 0 ? -1f : 1f;
            return new Vector3(side * (rig.length * 0.5f + 4f + slot * 1.5f), 0f, -rig.length * 0.4f - slot * 4f);
        }

        /// <summary>A calf keeps close to its mother between moves, swimming as she does.</summary>
        protected void Escort(float dt)
        {
            for (int i = 0; i < calves.Count; i++)
            {
                BossMoves.Rig c = calves[i];
                if (!c.Alive || !c.escort) continue;
                c.Show(true);
                c.Glide(BossMoves.Flat(rig.pos) + EscortSpot(i), BossKit.Tide * 0.5f + 20f, 14f, dt);
                c.depth = Mathf.MoveTowards(c.depth, Mathf.Min(-0.8f, rig.depth + 0.8f), 2.5f * dt);
                c.pitch = Mathf.MoveTowards(c.pitch, 0f, 60f * dt);
                c.roll = Mathf.MoveTowards(c.roll, Mathf.Sin(Time.time * 0.8f + i * 2f) * 6f, 60f * dt);
                c.Apply();
            }
        }

        IEnumerator Cruise(BossDirector d)
        {
            while (d.Current == this && rig.Alive)
            {
                float dt = Time.deltaTime;
                if (!scripted)
                {
                    Vector3 hold = new Vector3(Mathf.Sin(Time.time * 0.3f) * BossKit.Lane * 0.5f, 0f, SeaEventDirector.BoatZ + 34f);
                    // She swims to her station ahead and keeps it, pointing the way she swims (forward, with the boat).
                    rig.Glide(hold, BossKit.Tide * 0.35f + 12f, 7f, dt);
                    bool passing = rig.pos.z < SeaEventDirector.BoatZ + 14f;
                    float cruise = passing ? Mathf.Min(CruiseDepth, -rig.length * 0.45f) : CruiseDepth + Mathf.Sin(Time.time * 0.5f) * 0.3f;
                    rig.Ease(0f, Mathf.Sin(Time.time * 0.45f) * 2f, cruise, dt, passing ? 0.5f : 0.9f);
                    rig.Apply();
                }
                Escort(dt);
                if (body != null) body.transform.position = BossMoves.Flat(rig.pos);
                yield return null;
            }
        }

        /// <summary>It sounds: nose down, sinking, carried on by its own momentum. Then it swims back to its station
        /// ahead, deep at first (a turn of its own radius), surfacing as it comes. It never vanishes and reappears.</summary>
        protected IEnumerator Sound(BossDirector d)
        {
            scripted = true;
            float s = 0f, L = rig.length;
            while (s < 1.4f && rig.Alive)
            {
                float dt = Time.deltaTime;
                s += dt;
                rig.Coast(dt, 1.3f);
                rig.Ease(-22f, 0f, -L * 0.5f, dt, 0.4f);
                rig.Apply();
                yield return null;
            }
            scripted = false;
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
            float T = BossMoves.RollTime(rig.length);
            float dir = SeaEventDirector.BoatX > 0f ? -1f : 1f;
            yield return BossMoves.BackRoll(d, rig, color, damage, SeaEventDirector.AimX(warn + T * 0.5f), warn, dir, true);
            scripted = false;
        }

        /// <summary>An arcing leap (mantas, orcas): its shadow and mark follow your course for 'follow' of the warning,
        /// then hold; it leaps from beside the mark and comes down on it. The mark stays until it lands.
        /// The mark is still in the water (the sea brings it to you), so the leap's start is too. She takes off from
        /// the side of it she is already on: from behind it (after a landing she is back by the boat) she swims
        /// forward to it and leaps forward onto the mark; from ahead of it she leaps back at you. Either way she
        /// swims and flies nose first. (She used to always take off from ahead, facing you, so after every landing
        /// she slid tail first back up the lane to get there: swimming backwards.)</summary>
        protected IEnumerator Breach(BossDirector d, Color color, float radius, float speed, float follow, float leap, float height, float damage)
        {
            scripted = true;
            rig.token++;   // a new move: Approach lines up afresh
            float warn = (BossDirector.Telegraph * 1.4f + 0.7f) * speed;
            float run = rig.length * 0.8f;
            var m = new BossMoves.Mark(d, SeaEventDirector.AimX(warn + leap), radius, radius, color, warn + leap);
            float dir = rig.pos.z < m.at.z - run * 0.5f ? 1f : -1f;   // +1: forward onto the mark from behind it
            Vector3 fwd = new Vector3(0f, 0f, dir);
            float headYaw = dir > 0f ? 0f : 180f;
            float start = Time.time;
            while (Time.time - start < warn)
            {
                if (!rig.Live(d)) { m.Close(); yield break; }
                float dt = Time.deltaTime, t = (Time.time - start) / warn;
                if (t < follow) m.Follow(m.Left, AttackDirector.AimMode.Lead); else m.Lock();
                m.Step();
                rig.Approach(m.at - fwd * run, fwd, headYaw, BossKit.Tide + 22f, 30f, dt, warn - (Time.time - start), 1.3f);
                rig.depth = Mathf.MoveTowards(rig.depth, Mathf.Lerp(CruiseDepth, CruiseDepth * 0.4f, t), 4f * dt);
                rig.pitch = Mathf.MoveTowards(rig.pitch, 0f, 90f * dt);
                rig.roll = Mathf.MoveTowards(rig.roll, 0f, 90f * dt);
                rig.Apply();
                yield return null;
            }
            m.Lock();
            // The leap starts where she really is (no jump) and carries her onto the mark; she faces the way that
            // takes her through the air (the mark and she both drift in with the sea, so that is just toward it).
            Vector3 off = BossMoves.Flat(rig.pos) - m.at;
            float flyYaw = off.sqrMagnitude > 1f ? Mathf.Atan2(-off.x, -off.z) * Mathf.Rad2Deg : headYaw;
            BossMoves.Splash(m.at + off);
            SeaEventDirector.Ripple(m.at + off, radius + 1f, 2.5f, 0.6f);
            BossKit.Cue(AudioManager.SeaCue.MediumSplash, m.at, 0.8f);
            float s = 0f, spin = GameRandom.Encounter.Value < 0.5f ? -1f : 1f;
            while (s < leap)
            {
                if (!rig.Alive) { m.Close(); yield break; }
                s += Time.deltaTime;
                float lt = Mathf.Clamp01(s / leap);
                m.Step();
                rig.pos = m.at + off * (1f - lt);
                rig.depth = CruiseDepth * 0.4f * (1f - lt) + 4f * height * lt * (1f - lt);
                rig.yaw = Mathf.MoveTowardsAngle(rig.yaw, flyYaw, 200f * Time.deltaTime);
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
            float begin = Time.time, start = Time.time, nextBlow = 0.8f, L = rig.length;
            bool arrived = false, spyhop = pitchTo > 30f;
            while ((!arrived || Time.time - start < seconds) && Time.time - begin < seconds + 4f)
            {
                float dt = Time.deltaTime, t = Time.time - begin;
                Vector3 want = new Vector3(Mathf.Clamp(SeaEventDirector.BoatX + side * sideDistance, -BossKit.Lane, BossKit.Lane), 0f,
                                           SeaEventDirector.BoatZ + 4f + (spyhop ? 0f : Mathf.Sin(t * 0.6f) * 1.5f));
                // Standing up in the water she only drifts after you, slowly: an upright whale doesn't skate.
                if (arrived && spyhop) rig.Glide(want, 6f, 5f, dt, false);
                else rig.Glide(want, BossKit.Tide + 20f, 18f, dt, false);
                if (!arrived && (BossMoves.Flat(rig.pos) - want).sqrMagnitude < 36f) { arrived = true; start = Time.time; nextBlow = t + 0.6f; }
                if (!arrived)
                {
                    // Coming in she points where she swims, level and just under, so she arrives already moving.
                    rig.Steer(Mathf.Atan2(rig.WaterVelocity.x, rig.WaterVelocity.z) * Mathf.Rad2Deg, dt);
                    rig.Ease(0f, 0f, spyhop ? -L * 0.16f : depthTo, dt, 0.5f);
                }
                else if (spyhop)
                {
                    // A spyhop: she rises slowly upright, head and eyes out, turns to look at you and sways a little.
                    Vector3 look = BossKit.Boat - BossMoves.Flat(rig.pos);
                    rig.Steer(Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, dt, 0.5f);
                    float a = Time.time - start;
                    rig.Ease(pitchTo + Mathf.Sin(a * 0.9f) * 3f, Mathf.Sin(a * 0.7f) * 3f, depthTo + Mathf.Sin(a * 1.1f) * 0.3f, dt, 0.85f);
                }
                else
                {
                    rig.Steer(0f, dt);
                    rig.Ease(pitchTo, Mathf.Sin(t * 1.2f) * 4f, depthTo, dt, 0.6f);
                }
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
            if (spyhop)
            {
                // She slides back down the way she came up, then tips level under the surface.
                float s = 0f;
                while (s < 0.9f && rig.Alive)
                {
                    float dt = Time.deltaTime;
                    s += dt;
                    rig.EaseDepth(-L * 0.45f, 0.35f, dt);
                    rig.EasePitch(s < 0.4f ? pitchTo : 10f, 0.45f, dt);
                    rig.Apply();
                    yield return null;
                }
            }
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
            foreach (var c in calves) { c.token++; c.escort = true; }
            float start = Time.time;
            while (Time.time - start < 2.5f && rig.Alive)
            {
                rig.Steer(0f, Time.deltaTime);
                Escort(Time.deltaTime);
                rig.Ease(-15f, 0f, -rig.length * 0.6f, Time.deltaTime, 0.7f);
                rig.pos += new Vector3(0f, 0f, (BossKit.Tide + 8f) * Mathf.Clamp01((Time.time - start) / 0.8f) * Time.deltaTime);
                rig.Apply();
                yield return null;
            }
        }
    }

    // ------------------------------------------------------------------ Sunset Channel

    public partial class MantaMatriarch : PuppetBoss
    {
        public override string Title { get { return "The Manta Matriarch"; } }
        public override Color Tint { get { return new Color(1f, 0.7f, 0.45f); } }
        public override int PhaseCount { get { return 3; } }
        protected override GameObject Prefab(EncounterDirector enc) { return enc.manta; }
        protected override float Scale { get { return 3.2f; } }
        protected override float BodyRadius { get { return 6.5f; } }
        protected override Color Glow { get { return new Color(3f, 1.5f, 0.55f); } }
        protected override float CruiseDepth { get { return -1.4f; } }

        const float Radius = 5.2f, LeapTime = 1.5f, LeapHeight = 9f;
        static readonly Color Mark = new Color(2.6f, 1.2f, 0.4f);

        public override string PhaseHint(int phase)
        {
            switch (phase)
            {
                case 0: return "Her shadow follows you. Leave the ring before she lands";
                case 1: return "Her daughters join the hunt";
                default: return "She glides close. Then dodge her breaches";
            }
        }

        public override float PhaseCalm(int phase) { return phase == 0 ? 0.4f : 0.3f; }

        public override IEnumerator Phase(int phase, BossDirector d)
        {
            switch (phase)
            {
                case 0:
                    for (int i = 0; i < 4; i++) yield return Breach(d, Mark, Radius, i < 2 ? 1f : 0.85f, 0.6f, LeapTime, LeapHeight, 0.16f);
                    break;
                case 1:
                {
                    EncounterDirector enc = EncounterDirector.Instance;
                    var daughters = new List<Obstacle>();
                    float side = GameRandom.Encounter.Value < 0.5f ? -1f : 1f;
                    if (enc != null && enc.manta != null)
                        for (int i = 0; i < 3 + Mathf.Min(1, Rage); i++)
                        {
                            float s = i % 2 == 0 ? side : -side;
                            SeaCreature m = d.Minion<SeaCreature>(enc.manta, new Vector3(s * (BossKit.Lane + 4f), 0f, SeaEventDirector.BoatZ + 40f + i * 12f));
                            if (m != null) { m.BeginBreacher(s, 2); daughters.Add(m); }
                        }
                    yield return BossDirector.Pause(2.5f);
                    for (int i = 0; i < 3; i++) { yield return Breach(d, Mark, Radius, 0.9f, 0.6f, LeapTime, LeapHeight, 0.16f); yield return BossDirector.Pause(0.6f); }
                    yield return d.WaitGone(daughters, 12f);
                    break;
                }
                default:
                    yield return Alongside(d, 4.5f, 8.5f, -0.45f, 0f, false);
                    for (int i = 0; i < 3 + Mathf.Min(1, Rage); i++) yield return Breach(d, Mark, Radius, 0.75f, 0.6f, LeapTime, LeapHeight, 0.16f);
                    break;
            }
        }
    }

    // ------------------------------------------------------------------ Orca Strait

    public partial class Frostfin : PuppetBoss
    {
        public override string Title { get { return "Frostfin"; } }
        public override Color Tint { get { return new Color(0.75f, 0.9f, 1f); } }
        public override int PhaseCount { get { return 3; } }
        protected override GameObject Prefab(EncounterDirector enc) { return enc.orcaFemale; }
        protected override float Scale { get { return 2.2f; } }
        protected override Color Glow { get { return new Color(0.85f, 1.35f, 2f); } }
        protected override float BodyRadius { get { return 4.8f; } }
        protected override float CruiseDepth { get { return -1.2f; } }

        static readonly Color Line = SeaEventDirector.Danger, Slap = new Color(2.2f, 2.6f, 3f);
        const float ChargeAhead = 36f, ChargeWidth = 3.2f, ChargeSlant = 7.5f;
        const float ChargeKick = 14f, ChargeTop = 34f, ChargeAccel = 50f;   // m/s, m/s, m/s^2
        const float LungeFrom = 13f, LungeHeight = 1.6f;                      // the last stretch is a leap

        public override string PhaseHint(int phase)
        {
            switch (phase)
            {
                case 0: return "Her pod circles. Step aside when one turns to charge";
                case 1: return "She charges! Leave the line of lights before it turns white";
                default: return "She spyhops beside you. Dodge her tail";
            }
        }

        public override float PhaseCalm(int phase) { return 0.3f; }

        public override IEnumerator Phase(int phase, BossDirector d)
        {
            var pod = new List<Obstacle>();
            switch (phase)
            {
                case 0:
                    BossMoves.Carousel(d, pod, 4 + Mathf.Min(1, Rage), 2);
                    if (pod.Count > 0) BossKit.Cue(AudioManager.SeaCue.OrcaCall, pod[0].transform.position);
                    yield return d.WaitGone(pod, 30f);
                    break;
                case 1:
                {
                    // Straight down the lane, then slanting in from one side, then the other: the last two are quicker.
                    float side = GameRandom.Encounter.Value < 0.5f ? -1f : 1f;
                    float[] slant = { 0f, side * ChargeSlant, 0f, -side * ChargeSlant, side * ChargeSlant * 0.5f };
                    for (int i = 0; i < 5; i++) { yield return Charge(d, i < 2 ? 1f : 0.8f, slant[i]); yield return BossDirector.Pause(0.35f); }
                }
                    break;
                default:
                    yield return Alongside(d, 4.5f, 8.5f, -2.2f, 75f, false);
                    if (Rage > 0) BossMoves.Carousel(d, pod, 1, 1);
                    for (int i = 0; i < 4; i++) yield return TailSlap(d, i < 2 ? 1f : 0.75f, i == 3 && Rage > 0);
                    yield return Sound(d);
                    yield return d.WaitGone(pod, 10f);
                    break;
            }
        }

        protected override void Extras(BossDirector d, EncounterDirector enc) { rig.lean = 1f; }

        // Seconds she needs from the burst to your row (she gathers speed, then holds it).
        static float RunTime { get { float ramp = (ChargeTop - ChargeKick) / ChargeAccel; return ramp + (ChargeAhead - (ChargeTop + ChargeKick) * 0.5f * ramp) / ChargeTop; } }

        static bool SignUp(float secondsLeft, float escape)
        {
            AttackDirector a = AttackDirector.Instance;
            return a != null && secondsLeft <= a.CautionWindow(escape) * 0.7f;   // the ring locks a little after the sign shows
        }

        // A line of lights runs down the lane from her to your row, following your course until the caution
        // sign shows (then it locks white). She sinks to gather herself at its head, bursts down it with her
        // back and fin cutting the water, and the last stretch is a low lunge that crashes down on your row.
        IEnumerator Charge(BossDirector d, float speed, float slant)
        {
            scripted = true;
            float warn = (BossDirector.Telegraph * 0.9f + 0.55f) * speed;
            float run = RunTime;
            float lineX = Mathf.Clamp(SeaEventDirector.AimX(warn + run), -BossKit.Lane + 1f, BossKit.Lane - 1f);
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
                if (!rig.Live(d)) { foreach (var p in dots) d.Props.Kill(p); yield break; }
                float dt = Time.deltaTime, el = Time.time - start, t = el / warn, toImpact = warn - el + run;
                if (!locked && (t >= 0.85f || SignUp(toImpact, ChargeWidth + 0.3f)))
                {
                    locked = true;
                    foreach (var p in dots) d.Props.Recolor(p, new Color(3.2f, 3.2f, 3.4f), 1.8f, 0.4f);
                    BossKit.Cue(AudioManager.SeaCue.OrcaCall, rig.pos, 0.8f);
                }
                if (!locked) lineX = Mathf.MoveTowards(lineX, Mathf.Clamp(SeaEventDirector.AimX(toImpact), -BossKit.Lane + 1f, BossKit.Lane - 1f), 8f * dt);
                for (int k = 0; k < dots.Count; k++)
                {
                    float z = SeaEventDirector.BoatZ - 6f + k * (ChargeAhead + 6f) / (dots.Count - 1);
                    float along = Mathf.Max(0f, z - SeaEventDirector.BoatZ) / ChargeAhead;
                    if (dots[k].Alive) dots[k].t.position = new Vector3(lineX - HeadOffset(lineX, slant) * along, 0.25f + Mathf.Max(0f, Mathf.Sin(k * 0.6f - t * 14f)) * 0.35f * t, z);
                }
                // She swims round to the head of the line (nose first, a turn of her own radius), settles facing
                // down it, and in the last moments sinks a little to gather herself: only the fin shows.
                Vector3 head = new Vector3(lineX - HeadOffset(lineX, slant), 0f, SeaEventDirector.BoatZ + ChargeAhead);
                bool far = (BossMoves.Flat(rig.pos) - head).sqrMagnitude > 64f;
                rig.Glide(head, BossKit.Tide + 24f, 38f, dt, far);
                if (!far) rig.Steer(ChargeYaw(HeadOffset(lineX, slant)), dt, 1.5f);
                rig.thrash = Mathf.Clamp01((t - 0.45f) / 0.4f);   // she gathers herself: the beat quickens
                float sit = rig.pos.z < SeaEventDirector.BoatZ + 14f ? -6f : t > 0.75f ? -1.1f : -0.5f;
                rig.Ease(0f, 0f, sit, dt, 0.4f);
                rig.Apply();
                BossDirector.Warn(new Vector3(lineX, 0f, SeaEventDirector.BoatZ + ChargeAhead * (1f - t)), t, toImpact, Mathf.Max(0f, ChargeWidth - Mathf.Abs(SeaEventDirector.BoatX - lineX)) + 0.3f);
                yield return null;
            }
            foreach (var p in dots) d.Props.Kill(p);
            BossKit.Cue(AudioManager.SeaCue.OrcaCall, rig.pos, 1.1f);
            BossMoves.Splash(rig.pos);
            SeaEventDirector.Ripple(BossMoves.Flat(rig.pos), 3f, 2f, 0.6f);

            // The run. Her height follows one smooth path and her nose follows that path (pitch = the angle she
            // is really moving at through the water), so she porpoises in long low arcs, back rolling out and
            // under, then rises into a low lunge that comes down on your row, and dives past you.
            float lean = rig.lean;
            rig.lean = 0f;   // (the run is posed by hand)
            rig.thrash = 1f;
            float L = rig.length, wave = L * 2f;
            float slantNow = HeadOffset(lineX, slant), runYaw = ChargeYaw(slantNow);
            float rel = ChargeAhead, v = ChargeKick, s = 0f, nextWake = 0f, arc = 0f, lungeFrom = float.NaN, crouch = rig.depth;
            bool passed = false, launched = false;
            while (rel > -10f)
            {
                if (!rig.Alive) { rig.lean = lean; yield break; }
                float dt = Time.deltaTime;
                s += dt;
                v = Mathf.Min(ChargeTop, v + ChargeAccel * dt);
                float step = v * dt;
                rel -= step;
                float wantDepth, ease;
                if (rel > LungeFrom)
                {
                    // Flat out: up from her crouch into long shallow arcs, one every two body lengths.
                    arc += step / wave * 2f * Mathf.PI;
                    float up = Mathf.SmoothStep(0f, 1f, s / 0.5f);
                    wantDepth = Mathf.Lerp(crouch, -0.75f + 0.45f * Mathf.Sin(arc), up);
                    ease = 0.08f;
                }
                else if (rel > 0f)
                {
                    // The lunge: a low arc out of the water that comes down on your row.
                    if (!launched)
                    {
                        launched = true;
                        lungeFrom = rig.depth;
                        BossMoves.Splash(BossMoves.Flat(rig.pos));
                        BossKit.Cue(AudioManager.SeaCue.MediumSplash, rig.pos, 0.8f);
                    }
                    float u = 1f - rel / LungeFrom;
                    wantDepth = Mathf.Lerp(lungeFrom, -0.5f, u) + 4f * LungeHeight * u * (1f - u);
                    ease = 0.05f;
                }
                else
                {
                    // Back under past you, nose down.
                    wantDepth = -L * 0.3f;
                    ease = 0.3f;
                }
                float was = rig.depth;
                rig.EaseDepth(wantDepth, ease, dt);
                float rise = (rig.depth - was) / Mathf.Max(dt, 1e-4f);
                float through = Mathf.Max(4f, v - BossKit.Tide);
                rig.EasePitch(Mathf.Clamp(Mathf.Atan2(rise, through) * Mathf.Rad2Deg, -30f, 30f), 0.08f, dt);
                rig.pos = rig.Settle(new Vector3(lineX - slantNow * (rel / ChargeAhead), 0f, SeaEventDirector.BoatZ + rel), dt);
                rig.yaw = Mathf.MoveTowardsAngle(rig.yaw, runYaw, 120f * dt);
                rig.roll = Mathf.Sin(arc * 0.5f) * 2.5f;
                rig.Apply();
                if (rel > 0f && rig.depth > -1.4f && Time.time >= nextWake)
                {
                    // The bow wave: water thrown up off her head (the wake behind her comes from SwimWake).
                    nextWake = Time.time + 0.09f;
                    Vector3 head = rig.pos + rig.Forward * (L * 0.4f);
                    head.y = BossDirector.Water(head);
                    SplashFx.Play(head, 0.5f, 4f, false);
                }
                if (!passed)
                {
                    float escape = Mathf.Max(0f, ChargeWidth - Mathf.Abs(SeaEventDirector.BoatX - lineX)) + 0.3f;
                    BossDirector.Warn(new Vector3(lineX, 0f, SeaEventDirector.BoatZ), 1f, Mathf.Max(0f, rel) / v, escape);
                }
                if (!passed && rel <= 0f)
                {
                    passed = true;
                    Vector3 hitAt = new Vector3(lineX, 0f, SeaEventDirector.BoatZ);
                    BossMoves.Splash(hitAt);
                    BossMoves.Splash(hitAt + new Vector3(0f, 0f, -2f));
                    SeaEventDirector.Ripple(hitAt, 5f, 3f, 0.9f);
                    BossKit.Cue(AudioManager.SeaCue.BigSplash, rig.pos, 0.9f);
                    BossMoves.Rumble(0.25f);
                    if (rig.Live(d) && Mathf.Abs(SeaEventDirector.BoatX - lineX) < ChargeWidth) d.StrikeAt(BossKit.Boat, 1f, 0.17f);
                    else BossKit.Orb(new Vector3(lineX, 0f, SeaEventDirector.BoatZ + 10f));
                }
                yield return null;
            }
            rig.lean = lean;
            rig.thrash = 0f;
            yield return Sound(d);
        }

        // How far to the side of the line's end she starts it (the line slants in from there), kept inside the lane.
        static float HeadOffset(float lineX, float slant)
        {
            return lineX - Mathf.Clamp(lineX - slant, -BossKit.Lane - 3f, BossKit.Lane + 3f);
        }

        static float ChargeYaw(float slant) { return Mathf.Atan2(slant, -ChargeAhead) * Mathf.Rad2Deg; }

        // She lies beside the mark, head down, her tail rising high over it; when the mark reaches you the tail
        // comes down on it.
        IEnumerator TailSlap(BossDirector d, float speed, bool twice = false)
        {
            yield return SlapOnce(d, speed);
            if (twice && rig.Live(d)) yield return SlapOnce(d, 0.6f);
        }

        IEnumerator SlapOnce(BossDirector d, float speed)
        {
            scripted = true;
            const float Radius = 4.2f, Whip = 0.32f;
            float L = rig.length;
            float warn = Mathf.Max(Whip + 0.6f, (BossDirector.Telegraph * 0.9f + 0.55f) * speed);
            var m = new BossMoves.Mark(d, SeaEventDirector.AimX(warn), Radius, Radius, Slap, warn);
            float side = m.at.x > 0f ? -1f : 1f;   // she lies toward the middle of the lane
            float yaw = side > 0f ? 90f : -90f;    // head away from the mark, tail over it
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            // She turns about her head: it stays put under the water while her tail rises and comes down on the mark.
            float headAhead = L * 0.3f, reach = L * 0.75f, headDepth = -L * 0.12f;
            float lean = rig.lean;
            rig.lean = 0f;
            float start = Time.time;
            bool tipping = false;
            // (The windup ends as the whip starts, so the flukes land on your row right as the mark reaches it.)
            while (Time.time - start < warn - Whip)
            {
                if (!rig.Live(d)) { m.Close(); rig.lean = lean; yield break; }
                float dt = Time.deltaTime, t = (Time.time - start) / warn;
                // The ring follows your course until the caution sign shows, then it locks.
                if (t < 0.75f && !SignUp(m.Left + 0.22f, Radius + 0.2f)) m.Follow(m.Left, AttackDirector.AimMode.Lead); else m.Lock();
                m.Step();
                Vector3 head = m.at + fwd * reach, centre = head - fwd * headAhead;
                if (!tipping)
                {
                    // She swims to the spot nose first, level and just under, and turns broadside to the lane.
                    bool far = (BossMoves.Flat(rig.pos) - centre).sqrMagnitude > L * L * 0.25f;
                    rig.Glide(centre, BossKit.Tide + 24f, 34f, dt, far);
                    if (!far) rig.Steer(yaw, dt, 1.6f);
                    rig.Ease(0f, 0f, headDepth, dt, 0.3f);
                    tipping = t > 0.55f || (!far && t > 0.25f && Mathf.Abs(Mathf.DeltaAngle(rig.yaw, yaw)) < 20f);
                }
                else
                {
                    // Head down, her tail lifts high over the mark and sways there, cocked.
                    rig.Steer(yaw, dt, 1.6f);
                    rig.EasePitch(-58f + Mathf.Sin(Time.time * 2.1f) * 3f, 0.4f, dt);
                    rig.roll = Mathf.Lerp(rig.roll, Mathf.Sin(Time.time * 1.7f) * 3f, 1f - Mathf.Exp(-4f * dt));
                    rig.pos = rig.Settle(rig.About(head, headDepth, headAhead), dt);
                }
                rig.Apply();
                yield return null;
            }
            // The slap: the tail whips down about her head, slow at first and fastest as it hits.
            float s = 0f, from = rig.pitch;
            Vector3 c = m.at, pivot = c + fwd * reach;
            while (s < Whip)
            {
                if (!rig.Alive) { m.Close(); rig.lean = lean; yield break; }
                float dt = Time.deltaTime;
                s += dt;
                c.z -= BossKit.Tide * dt; pivot.z -= BossKit.Tide * dt;
                float k = Mathf.Clamp01(s / Whip);
                rig.pitch = Mathf.Lerp(from, 4f, k * k * k);
                rig.yaw = Mathf.MoveTowardsAngle(rig.yaw, yaw, 90f * dt);
                rig.pos = rig.Settle(rig.About(pivot, headDepth, headAhead), dt);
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
            // She lies flat a moment with the water still in her, then kicks off to keep pace again.
            float rest = 0.45f * BossDirector.Tempo, r = 0f;
            while (r < rest && rig.Alive)
            {
                float dt = Time.deltaTime;
                r += dt;
                rig.pos.z -= BossKit.Tide * (1f - Mathf.SmoothStep(0f, 1f, r / rest)) * dt;
                rig.Ease(-4f, 0f, -L * 0.15f, dt, 0.3f);
                rig.Apply();
                yield return null;
            }
            rig.lean = lean;
        }
    }

    // ------------------------------------------------------------------ Storm Reach

    public partial class StormSinger : PuppetBoss
    {
        public override string Title { get { return "The Storm Singer"; } }
        public override Color Tint { get { return new Color(0.65f, 0.8f, 1f); } }
        public override int PhaseCount { get { return 3; } }
        protected override GameObject Prefab(EncounterDirector enc) { return enc.humpback; }
        protected override float Scale { get { return 1.75f; } }
        protected override Color Glow { get { return new Color(1.1f, 1.7f, 3.6f); } }
        protected override float BodyRadius { get { return 8f; } }
        protected override float CruiseDepth { get { return -3f; } }

        static readonly Color Mark = new Color(1.4f, 1.8f, 2.6f), Back = new Color(1.2f, 2.4f, 3.2f), Bolt = new Color(2.2f, 2.4f, 3.2f), NetGlow = new Color(1.2f, 3.2f, 3.8f);

        BossMoves.Rig calfA, calfB;

        protected override void Extras(BossDirector d, EncounterDirector enc)
        {
            Color glow = new Color(0.9f, 1.5f, 3.2f);
            calfA = Calf(d, enc.humpback, 0.9f, glow);
            calfB = Calf(d, enc.humpback, 0.9f, glow);
        }

        public override string PhaseHint(int phase)
        {
            switch (phase)
            {
                case 0: return "Her calves surface. Steer round their backs";
                case 1: return "She breaches! Get out of her shadow before she lands";
                default: return "She sings at the surface. Flee the great net";
            }
        }

        public override float PhaseCalm(int phase) { return 0.3f; }

        static float RollWarn { get { return BossDirector.Telegraph * 1.1f + 0.75f; } }
        static float LeapWarn { get { return BossDirector.Telegraph * 1.0f + 0.65f; } }

        public override IEnumerator Phase(int phase, BossDirector d)
        {
            switch (phase)
            {
                case 0:
                    BossKit.Cue(AudioManager.SeaCue.WhaleSong, rig.pos, 1f);
                    yield return Calves(d, false);
                    if (Rage > 0) { yield return BossDirector.Pause(0.5f); yield return BossMoves.BackPair(d, calfA, calfB, Back, 0.14f, RollWarn); }
                    yield return BossDirector.Pause(1.5f);
                    break;
                case 1:
                    for (int i = 0; i < 4; i++)
                    {
                        float g = 1f + 0.1f * i + 0.15f * Rage;
                        // From the second breach a bolt follows, landing just after her, where you'd dodge to.
                        if (i > 0) d.StartCoroutine(Lightning(d, LeapWarn + BossMoves.FlightTime(rig.length, g) + 0.7f));
                        yield return Leap(d, Mark, 0.18f, LeapWarn, g, i >= 2 ? AttackDirector.AimMode.Read : AttackDirector.AimMode.Lead);
                        yield return BossDirector.Pause(0.4f);
                    }
                    break;
                default:
                    yield return Alongside(d, 4.5f, 10.5f, -2.2f, 0f, true);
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
            yield return BossDirector.Pause(0.4f);
            yield return BossMoves.BackRoll(d, calfB, Back, 0.14f, SeaEventDirector.AimX(warn + T * 0.5f, AttackDirector.AimMode.Read), warn, -dir, false);
            yield return BossDirector.Pause(0.5f);
            yield return BossMoves.BackPair(d, calfA, calfB, Back, 0.14f, warn);
            yield return BossDirector.Pause(0.4f);
            yield return BossMoves.BackRoll(d, calfB, Back, 0.14f, SeaEventDirector.AimX(warn + T * 0.5f), warn, dir, false);
        }

        // A bolt from the storm that lands 'landIn' seconds from now, aimed where you'd dodge to.
        IEnumerator Lightning(BossDirector d, float landIn)
        {
            System.Func<bool> live = () => d.Current == this && d.Calm < 1f;
            float warn = BossDirector.Telegraph * 1.2f + 0.6f;
            yield return BossDirector.Pause(Mathf.Max(0.2f, landIn - warn));
            if (!live()) yield break;
            yield return SeaEventDirector.Slam(d.Props, SeaEventDirector.AimX(warn, AttackDirector.AimMode.Read), 3f, Bolt, warn, d.Hit(0.12f), live);
            if (live() && SkyController.Instance != null) SkyController.Instance.TriggerLightning(1f);
        }

        // One great net closes around your row; she lunges up through the middle of it and falls back on her side.
        IEnumerator GreatNet(BossDirector d)
        {
            scripted = true;
            const float Radius = 8f, Up = 1.3f, Fall = 1.5f;
            float L = rig.length;
            float warn = BossDirector.Telegraph * 1.6f + 1.4f;
            var m = new BossMoves.Mark(d, SeaEventDirector.AimX(warn), Radius, Radius, NetGlow, warn + 0.25f);
            BossKit.Cue(AudioManager.SeaCue.BubbleNet, BossKit.Boat, 1f);
            float start = Time.time, nextRipple = 0f;
            while (Time.time - start < warn)
            {
                if (!rig.Live(d)) { m.Close(); yield break; }
                float dt = Time.deltaTime, t = (Time.time - start) / warn;
                if (!m.Locked && !BossMoves.SignUp(m.Left + 0.3f, Radius + 0.3f)) m.Follow(m.Left, AttackDirector.AimMode.Lead, 11f); else m.Lock();
                m.Step();
                rig.Glide(m.at, BossKit.Tide + 20f, 28f, dt, true);
                rig.Steer(rig.yaw, dt);
                rig.depth = Mathf.MoveTowards(rig.depth, -L * 0.62f, L * 0.5f * dt);   // (snout just under the net)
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
            float s = 0f, spin = GameRandom.Encounter.Value < 0.5f ? -1f : 1f, from = rig.depth;
            bool struck = false, landed = false;
            while (s < Up + Fall)
            {
                if (!rig.Alive) { m.Close(); yield break; }
                float dt = Time.deltaTime;
                s += dt;
                if (!struck) { m.Step(); c = m.at; } else c.z -= BossKit.Tide * dt;
                if (s < Up)
                {
                    rig.pos = rig.Settle(c, Time.deltaTime);
                    // Bursting out and slowing to the top (no pop to a dead stop).
                    float u = s / Up;
                    rig.depth = Mathf.Lerp(from, L * 0.15f, 1f - (1f - u) * (1f - u));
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

    public partial class StarWhale : PuppetBoss
    {
        public override string Title { get { return "The Star Whale"; } }
        public override Color Tint { get { return new Color(0.55f, 1f, 0.8f); } }
        public override int PhaseCount { get { return 3; } }
        protected override GameObject Prefab(EncounterDirector enc) { return enc.humpback; }
        protected override float Scale { get { return 2.3f; } }
        protected override Color Glow { get { return new Color(0.7f, 3.4f, 2.2f); } }
        protected override float BodyRadius { get { return 9.5f; } }
        protected override float CruiseDepth { get { return -3.5f; } }

        static readonly Color Star = new Color(1.6f, 2.6f, 2f), Rise = new Color(1.4f, 2.6f, 2.2f), Back = new Color(1.2f, 2.8f, 2.6f);

        BossMoves.Rig calfA, calfB;

        protected override void Extras(BossDirector d, EncounterDirector enc)
        {
            Color glow = new Color(0.6f, 2.8f, 2.4f);
            calfA = Calf(d, enc.humpback, 0.95f, glow);
            calfB = Calf(d, enc.humpback, 0.95f, glow);
        }

        public override string PhaseHint(int phase)
        {
            switch (phase)
            {
                case 0: return "She sings the stars down. Find the gap in each row";
                case 1: return "Her pod surfaces around you. Steer round their backs";
                default: return "She breaches on you. Leave her shadow";
            }
        }

        public override float PhaseCalm(int phase) { return phase == 0 ? 0.25f : 0.3f; }

        static float RollWarn { get { return BossDirector.Telegraph * 1.1f + 0.75f; } }
        static float LeapWarn { get { return BossDirector.Telegraph * 1.0f + 0.65f; } }

        public override IEnumerator Phase(int phase, BossDirector d)
        {
            switch (phase)
            {
                case 0:
                    BossKit.Cue(AudioManager.SeaCue.WhaleSong, rig.pos, 1f);
                    for (int row = 0; row < 5 + Mathf.Min(1, Rage); row++) yield return Starfall(d, row);
                    yield return BossDirector.Pause(1.5f);
                    break;
                case 1:
                {
                    float T = BossMoves.RollTime(calfA.length);
                    float dir = SeaEventDirector.BoatX > 0f ? -1f : 1f;
                    yield return BossMoves.BackRoll(d, calfA, Back, 0.15f, SeaEventDirector.AimX(RollWarn + T * 0.5f), RollWarn, dir, false);
                    yield return BossDirector.Pause(0.3f);
                    yield return BossMoves.SkyBreach(d, calfB, Rise, 0.16f, LeapWarn, 1.1f, AttackDirector.AimMode.Lead);
                    calfB.escort = true;
                    yield return BossDirector.Pause(0.3f);
                    yield return Surface(d, Back, 0.18f, RollWarn + 0.6f);
                    yield return BossDirector.Pause(0.3f);
                    yield return BossMoves.BackPair(d, calfA, calfB, Back, 0.15f, RollWarn);
                    if (Rage > 0)
                    {
                        yield return BossDirector.Pause(0.3f);
                        yield return BossMoves.SkyBreach(d, calfA, Rise, 0.16f, LeapWarn, 1.25f, AttackDirector.AimMode.Read);
                        calfA.escort = true;
                    }
                    yield return BossDirector.Pause(1f);
                    break;
                }
                default:
                    yield return Leap(d, Rise, 0.2f, LeapWarn, 1f, AttackDirector.AimMode.Lead);
                    yield return Leap(d, Rise, 0.2f, LeapWarn, 1.12f, BossMoves.PickAim());
                    yield return Alongside(d, 4.5f, 12f, -2.6f, 0f, true);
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

        // A row of stars marked across the lane drifts in to your row; each star hangs above its mark and drops in the
        // last moments, onto every mark but the gap. Every other row lands as a sweep from one side. Sail into a mark and
        // its star drops at once, so the row can't be driven through.
        IEnumerator Starfall(BossDirector d, int row)
        {
            const float Radius = 2.4f;
            float warn = BossDirector.Telegraph * 1.1f + 0.7f;
            float gapWidth = row < 2 ? 7.5f : 6.2f;
            float gap = Mathf.Clamp(SeaEventDirector.AimX(warn) + GameRandom.Encounter.Range(-9f, 9f), -BossKit.Lane + gapWidth * 0.5f, BossKit.Lane - gapWidth * 0.5f);
            System.Func<bool> live = () => d.Current == this && d.Calm < 1f;
            bool sweep = row % 2 == 1;
            SeaEventDirector.StarRow(d.Props, gap, gapWidth, Radius, Star, warn, sweep ? 0.07f : 0f, GameRandom.Encounter.Value < 0.5f ? 1f : -1f, d.Hit(0.14f), live);
            BossKit.Orb(new Vector3(gap, 0f, SeaEventDirector.BoatZ + BossKit.Tide * warn + 3f));
            yield return BossDirector.Pause(warn * 0.6f + 0.55f);
        }
    }
}
