// The activities (see ActivityDirector).
//
//   LanternGates  seven gates of two glowing posts, 30 m apart, each a reachable
//                 step sideways from the last. Each gate you pass through
//                 lights gold (+3% light). Each gate's water is kept clear of rocks.
//                 All seven: bonus XP.
//   HoldTheLight  a moon ring on the water drifts slowly beside the boat. Stay
//                 inside while it charges (20 s); outside it slowly drains. The
//                 creatures come more often meanwhile. Full: bonus XP.
//   LostLanterns  five unlit paper lanterns drift down the lane. Touch one to
//                 relight it and it follows in your wake. Every hit you take,
//                 the last one goes out. Each one you bring to the zone's end
//                 pays light; all five, bonus XP too.
//   MarkedHunter  three hunters marked in gold (dolphins early on, orcas from
//                 Orca Strait, Deep Reachers' arms in Kraken Hollow). Each one you stun with your light, or that uses
//                 its attacks without touching you, is taken; one that hits
//                 you escapes. All three: bonus XP.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class LanternGates : Activity
    {
        public override string Title { get { return "Lantern Gates"; } }
        public override string Offer { get { return "Sail through every gate"; } }
        public override Color Tint { get { return new Color(0.5f, 1f, 0.9f); } }
        public override bool NeedsOpenSea { get { return true; } }

        const int Gates = 7;
        const float Spacing = 30f, Half = 3.6f;
        const float FirstLead = 22f;   // metres before the first gate comes in: past anything that is already out
        static readonly Color Post = new Color(0.5f, 1.5f, 1.6f), Lit = new Color(2.6f, 1.8f, 0.5f), Missed = new Color(0.5f, 0.12f, 0.2f);

        class Gate { public Vector3 centre; public EventProps.Prop left, right, leftTop, rightTop; public bool done; }

        public override IEnumerator Run(ActivityDirector d)
        {
            EventProps props = d.Props;
            var gates = new List<Gate>();
            float lane = SeaEventDirector.OrbLane * 0.8f;
            float metres = Spacing - FirstLead, gx = Mathf.Clamp(SeaEventDirector.BoatX, -lane, lane);
            // Each gate's place is picked (and its water kept clear) before anything else can spawn there.
            gx = Place(gx, FirstLead, -lane, lane);
            int lit = 0, passed = 0;
            while (passed < Gates)
            {
                metres += DifficultyManager.MetresThisFrame;
                if (gates.Count < Gates && metres >= Spacing)
                {
                    metres = 0f;
                    Gate g = new Gate { centre = new Vector3(gx, 0f, SeaEventDirector.SpawnZ) };
                    g.left = props.Column(g.centre + Vector3.left * Half, Post, 0.28f, 4.2f, 0f);
                    g.right = props.Column(g.centre + Vector3.right * Half, Post, 0.28f, 4.2f, 0f);
                    g.leftTop = props.Glow(g.centre + new Vector3(-Half, 4.6f, 0f), Post, 1.1f, 0f, default(Vector3), 1f, 0.8f, PropShape.Crystal);
                    g.rightTop = props.Glow(g.centre + new Vector3(Half, 4.6f, 0f), Post, 1.1f, 0f, default(Vector3), 1f, 0.8f, PropShape.Crystal);
                    gates.Add(g);
                    if (gates.Count < Gates)
                        gx = Place(Mathf.Clamp(gx + GameRandom.Encounter.Range(-9f, 9f), -lane, lane), Spacing, Mathf.Max(-lane, gx - 9f), Mathf.Min(lane, gx + 9f));
                }

                foreach (Gate g in gates)
                {
                    if (g.done) continue;
                    g.centre += Vector3.back * SeaEventDirector.Tide * Time.deltaTime;
                    if (g.centre.z > SeaEventDirector.BoatZ) continue;
                    g.done = true;
                    passed++;
                    bool through = Mathf.Abs(SeaEventDirector.BoatX - g.centre.x) < Half;
                    Color c = through ? Lit : Missed;
                    props.Recolor(g.left, c, 1.4f, 0.6f); props.Recolor(g.right, c, 1.4f, 0.6f);
                    props.Recolor(g.leftTop, c); props.Recolor(g.rightTop, c);
                    if (through)
                    {
                        lit++;
                        SeaEventDirector.Burst(g.centre + Vector3.up * 2f);
                        GameManager game = GameManager.Instance;
                        if (game != null && game.lightMeter != null) game.lightMeter.Add(0.03f);
                    }
                }
                d.Status("GATES  " + lit + " / " + Gates + (passed > lit ? "   •   " + (passed - lit) + " missed" : ""), Tint);
                yield return null;
            }

            d.Succeeded = lit >= 5;
            string score = "Gates " + lit + " / " + Gates;
            if (lit == Gates) SeaEventDirector.Pay(1f, 0.15f, 1500f, ActivityDirector.ActivityXp, "<color=#FFD27A>ALL GATES LIT</color>");
            else if (lit >= 5) SeaEventDirector.Pay(0.6f, 0.15f, 1500f, ActivityDirector.ActivityXp, score);
            else if (lit > 0) SeaEventDirector.Pay(lit * 0.08f, 0.15f, 1500f, ActivityDirector.ActivityXp, score);
            else SeaEventDirector.Reward(0f, 0f, score);
            yield return SeaEventDirector.Wait(1.5f);
        }

        // The open water for a gate that comes into view 'ahead' metres from now, with room to steer in and out.
        static float Place(float x, float ahead, float lo, float hi)
        {
            return ActivityDirector.OpenWater(x, SeaEventDirector.SpawnZ + ahead, Half + 0.6f, 6f, lo, hi);
        }
    }

    public class HoldTheLight : Activity
    {
        public override string Title { get { return "Hold the Light"; } }
        public override string Offer { get { return "Stay inside the moon ring while it charges"; } }
        public override Color Tint { get { return new Color(0.75f, 0.8f, 1f); } }
        public override float EncounterGapMul { get { return 0.6f; } }

        const int Lights = 16;
        const float Radius = 5f, ChargeTime = 20f, Timeout = 45f;
        static readonly Color Dim = new Color(0.45f, 0.55f, 1f), Charged = new Color(2.4f, 2f, 1.1f);

        public override IEnumerator Run(ActivityDirector d)
        {
            EventProps props = d.Props;
            var ring = new List<EventProps.Prop>();
            for (int i = 0; i < Lights; i++)
            {
                EventProps.Prop p = props.Glow(Vector3.zero, Dim, 0.75f, 0f, Vector3.zero, 1.6f, 0.4f, PropShape.Lotus);
                if (p == null) continue;
                p.withTide = false;   // it stays with the boat; it's the boat that must stay in it
                ring.Add(p);
            }
            float x0 = Mathf.Clamp(SeaEventDirector.BoatX + GameRandom.Encounter.Range(-6f, 6f), -SeaEventDirector.Lane * 0.6f, SeaEventDirector.Lane * 0.6f);
            float phase = GameRandom.Encounter.Range(0f, 6.28f);
            float start = Time.time, charge = 0f, nextRipple = 0f;
            int shown = -1;
            while (Time.time - start < Timeout)
            {
                float t = Time.time - start;
                // The ring wanders slowly from side to side.
                Vector3 centre = new Vector3(Mathf.Clamp(x0 + Mathf.Sin(t * 0.45f + phase) * 7f, -SeaEventDirector.Lane * 0.75f, SeaEventDirector.Lane * 0.75f), 0f, SeaEventDirector.BoatZ + 1f);
                for (int i = 0; i < ring.Count; i++)
                {
                    float a = i / (float)ring.Count * Mathf.PI * 2f + t * 0.3f;
                    ring[i].t.position = centre + new Vector3(Mathf.Cos(a) * Radius, 0.2f + Mathf.Sin(t * 3f + i) * 0.08f, Mathf.Sin(a) * Radius);
                }
                float off = Mathf.Abs(SeaEventDirector.BoatX - centre.x);
                bool inside = off < Radius - 0.4f;
                charge = Mathf.Clamp01(charge + (inside ? Time.deltaTime / ChargeTime : -Time.deltaTime / 60f));

                int lit = Mathf.FloorToInt(charge * ring.Count);
                if (lit != shown)
                {
                    shown = lit;
                    for (int i = 0; i < ring.Count; i++) props.Recolor(ring[i], i < lit ? Charged : Dim, 1.6f, 0.4f);
                }
                if (Time.time >= nextRipple) { nextRipple = Time.time + 1.2f; SeaEventDirector.Ripple(centre, Radius, inside ? 0.7f : 0.4f, 1f); }
                d.Status("HOLD THE LIGHT  " + Mathf.RoundToInt(charge * 100f) + "%" + (inside ? "" : "   •   get back in!"), inside ? Tint : new Color(1f, 0.6f, 0.5f));
                if (charge >= 1f)
                {
                    d.Succeeded = true;
                    foreach (var p in ring) SeaEventDirector.Burst(p.t.position);
                    SeaEventDirector.Pay(1f, 0.2f, 1500f, ActivityDirector.ActivityXp, "<color=#FFD27A>THE LIGHT HOLDS</color>");
                    yield return SeaEventDirector.Wait(1f);
                    yield break;
                }
                yield return null;
            }
            if (charge >= 0.3f) SeaEventDirector.Pay(charge * 0.6f, 0.2f, 1500f, ActivityDirector.ActivityXp, "The moon ring fades at " + Mathf.RoundToInt(charge * 100f) + "%");
            else if (HudView.Instance != null) HudView.Instance.Popup("The moon ring fades...");
        }
    }

    public class LostLanterns : Activity
    {
        public override string Title { get { return "Lost Lanterns"; } }
        public override string Offer { get { return "Relight the lanterns and bring them home"; } }
        public override Color Tint { get { return new Color(1f, 0.75f, 0.45f); } }

        const int Count = 5;
        static readonly Color Unlit = new Color(0.9f, 0.45f, 0.15f), Relit = new Color(2.2f, 1f, 0.3f);

        readonly List<EventProps.Prop> followers = new List<EventProps.Prop>();
        readonly List<Vector2> trail = new List<Vector2>();   // (time, boat x)
        ActivityDirector director;
        bool listening;
        bool gathering = true;   // some lanterns are still adrift
        public override bool NeedsOpenSea { get { return gathering; } }

        public override IEnumerator Run(ActivityDirector d)
        {
            director = d;
            EventProps props = d.Props;
            BoatController.OnHit += HandleHit;
            listening = true;

            var adrift = new List<EventProps.Prop>();
            float x = SeaEventDirector.BoatX;
            for (int i = 0; i < Count; i++)
            {
                x = Mathf.Clamp(x + GameRandom.Encounter.Range(-8f, 8f), -SeaEventDirector.OrbLane * 0.85f, SeaEventDirector.OrbLane * 0.85f);
                // On open water, which then stays open. (The first comes after anything already out.)
                float z = SeaEventDirector.SpawnZ + 22f + i * 28f, lane = SeaEventDirector.OrbLane * 0.85f;
                x = ActivityDirector.OpenWater(x, z, 2.4f, 5f, Mathf.Max(-lane, x - 5f), Mathf.Min(lane, x + 5f));
                EventProps.Prop p = props.Glow(new Vector3(x, 0.3f, z), Unlit, 1.2f, 0f, Vector3.zero, 1.2f, 0.6f, PropShape.Lotus);
                if (p != null) adrift.Add(p);
            }

            VoyageDirector voyage = VoyageDirector.Instance;
            int stage = voyage != null ? voyage.Stage : 0;
            while (voyage != null && voyage.Stage == stage)
            {
                trail.Add(new Vector2(Time.time, SeaEventDirector.BoatX));
                if (trail.Count > 240) trail.RemoveAt(0);

                Vector3 boat = new Vector3(SeaEventDirector.BoatX, 0.4f, SeaEventDirector.BoatZ);
                for (int i = adrift.Count - 1; i >= 0; i--)
                {
                    EventProps.Prop p = adrift[i];
                    if (!p.Alive) { adrift.RemoveAt(i); continue; }
                    Vector3 off = p.t.position - boat; off.y = 0f;
                    if (off.magnitude < 2.6f)
                    {
                        SeaEventDirector.Burst(p.t.position);
                        props.Kill(p);
                        adrift.RemoveAt(i);
                        EventProps.Prop f = props.Glow(boat, Relit, 0.9f, 0f, Vector3.zero, 1.4f, 0.6f, PropShape.Lotus);
                        if (f != null) { f.withTide = false; followers.Add(f); }
                    }
                    else if (off.z < -8f) { props.Kill(p); adrift.RemoveAt(i); }
                }

                // The relit lanterns follow in the boat's wake.
                for (int i = 0; i < followers.Count; i++)
                {
                    if (!followers[i].Alive) continue;
                    float fx = TrailX(Time.time - 0.28f * (i + 1));
                    Vector3 target = new Vector3(fx, 0.45f + Mathf.Sin(Time.time * 2.4f + i) * 0.08f, SeaEventDirector.BoatZ - 2.4f * (i + 1));
                    followers[i].t.position = Vector3.Lerp(followers[i].t.position, target, 1f - Mathf.Exp(-8f * Time.deltaTime));
                }

                gathering = adrift.Count > 0;
                int with = followers.Count;
                if (with == 0 && adrift.Count == 0) { if (HudView.Instance != null) HudView.Instance.Popup("The lanterns are lost..."); yield break; }
                d.Status("LOST LANTERNS  " + with + " with you" + (adrift.Count > 0 ? "   •   " + adrift.Count + " adrift" : "   •   bring them to the zone's end"), Tint);
                yield return null;
            }

            // Home: the zone's end.
            int home = followers.Count;
            d.Succeeded = home >= 3;
            foreach (var f in followers) if (f.Alive) SeaEventDirector.Burst(f.t.position);
            if (home > 0)
                SeaEventDirector.Pay(home == Count ? 1f : home * 0.17f, 0.25f, 2000f, ActivityDirector.ActivityXp,
                    home == Count ? "<color=#FFD27A>ALL FIVE LANTERNS HOME</color>" : home + (home == 1 ? " lantern home" : " lanterns home"));
        }

        float TrailX(float time)
        {
            for (int i = trail.Count - 1; i >= 0; i--) if (trail[i].x <= time) return trail[i].y;
            return trail.Count > 0 ? trail[0].y : SeaEventDirector.BoatX;
        }

        // Every hit puts the last lantern out.
        void HandleHit(Obstacle o)
        {
            for (int i = followers.Count - 1; i >= 0; i--)
            {
                EventProps.Prop f = followers[i];
                followers.RemoveAt(i);
                if (!f.Alive) continue;
                SeaEventDirector.Ripple(f.t.position, 2f, 1.5f, 1f);
                if (director != null) director.Props.Kill(f);
                break;
            }
        }

        public override void Cleanup(ActivityDirector d)
        {
            if (listening) { BoatController.OnHit -= HandleHit; listening = false; }
            followers.Clear();
        }
    }

    public class MarkedHunter : Activity
    {
        public override string Title { get { return "Marked Hunters"; } }
        public override string Offer { get { return "Stun, charm or outlast three marked hunters"; } }
        public override Color Tint { get { return new Color(1f, 0.82f, 0.4f); } }
        public override bool HoldsEncounters { get { return true; } }

        static readonly Color Mark = new Color(2.6f, 1.8f, 0.4f);
        enum State { Hunting, Taken, Escaped }

        readonly List<Obstacle> hunters = new List<Obstacle>();
        readonly List<State> states = new List<State>();
        readonly List<EventProps.Prop> marks = new List<EventProps.Prop>();
        ActivityDirector director;
        bool listening;

        public override IEnumerator Run(ActivityDirector d)
        {
            director = d;
            EncounterDirector enc = EncounterDirector.Instance;
            VoyageDirector voyage = VoyageDirector.Instance;
            if (enc == null) yield break;
            BoatController.OnHit += HandleHit;
            listening = true;

            bool reachers = voyage != null && voyage.ZoneIndex >= 6;
            bool orcas = !reachers && voyage != null && voyage.ZoneIndex >= 3 && enc.orcaMale != null;
            float side = GameRandom.Encounter.Value < 0.5f ? -1f : 1f;
            for (int i = 0; i < 3; i++)
            {
                Obstacle c;
                if (reachers)
                {
                    // Three dens taking turns; each arm is marked while it is out of the water.
                    GameObject t = OctopusCreatures.Template(Octopus.Kind.Reacher);
                    Octopus o = t != null ? SeaEventDirector.Spawn<Octopus>(t, new Vector3(0f, 0f, SeaEventDirector.BoatZ + 60f)) : null;
                    if (o != null) o.BeginReacher(3, 0.5f + i * 1.4f);
                    c = o;
                }
                else if (orcas)
                {
                    float s = i % 2 == 0 ? side : -side;
                    SeaCreature sc = SeaEventDirector.Spawn<SeaCreature>(i == 0 ? enc.orcaMale : enc.orcaFemale, new Vector3(s * (SeaEventDirector.Lane + 6f), 0f, SeaEventDirector.BoatZ + 34f + i * 6f));
                    if (sc != null) sc.BeginCarousel(s, i / 2, 3);
                    c = sc;
                }
                else
                {
                    SeaCreature sc = SeaEventDirector.Spawn<SeaCreature>(enc.dolphin, new Vector3(side * (SeaEventDirector.Lane + 8f + i * 1.8f), 0f, SeaEventDirector.BoatZ + 26f + i * 4f));
                    if (sc != null) sc.BeginPodPass(side, i, 3);
                    c = sc;
                }
                if (c == null) continue;
                hunters.Add(c);
                states.Add(State.Hunting);
                EventProps.Prop m = d.Props.Glow(c.transform.position, Mark, 1.1f, 0f, Vector3.zero, 1.6f, 0.6f, PropShape.Chevron);
                if (m != null) m.withTide = false;
                marks.Add(m);
            }
            if (AudioManager.Instance != null && hunters.Count > 0)
                AudioManager.Instance.PlayCue(orcas || reachers ? AudioManager.SeaCue.OrcaCall : AudioManager.SeaCue.DolphinCall, hunters[0].transform.position);

            float start = Time.time;
            while (Time.time - start < 50f)
            {
                int open = 0;
                for (int i = 0; i < hunters.Count; i++)
                {
                    if (states[i] != State.Hunting) continue;
                    Obstacle c = hunters[i];
                    bool gone = c == null || !c.gameObject.activeInHierarchy;
                    if (!gone && IsStunned(c)) { if (!c.IsCharmed) c.SendAway(c.transform.position); Resolve(i, State.Taken); continue; }
                    if (gone) { Resolve(i, State.Taken); continue; }   // used its attacks without touching you
                    open++;
                    if (marks[i] != null && marks[i].Alive)
                    {
                        Octopus arm = c as Octopus;
                        Vector3 at = arm != null ? arm.MarkPoint : c.transform.position;
                        marks[i].t.position = at + Vector3.up * (2.6f + Mathf.Sin(Time.time * 4f + i) * 0.2f);
                    }
                }
                d.Status("MARKED HUNTERS  " + Taken + " / " + hunters.Count + " taken" + (Escaped > 0 ? "   •   " + Escaped + " escaped" : ""), Tint);
                if (open == 0) break;
                yield return null;
            }

            int taken = Taken;
            d.Succeeded = taken == hunters.Count && taken > 0;
            string score = "Hunters taken " + taken + " / " + hunters.Count;
            if (d.Succeeded) SeaEventDirector.Pay(1f, 0.18f, 1500f, ActivityDirector.ActivityXp, "<color=#FFD27A>ALL HUNTERS TAKEN</color>");
            else if (taken > 0) SeaEventDirector.Pay(taken * 0.27f, 0.18f, 1500f, ActivityDirector.ActivityXp, score);
            else SeaEventDirector.Reward(0f, 0f, score);
        }

        static bool IsStunned(Obstacle o)
        {
            if (o.IsCharmed) return true;
            SeaCreature s = o as SeaCreature;
            if (s != null) return s.IsStunned;
            Octopus oc = o as Octopus;
            return oc != null && oc.IsStunned;
        }

        int Taken { get { int n = 0; foreach (State s in states) if (s == State.Taken) n++; return n; } }
        int Escaped { get { int n = 0; foreach (State s in states) if (s == State.Escaped) n++; return n; } }

        void Resolve(int i, State s)
        {
            states[i] = s;
            EventProps.Prop m = marks[i];
            if (m != null && m.Alive)
            {
                SeaEventDirector.Burst(m.t.position);
                if (director != null) director.Props.Kill(m);
            }
        }

        // A marked hunter that lands a hit gets away.
        void HandleHit(Obstacle o)
        {
            for (int i = 0; i < hunters.Count; i++)
                if (states[i] == State.Hunting && hunters[i] != null && o == hunters[i]) Resolve(i, State.Escaped);
        }

        public override void Cleanup(ActivityDirector d)
        {
            if (listening) { BoatController.OnHit -= HandleHit; listening = false; }
        }
    }
}
