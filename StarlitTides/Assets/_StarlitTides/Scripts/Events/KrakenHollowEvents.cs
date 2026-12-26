// Kraken Hollow's sea events (docs/zone7-kraken-hollow.md §7). A deck of three; two run per visit.
//
//   ArgonautDrift  a gift. Argonauts (little octopuses in paper-thin shells) come up to the surface
//                  in loose flotillas, each carrying a pearl of light in its shell's mouth: brush past
//                  to take it. Now and then one swims alongside the boat for a while and hands its
//                  pearl over. Nothing strikes at you; the zone's beautiful moment.
//   InkTide        the Kraken's ink spreads over the sea. The moon goes out and a violet murk closes
//                  in, and only living light shows. Den arms strike from the dark, seen by their red
//                  paths alone. Every orb gives double light while it lasts.
//   TheWatcher     a vast eye opens on the horizon, and its gaze sweeps the lane: a soft shaft of light
//                  in the air (no disc on the water). Linger in it for more than 0.8 s and an arm
//                  strikes where you are, its path locked from the start. Later the second eye opens
//                  too. Slip through the dark between the beams. The eye closes after 25 s.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class ArgonautDrift : SeaEvent
    {
        public override string Title { get { return "Argonaut Drift"; } }
        public override Prize Prize { get { return Prize.Pearl; } }
        public override string Hint { get { return "Argonauts carry pearls of light. Brush past to take them"; } }
        public override Color Tint { get { return new Color(1f, 0.9f, 0.72f); } }
        public override bool SeaLashes { get { return false; } }   // a gift: nothing strikes
        const int Full = 10;
        public override string Progress(SeaEventDirector d) { return Mathf.Min(taken, Full) + " / " + Full + " pearls of light"; }

        readonly List<ArgonautDrifter> argonauts = new List<ArgonautDrifter>();
        readonly HashSet<Orb> pearls = new HashSet<Orb>();
        int taken;
        bool listening;

        public override IEnumerator Run(SeaEventDirector d)
        {
            Orb.OnCollected += Count;
            listening = true;
            float start = Time.time, next = 0.3f, nextRide = 5f;
            int riders = 0;
            while (Time.time - start < 22f)
            {
                float t = Time.time - start;
                if (t >= next) { Flotilla(d); next = t + GameRandom.Encounter.Range(3.2f, 4.4f); }
                if (t >= nextRide && riders < 3) { riders++; Rider(); nextRide = t + 6.5f; }
                yield return null;
            }
            yield return SeaEventDirector.Wait(3f);
            if (taken >= Full) d.WinPrize();
            if (taken > 0)
                SeaEventDirector.Pay(Mathf.Clamp01(taken / (float)Full), 0.15f, 1200f, SeaEventDirector.EventXp,
                                     "<color=#FFE6B8>" + taken + (taken == 1 ? " argonaut pearl" : " argonaut pearls") + "</color>");
        }

        // A loose flotilla drifting in, each argonaut holding a pearl.
        void Flotilla(SeaEventDirector d)
        {
            int n = GameRandom.Encounter.Range(4, 8);
            float lane = SeaEventDirector.OrbLane;
            float cx = GameRandom.Encounter.Range(-lane + 3f, lane - 3f);
            float drift = GameRandom.Encounter.Range(-0.45f, 0.45f);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = new Vector3(cx + GameRandom.Encounter.Range(-3.2f, 3.2f), 0f, SeaEventDirector.SpawnZ + GameRandom.Encounter.Range(0f, 10f));
                Orb orb = d.SpawnOrb(p, 1.4f);
                if (orb == null) continue;
                pearls.Add(orb);
                ArgonautDrifter a = ArgonautDrifter.Spawn(orb.transform.position);
                if (a == null) continue;
                a.Carry(orb, drift);
                argonauts.Add(a);
            }
        }

        // One swims up beside the boat, keeps it company, then hands over its pearl.
        void Rider()
        {
            float side = SeaEventDirector.BoatX > 0f ? -1f : 1f;
            ArgonautDrifter a = ArgonautDrifter.Spawn(new Vector3(SeaEventDirector.BoatX + side * 2.4f, 0f, SeaEventDirector.BoatZ + 32f));
            if (a == null) return;
            a.Ride(side, 5.5f);
            argonauts.Add(a);
        }

        void Count(Orb orb)
        {
            if (orb != null && pearls.Remove(orb)) taken++;
        }

        public override void Cleanup(SeaEventDirector d)
        {
            if (listening) { Orb.OnCollected -= Count; listening = false; }
            pearls.Clear();
            foreach (ArgonautDrifter a in argonauts) if (a != null && a.isActiveAndEnabled) a.Sink();
            argonauts.Clear();
        }
    }

    public class InkTide : SeaEvent
    {
        public override string Title { get { return "Ink Tide"; } }
        public override Prize Prize { get { return Prize.Card; } }
        public override string Hint { get { return "Ink hides the sea. Watch for the red paths. Every orb gives double light"; } }
        public override Color Tint { get { return new Color(0.78f, 0.6f, 1f); } }

        static readonly Color InkFog = new Color(0.07f, 0.025f, 0.13f);
        readonly List<Octopus> dens = new List<Octopus>();
        Color fogWas;
        bool listening, fogSet;

        public override IEnumerator Run(SeaEventDirector d)
        {
            SkyController sky = SkyController.Instance;
            if (sky != null) { fogWas = sky.eventFogColor; sky.eventFogColor = InkFog; fogSet = true; }
            Orb.OnCollected += Double;
            listening = true;
            OctopusCreatures.Prewarm();
            float start = Time.time, fall = 5f, hold = 18f, rise = 3f;
            int strikes = Mathf.Clamp(AttackDirector.Instance != null ? AttackDirector.Instance.StrikesPerHunter : 2, 2, 3);
            // Den arms come out of the dark, staggered; a third further on.
            float[] denAt = AttackDirector.Heat > 0.6f || AttackDirector.Voyages > 0 ? new[] { 2.5f, 5f, 9f } : new[] { 2.5f, 5.5f };
            int nextDen = 0;
            while (Time.time - start < fall + hold + rise)
            {
                float t = Time.time - start;
                float dark = t < fall ? t / fall : t < fall + hold ? 1f : 1f - (t - fall - hold) / rise;
                dark = Mathf.SmoothStep(0f, 1f, dark);
                if (sky != null) { sky.eventDim = dark; sky.eventFog = dark * 0.75f; }
                LightVision.EventDarkness = dark * 0.45f;
                if (nextDen < denAt.Length && t >= denAt[nextDen])
                {
                    nextDen++;
                    Octopus o = OctopusCreatures.Spawn(Octopus.Kind.Reacher, new Vector3(0f, 0f, SeaEventDirector.SpawnZ));
                    if (o != null) { o.BeginReacher(strikes, 0.2f); dens.Add(o); }
                }
                yield return null;
            }
            yield return SeaEventDirector.Wait(1.5f);
            d.PaySurvived(0.18f, 1200f, "Through the ink untouched");
        }

        static void Double(Orb orb)
        {
            if (orb == null) return;
            GameManager game = GameManager.Instance;
            if (game != null && game.lightMeter != null) game.lightMeter.Add(orb.lightValue);
        }

        public override void Cleanup(SeaEventDirector d)
        {
            if (listening) { Orb.OnCollected -= Double; listening = false; }
            SkyController sky = SkyController.Instance;
            if (sky != null)
            {
                sky.eventDim = 0f; sky.eventFog = 0f;
                if (fogSet) sky.eventFogColor = fogWas;
            }
            fogSet = false;
            LightVision.EventDarkness = 0f;
            Vector3 from = BoatController.Instance != null ? BoatController.Instance.transform.position : Vector3.zero;
            foreach (Octopus o in dens) if (o != null && o.isActiveAndEnabled && o.kind == Octopus.Kind.Reacher) o.SendAway(from);
            dens.Clear();
        }
    }

    public class TheWatcher : SeaEvent
    {
        public override string Title { get { return "The Watcher"; } }
        public override Prize Prize { get { return Prize.Card; } }
        public override string Hint { get { return "Stay out of its gaze. Linger and an arm strikes"; } }
        public override Color Tint { get { return new Color(1f, 0.82f, 0.5f); } }

        const float Duration = 25f, Dwell = 0.8f, GazeHalf = 2.4f, Distance = 175f, EyeAbove = 9f, Scale = 5.5f;
        static readonly Color ShaftColor = new Color(0.1f, 0.085f, 0.045f), PoolColor = new Color(0.24f, 0.21f, 0.1f),
                              EyeColor = new Color(1.4f, 1.1f, 0.4f);
        static readonly int LidId = Shader.PropertyToID("_EyeLid"), ColorId = Shader.PropertyToID("_Color");

        // Built once, kept hidden between visits: the Kraken's head side-on, sunk to just below its eye.
        static Transform root;
        static Renderer eye;
        static Renderer eyeGlow;
        static Renderer[] shafts = new Renderer[0], pools = new Renderer[0];
        static float eyeHeight;   // the eye's height above the root
        static MaterialPropertyBlock block;

        readonly List<Octopus> arms = new List<Octopus>();

        static void Build()
        {
            if (root != null) return;
            AbilitySystem kit = AbilitySystem.Instance;
            if (kit == null) return;
            root = new GameObject("The Watcher").transform;
            Renderer[] found;
            OctopusKit.BuildHead(OctopusKit.KrakenSpec(), root, out found);
            eye = found != null && found.Length > 0 ? found[0] : null;
            root.localScale = Vector3.one * Scale;
            if (eye != null)
            {
                // Turn it side-on, so one vast eye looks straight down the lane at the boat.
                Vector3 n = eye.transform.parent != null ? eye.transform.parent.forward : eye.transform.forward;
                n.y = 0f;
                if (n.sqrMagnitude > 0.001f) root.rotation = Quaternion.Euler(0f, Vector3.SignedAngle(n, Vector3.back, Vector3.up), 0f);
                eyeHeight = eye.transform.position.y - root.position.y;
                // A soft glow round it (on the root, so its size is in metres, whatever the eye's own scale).
                GameObject g = kit.Shape("Watcher Eye Glow", kit.Glow(EyeColor, 0.7f, 1f, 0f, 0f, 0.2f));
                g.transform.SetParent(root, true);
                g.transform.position = eye.transform.position + Vector3.back * 3f;
                g.transform.localScale = Vector3.one * (12f / Scale);
                g.SetActive(true);
                eyeGlow = g.GetComponent<Renderer>();
            }
            else eyeHeight = 10f * Scale;
            shafts = new Renderer[2]; pools = new Renderer[2];
            for (int i = 0; i < 2; i++)
            {
                // The gaze: a faint shaft from the eye, fading out as it nears you, and a soft pool of light in
                // the air over the water where it falls (never touching the water).
                GameObject s = kit.Shape("Watcher Gaze", kit.Glow(ShaftColor, 0.5f, 0.3f, 0f, 1f, 0.1f), true);
                s.transform.SetParent(null, false);
                s.SetActive(false);
                shafts[i] = s.GetComponent<Renderer>();
                GameObject p = kit.Shape("Watcher Gaze Pool", kit.Glow(PoolColor, 0.35f, 0.6f, 0f, 0f, 0.25f));
                p.transform.SetParent(null, false);
                p.SetActive(false);
                pools[i] = p.GetComponent<Renderer>();
            }
            root.gameObject.SetActive(false);
        }

        static void SetLid(float lid)
        {
            if (block == null) block = new MaterialPropertyBlock();
            if (eye != null)
            {
                eye.GetPropertyBlock(block);
                block.SetFloat(LidId, lid);
                eye.SetPropertyBlock(block);
            }
            if (eyeGlow != null) eyeGlow.sharedMaterial.SetColor(ColorId, EyeColor * (1f - lid));
        }

        static float Water(Vector3 p) { return OceanController.Instance != null ? OceanController.Instance.GetWaterHeight(p) : 0f; }

        static void Show(Renderer r, bool on) { if (r != null && r.gameObject.activeSelf != on) r.gameObject.SetActive(on); }

        public override IEnumerator Run(SeaEventDirector d)
        {
            Build();
            if (root == null) yield break;
            OctopusCreatures.Prewarm();
            root.gameObject.SetActive(true);
            SetLid(1f);
            float start = Time.time, dwell = 0f, rest = 0f;
            float lane = SeaEventDirector.Lane * 0.85f;
            float[] phase = { GameRandom.Encounter.Range(0f, 6.28f), 0f };
            bool second = false, opened = false;
            while (Time.time - start < Duration + 2f)
            {
                float t = Time.time - start, dt = Time.deltaTime;
                // Rises out of the dark on the horizon, and sinks again at the end.
                float up = t < 3f ? Mathf.SmoothStep(0f, 1f, t / 3f) : t > Duration ? 1f - Mathf.SmoothStep(0f, 1f, (t - Duration) / 2f) : 1f;
                Vector3 at = new Vector3(0f, 0f, SeaEventDirector.BoatZ + Distance);
                at.y = Water(at) - eyeHeight + EyeAbove - (1f - up) * (eyeHeight + 12f);
                root.position = at;
                // The eye opens once it is up, and closes before it sinks.
                float lid = t < 2.2f ? 1f : t < 3.4f ? 1f - (t - 2.2f) / 1.2f : t > Duration - 1f ? Mathf.Clamp01(t - (Duration - 1f)) : 0f;
                SetLid(lid);
                if (!opened && t > 2.2f)
                {
                    opened = true;
                    if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.EyeOpen, at, 1.4f);
                }
                float gaze = 1f - lid;
                if (!second && t > 11f) { second = true; phase[1] = phase[0] + Mathf.PI; }
                // Each gaze sweeps the lane, quicker as it goes, and slows down when it finds you (it has noticed).
                float speed = Mathf.Lerp(0.55f, 0.95f, Mathf.Clamp01(t / Duration));
                bool inside = false;
                Color warm = Color.Lerp(Color.white, SeaEventDirector.Danger * 0.5f, Mathf.Clamp01(dwell / Dwell));
                for (int i = 0; i < 2; i++)
                {
                    bool on = gaze > 0.02f && (i == 0 || second);
                    Show(shafts[i], on); Show(pools[i], on);
                    if (!on || shafts[i] == null || pools[i] == null) continue;
                    float x = lane * Mathf.Sin(phase[i]);
                    bool here = gaze > 0.5f && Mathf.Abs(SeaEventDirector.BoatX - x) < GazeHalf;
                    inside |= here;
                    phase[i] += speed * (here ? 0.35f : 1f) * dt;
                    Vector3 from = eye != null ? eye.transform.position : root.position + Vector3.up * eyeHeight;
                    Vector3 to = new Vector3(x, 4.2f, SeaEventDirector.BoatZ + 1f);
                    Vector3 dir = from - to;
                    Transform s = shafts[i].transform;
                    s.position = to;
                    s.rotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
                    s.localScale = new Vector3(0.45f, dir.magnitude, 0.45f);
                    Transform p = pools[i].transform;
                    p.position = new Vector3(x, Water(to) + 4.6f, SeaEventDirector.BoatZ + 1f);
                    p.localScale = new Vector3(GazeHalf, 2.9f, GazeHalf * 1.4f);
                    // Lingering in it warms the light toward red.
                    shafts[i].sharedMaterial.SetColor(ColorId, new Color(ShaftColor.r * warm.r, ShaftColor.g * warm.g, ShaftColor.b * warm.b) * gaze);
                    pools[i].sharedMaterial.SetColor(ColorId, new Color(PoolColor.r * warm.r, PoolColor.g * warm.g, PoolColor.b * warm.b) * gaze);
                }
                // At 0.8 s in its gaze an arm strikes where you are.
                if (rest > 0f) rest -= dt;
                else if (inside) dwell += dt;
                else dwell = Mathf.Max(0f, dwell - dt * 2f);
                GameManager game = GameManager.Instance;
                if (dwell >= Dwell && game != null && game.IsPlaying)
                {
                    dwell = 0f; rest = 1.4f;
                    float bx = SeaEventDirector.BoatX;
                    Octopus o = OctopusCreatures.Spawn(Octopus.Kind.Reacher, new Vector3(bx, 0f, SeaEventDirector.SpawnZ));
                    if (o != null) { o.BeginStrikeAt(bx); arms.Add(o); }
                    if (HudView.Instance != null) HudView.Instance.Popup("<color=#FF6A50>IT SEES YOU</color>");
                }
                yield return null;
            }
            Hide();
            yield return SeaEventDirector.Wait(2f);
            d.PaySurvived(0.18f, 1200f, "Unseen by the Watcher");
        }

        static void Hide()
        {
            if (root != null) root.gameObject.SetActive(false);
            for (int i = 0; i < shafts.Length; i++) { Show(shafts[i], false); Show(pools[i], false); }
        }

        public override void Cleanup(SeaEventDirector d)
        {
            Hide();
            Vector3 from = BoatController.Instance != null ? BoatController.Instance.transform.position : Vector3.zero;
            foreach (Octopus o in arms) if (o != null && o.isActiveAndEnabled && o.kind == Octopus.Kind.Reacher && !o.IsStunned) o.SendAway(from);
            arms.Clear();
        }
    }
}
