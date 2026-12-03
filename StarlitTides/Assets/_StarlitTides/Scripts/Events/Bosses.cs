// The bosses of zones 1-3 (see BossDirector).
//
//   OldBull         Lantern Bay. The teaching boss: a dolphin pod. The pod
//                   crosses the lane porpoising (thread the gaps between the
//                   leaps), bow riders leap across your path, then the Old Bull
//                   himself, bigger and marked in gold, makes three passes with
//                   two of his pod. Stun him and he yields.
//   JellyQueen      Glow Reef. A giant lion's mane hovers ahead. She calls a
//                   bloom of moon jellies (find the gaps), lashes her tentacles
//                   across the lane (a row of lights drifts in to your row: be
//                   in the gap when it arrives), then her bell sinks low beside
//                   you: the moment to stun her. She stings the spot as she rises.
//   MantaMatriarch  Sunset Channel. A huge manta. Her shadow slides under you
//                   and a ring follows your course, then holds: leave the ring
//                   before she breaches and belly-flops on it. Her daughters
//                   join in, then she glides close alongside (stun her) and
//                   breaches twice, fast.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    static class BossKit
    {
        public static float Lane { get { return SeaEventDirector.Lane; } }
        public static float Tide { get { return SeaEventDirector.Tide; } }
        public static Vector3 Boat { get { return new Vector3(SeaEventDirector.BoatX, 0f, SeaEventDirector.BoatZ); } }

        public static void Pose(GameObject go, Vector3 p, float yaw, float pitch, float roll)
        {
            if (go == null) return;
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-pitch, 0f, roll);
        }

        public static void Cue(AudioManager.SeaCue cue, Vector3 p, float volume = 1f)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(cue, p, volume);
        }

        public static void Orb(Vector3 p, float value = 1f)
        {
            if (SeaEventDirector.Instance != null) SeaEventDirector.Instance.SpawnOrb(p, value);
        }
    }

    // ------------------------------------------------------------------ Lantern Bay

    public class OldBull : Boss
    {
        public override string Title { get { return "Old Bull"; } }
        public override Color Tint { get { return new Color(0.6f, 0.9f, 1f); } }
        public override int PhaseCount { get { return 3; } }

        static readonly Color Mark = new Color(2.6f, 1.8f, 0.4f);
        SeaCreature bull;
        EventProps.Prop marker;
        bool yielded;

        public override string PhaseHint(int phase)
        {
            switch (phase)
            {
                case 0: return "The pod crosses. Slip between their leaps";
                case 1: return "Bow riders! Watch for the leap across your path";
                default: return "THE OLD BULL. Dodge his leaps, or stun him";
            }
        }

        public override float PhaseCalm(int phase) { return phase == 0 ? 0.3f : phase == 1 ? 0.25f : 0.45f; }

        public override IEnumerator Phase(int phase, BossDirector d)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            if (enc == null || enc.dolphin == null) yield break;
            var pod = new List<Obstacle>();
            float side = GameRandom.Encounter.Value < 0.5f ? -1f : 1f;
            switch (phase)
            {
                case 0:
                    for (int i = 0; i < 4; i++)
                    {
                        SeaCreature c = d.Minion<SeaCreature>(enc.dolphin, new Vector3(side * (BossKit.Lane + 8f + i * 1.8f), 0f, SeaEventDirector.BoatZ + 26f + i * 4f));
                        if (c != null) { c.BeginPodPass(side, i, 2); pod.Add(c); }
                    }
                    BossKit.Cue(AudioManager.SeaCue.DolphinCall, BossKit.Boat + Vector3.forward * 25f);
                    yield return d.WaitGone(pod, 45f);
                    break;
                case 1:
                    for (int i = 0; i < 3; i++)
                    {
                        float s = i % 2 == 0 ? side : -side;
                        SeaCreature c = d.Minion<SeaCreature>(enc.dolphin, new Vector3(SeaEventDirector.BoatX + s * 9f, 0f, SeaEventDirector.BoatZ - 14f - i * 4f));
                        if (c != null) { c.BeginBowRider(s, i); pod.Add(c); }
                        yield return SeaEventDirector.Wait(1.6f);
                    }
                    yield return d.WaitGone(pod, 35f);
                    break;
                default:
                    yield return Bull(d, enc, side, pod);
                    break;
            }
        }

        IEnumerator Bull(BossDirector d, EncounterDirector enc, float side, List<Obstacle> pod)
        {
            // The Old Bull: a bigger dolphin (his own copy, so the pool's dolphins keep their size).
            GameObject go = Object.Instantiate(enc.dolphin, new Vector3(side * (BossKit.Lane + 8f), 0f, SeaEventDirector.BoatZ + 30f), Quaternion.identity);
            go.name = "Old Bull";
            go.transform.localScale = enc.dolphin.transform.localScale * 1.3f;
            bull = go.GetComponent<SeaCreature>();
            if (bull == null) { Object.Destroy(go); yield break; }
            bull.BeginPodPass(side, 0, 3);
            pod.Add(bull);
            for (int i = 1; i < 3; i++)
            {
                SeaCreature c = d.Minion<SeaCreature>(enc.dolphin, new Vector3(side * (BossKit.Lane + 8f + i * 2f), 0f, SeaEventDirector.BoatZ + 30f + i * 4f));
                if (c != null) { c.BeginPodPass(side, i, 2); pod.Add(c); }
            }
            marker = d.Props.Glow(go.transform.position, Mark, 0.8f, 0f, Vector3.zero, 1.6f, 0.6f);
            if (marker != null) marker.withTide = false;
            BossKit.Cue(AudioManager.SeaCue.DolphinCall, go.transform.position, 1.2f);
            yielded = false;

            float end = Time.time + 50f;
            while (Time.time < end)
            {
                bool bullHere = bull != null && bull.gameObject.activeInHierarchy;
                if (bullHere && marker != null && marker.Alive)
                    marker.t.position = bull.transform.position + Vector3.up * (3f + Mathf.Sin(Time.time * 4f) * 0.2f);
                if (bullHere && !yielded && bull.IsStunned)
                {
                    yielded = true;
                    d.AddCalm(0.25f, "The Old Bull yields");
                    if (marker != null) { SeaEventDirector.Burst(marker.t.position); d.Props.Kill(marker); }
                }
                bool any = false;
                foreach (Obstacle o in pod) if (o != null && o.gameObject.activeInHierarchy) { any = true; break; }
                if (!any) break;
                yield return null;
            }
            if (marker != null) d.Props.Kill(marker);
        }

        public override IEnumerator Outro(BossDirector d)
        {
            if (bull != null && bull.gameObject.activeInHierarchy && !bull.IsStunned) bull.Stun(1.5f, BossKit.Boat);
            yield return SeaEventDirector.Wait(1.5f);
        }

        public override void Cleanup(BossDirector d)
        {
            if (bull != null) Object.Destroy(bull.gameObject);
            bull = null;
        }
    }

    // ------------------------------------------------------------------ Glow Reef

    public class JellyQueen : Boss
    {
        public override string Title { get { return "The Jelly Queen"; } }
        public override Color Tint { get { return new Color(1f, 0.55f, 0.85f); } }
        public override int PhaseCount { get { return 3; } }

        static readonly Color Lash = new Color(2.2f, 0.5f, 1.6f), Safe = new Color(2.4f, 1.9f, 0.6f), Sting = new Color(2.6f, 0.4f, 1.2f);

        GameObject queen;
        BossBody body;
        Vector3 pos;
        float distance = 30f, wantDistance = 30f, pulse;

        public override string PhaseHint(int phase)
        {
            switch (phase)
            {
                case 0: return "She calls a bloom. Find the gaps";
                case 1: return "Tentacles! Be in the golden gap when the lights reach you";
                default: return "Her bell sinks low. Stun her now!";
            }
        }

        public override float PhaseCalm(int phase) { return phase == 0 ? 0.3f : phase == 1 ? 0.4f : 0.3f; }

        public override IEnumerator Intro(BossDirector d)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            queen = d.Puppet(enc != null ? enc.lionsMane : null, 3.2f, "Jelly Queen");
            body = d.Body(4f);
            pos = new Vector3(0f, 0f, SeaEventDirector.BoatZ + 70f);
            distance = 70f; wantDistance = 30f;
            d.StartCoroutine(Hover(d));
            yield return SeaEventDirector.Wait(3f);
        }

        // She keeps her place ahead of the boat, drifting toward your side of the lane.
        IEnumerator Hover(BossDirector d)
        {
            while (d.Busy && queen != null)
            {
                float dt = Time.deltaTime;
                distance = Mathf.MoveTowards(distance, wantDistance, 10f * dt);
                pos.x = Mathf.MoveTowards(pos.x, Mathf.Clamp(SeaEventDirector.BoatX * 0.6f, -BossKit.Lane * 0.6f, BossKit.Lane * 0.6f), 2f * dt);
                pos.z = SeaEventDirector.BoatZ + distance;
                pulse = Mathf.MoveTowards(pulse, 0f, dt * 2f);
                pos.y = BossDirector.Water(pos) + 0.2f + Mathf.Sin(Time.time * 1.3f) * 0.25f;
                queen.transform.position = pos;
                queen.transform.rotation = Quaternion.Euler(0f, Time.time * 8f, 0f);
                if (body != null) body.transform.position = pos;
                yield return null;
            }
        }

        public override IEnumerator Phase(int phase, BossDirector d)
        {
            switch (phase)
            {
                case 0: yield return Bloom(d); break;
                case 1: for (int i = 0; i < 4; i++) { yield return Sweep(d, i); yield return SeaEventDirector.Wait(0.8f); } break;
                default: yield return Sink(d); break;
            }
        }

        IEnumerator Bloom(BossDirector d)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            if (enc == null || enc.moonJelly == null) yield break;
            var bloom = new List<Obstacle>();
            float gapX = Mathf.Clamp(SeaEventDirector.BoatX + GameRandom.Encounter.Range(-8f, 8f), -BossKit.Lane * 0.6f, BossKit.Lane * 0.6f);
            for (int band = 0; band < 2; band++)
            {
                if (band > 0) gapX = Mathf.Clamp(gapX + GameRandom.Encounter.Range(-10f, 10f), -BossKit.Lane * 0.6f, BossKit.Lane * 0.6f);
                float z = pos.z - 4f;   // they rise from beneath her
                for (float x = -BossKit.Lane - 2f; x <= BossKit.Lane + 2f; x += 2.7f)
                {
                    if (Mathf.Abs(x - gapX) < 3.6f) continue;
                    Jellyfish j = d.Minion<Jellyfish>(enc.moonJelly, new Vector3(x + GameRandom.Encounter.Range(-0.6f, 0.6f), 0f, z + GameRandom.Encounter.Range(0f, 5f)));
                    if (j == null) continue;
                    j.BeginDrift(Vector3.zero);
                    if (GameRandom.Encounter.Value < 0.3f) j.BeginSting();
                    bloom.Add(j);
                }
                BossKit.Orb(new Vector3(gapX, 0f, z + 2f));
                pulse = 1f;
                SeaEventDirector.Ripple(pos, 8f, 2f, 1.5f);
                yield return SeaEventDirector.Wait(6f);
            }
            yield return d.WaitGone(bloom, 12f);
        }

        // A row of lights drifts in to the boat's row; when it arrives the tentacles lash down everywhere but the gap.
        IEnumerator Sweep(BossDirector d, int i)
        {
            float warn = BossDirector.Telegraph * 1.5f + 0.5f;
            float width = i < 2 ? 12f : 7.5f;
            float gap = Mathf.Clamp(SeaEventDirector.BoatX + GameRandom.Encounter.Range(-10f, 10f), -BossKit.Lane + width * 0.5f, BossKit.Lane - width * 0.5f);
            float z = SeaEventDirector.BoatZ + BossKit.Tide * warn;
            for (float x = -BossKit.Lane - 2f; x <= BossKit.Lane + 2f; x += 2f)
                if (Mathf.Abs(x - gap) > width * 0.5f) d.Props.Glow(new Vector3(x, 0.25f, z), Lash, 0.35f, warn + 0.15f, Vector3.zero, 1.6f, 0.4f);
            d.Props.Column(new Vector3(gap - width * 0.5f, 0f, z), Safe, 0.25f, 3f, warn + 0.3f);
            d.Props.Column(new Vector3(gap + width * 0.5f, 0f, z), Safe, 0.25f, 3f, warn + 0.3f);
            pulse = 1f;
            float start = Time.time;
            while (Time.time - start < warn)
            {
                BossDirector.Warn(new Vector3(SeaEventDirector.BoatX, 0f, z - BossKit.Tide * (Time.time - start)), (Time.time - start) / warn);
                yield return null;
            }
            // The lash.
            float row = SeaEventDirector.BoatZ;
            for (float x = -BossKit.Lane - 2f; x <= BossKit.Lane + 2f; x += 3f)
                if (Mathf.Abs(x - gap) > width * 0.5f) d.Props.Column(new Vector3(x, 0f, row), Sting, 0.3f, 2.5f, 0.45f);
            SeaEventDirector.Ripple(new Vector3(SeaEventDirector.BoatX, 0f, row), 6f, 2f, 0.8f);
            BossKit.Cue(AudioManager.SeaCue.MediumSplash, BossKit.Boat, 0.8f);
            if (Mathf.Abs(SeaEventDirector.BoatX - gap) > width * 0.5f) d.StrikeAt(BossKit.Boat, 1f, 0.12f);
        }

        IEnumerator Sink(BossDirector d)
        {
            wantDistance = 9f;
            var halo = d.Props.Ring(pos, 4.5f, Safe, 0f, 14);
            foreach (var p in halo) p.withTide = false;
            float start = Time.time;
            int orbs = 0;
            while (Time.time - start < 6.5f)
            {
                float t = Time.time - start;
                for (int k = 0; k < halo.Count; k++)
                {
                    float a = k / (float)halo.Count * Mathf.PI * 2f + t * 0.6f;
                    if (halo[k].Alive) halo[k].t.position = pos + new Vector3(Mathf.Cos(a) * 4.5f, 0.3f - pos.y, Mathf.Sin(a) * 4.5f);
                }
                if (orbs < 3 && t > 1f + orbs * 1.5f) { orbs++; BossKit.Orb(pos + new Vector3(GameRandom.Encounter.Range(-6f, 6f), 0f, -6f)); }
                yield return null;
            }
            foreach (var p in halo) d.Props.Kill(p);
            // She stings the water under her as she rises.
            Vector3 at = new Vector3(pos.x, 0f, pos.z);
            float warn = BossDirector.Telegraph + 0.4f;
            var ring = d.Props.Ring(at, 4f, Sting, warn + 0.1f, 14);
            foreach (var p in ring) p.withTide = false;
            float s = Time.time;
            while (Time.time - s < warn) { BossDirector.Warn(at, (Time.time - s) / warn); yield return null; }
            pulse = 1f;
            d.Props.Column(at, Sting, 4f, 1.2f, 0.5f);
            SeaEventDirector.Ripple(at, 7f, 3f, 1.2f);
            d.StrikeAt(at, 4f, 0.12f);
            wantDistance = 30f;
            yield return SeaEventDirector.Wait(2f);
        }

        public override void Stunned(BossDirector d)
        {
            SeaEventDirector.Burst(pos + Vector3.up);
            wantDistance = Mathf.Max(wantDistance, 14f);   // she shies away from the light
        }

        public override IEnumerator Outro(BossDirector d)
        {
            // She sinks into the deep.
            float start = Time.time;
            Vector3 from = queen != null ? queen.transform.localScale : Vector3.one;
            wantDistance = 40f;
            while (queen != null && Time.time - start < 2.5f)
            {
                queen.transform.localScale = from * (1f - (Time.time - start) / 2.5f * 0.9f);
                yield return null;
            }
        }
    }

    // ------------------------------------------------------------------ Sunset Channel

    public class MantaMatriarch : Boss
    {
        public override string Title { get { return "The Manta Matriarch"; } }
        public override Color Tint { get { return new Color(1f, 0.7f, 0.45f); } }
        public override int PhaseCount { get { return 3; } }

        const float Radius = 4.2f, Leap = 1.5f, LeapHeight = 7f;
        static readonly Color Mark = new Color(2.6f, 1.2f, 0.4f), Glide = new Color(2.4f, 1.9f, 0.6f);

        GameObject manta;
        BossBody body;
        Vector3 pos;
        float yaw, pitch, roll, depth = -1.4f;
        bool scripted;   // a breach or glide is moving her; otherwise she cruises ahead
        float lastX, velX;

        public override string PhaseHint(int phase)
        {
            switch (phase)
            {
                case 0: return "Her shadow follows you. Leave the ring before she breaches";
                case 1: return "Her daughters join the hunt";
                default: return "She glides close. Stun her, then dodge";
            }
        }

        public override float PhaseCalm(int phase) { return phase == 0 ? 0.4f : 0.3f; }

        public override IEnumerator Intro(BossDirector d)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            manta = d.Puppet(enc != null ? enc.manta : null, 2.4f, "Manta Matriarch");
            body = d.Body(5f);
            pos = new Vector3(BossKit.Lane * 0.5f, 0f, SeaEventDirector.BoatZ + 60f);
            lastX = SeaEventDirector.BoatX;
            d.StartCoroutine(Cruise(d));
            yield return SeaEventDirector.Wait(2.5f);
        }

        // Between attacks she glides ahead under the water, rolling now and then.
        IEnumerator Cruise(BossDirector d)
        {
            while (d.Busy && manta != null)
            {
                float dt = Mathf.Max(0.0001f, Time.deltaTime);
                velX = Mathf.Lerp(velX, (SeaEventDirector.BoatX - lastX) / dt, 0.1f);
                lastX = SeaEventDirector.BoatX;
                if (!scripted)
                {
                    Vector3 hold = new Vector3(Mathf.Sin(Time.time * 0.3f) * BossKit.Lane * 0.6f, 0f, SeaEventDirector.BoatZ + 32f);
                    Vector3 to = hold - pos; to.y = 0f;
                    if (to.sqrMagnitude > 0.5f) yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-2f * dt));
                    pos = Vector3.MoveTowards(new Vector3(pos.x, 0f, pos.z), hold, (BossKit.Tide * 0.3f + 6f) * dt);
                    depth = Mathf.MoveTowards(depth, -1.4f, dt);
                    pitch = Mathf.MoveTowards(pitch, 0f, 60f * dt);
                    roll = Mathf.Sin(Time.time * 0.8f) * 12f;
                }
                Vector3 p = pos; p.y = BossDirector.Water(pos) + depth;
                BossKit.Pose(manta, p, yaw, pitch, roll);
                if (body != null) body.transform.position = new Vector3(pos.x, 0f, pos.z);
                yield return null;
            }
        }

        public override IEnumerator Phase(int phase, BossDirector d)
        {
            switch (phase)
            {
                case 0:
                    for (int i = 0; i < 3; i++) { yield return Breach(d, 1f); yield return SeaEventDirector.Wait(1.2f); }
                    break;
                case 1:
                {
                    EncounterDirector enc = EncounterDirector.Instance;
                    var daughters = new List<Obstacle>();
                    float side = GameRandom.Encounter.Value < 0.5f ? -1f : 1f;
                    if (enc != null && enc.manta != null)
                        for (int i = 0; i < 2; i++)
                        {
                            float s = i == 0 ? side : -side;
                            SeaCreature m = d.Minion<SeaCreature>(enc.manta, new Vector3(s * (BossKit.Lane + 4f), 0f, SeaEventDirector.BoatZ + 40f + i * 10f));
                            if (m != null) { m.BeginBreacher(s, 2); daughters.Add(m); }
                        }
                    yield return SeaEventDirector.Wait(4f);
                    yield return Breach(d, 1f);
                    yield return SeaEventDirector.Wait(3f);
                    yield return Breach(d, 1f);
                    yield return d.WaitGone(daughters, 25f);
                    break;
                }
                default:
                    yield return GlideBy(d);
                    yield return Breach(d, 0.8f);
                    yield return SeaEventDirector.Wait(0.5f);
                    yield return Breach(d, 0.8f);
                    break;
            }
        }

        // Her shadow slides into your path (following your course for the first 60% of the warning, then
        // holding still), the ring drifts in to your row, and she breaches out of it and lands on it.
        IEnumerator Breach(BossDirector d, float speed)
        {
            scripted = true;
            float warn = (BossDirector.Telegraph * 1.4f + 0.6f) * speed;
            Vector3 aim = new Vector3(SeaEventDirector.BoatX, 0f, SeaEventDirector.BoatZ + BossKit.Tide * (warn + Leap));
            var ring = d.Props.Ring(aim, Radius, Mark, 0f, 16);
            foreach (var p in ring) p.withTide = false;
            float start = Time.time;
            while (Time.time - start < warn)
            {
                float dt = Time.deltaTime, t = (Time.time - start) / warn;
                aim.z -= BossKit.Tide * dt;
                if (t < 0.6f)
                {
                    float lead = Mathf.Clamp(SeaEventDirector.BoatX + velX * (warn - (Time.time - start) + Leap) * 0.7f, -BossKit.Lane, BossKit.Lane);
                    aim.x = Mathf.MoveTowards(aim.x, lead, 9f * dt);
                }
                for (int k = 0; k < ring.Count; k++)
                {
                    float a = k / (float)ring.Count * Mathf.PI * 2f;
                    if (ring[k].Alive) ring[k].t.position = aim + new Vector3(Mathf.Cos(a) * Radius, 0.15f, Mathf.Sin(a) * Radius);
                }
                // The shadow: she swims in under the ring and rises toward the surface.
                Vector3 to = aim - new Vector3(pos.x, 0f, pos.z);
                if (to.sqrMagnitude > 1f) yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-4f * dt));
                pos = Vector3.MoveTowards(new Vector3(pos.x, 0f, pos.z), aim, (BossKit.Tide + 25f) * dt);
                depth = Mathf.Lerp(-1.6f, -0.6f, t);
                pitch = 0f; roll = 0f;
                BossDirector.Warn(aim, t);
                yield return null;
            }
            foreach (var p in ring) d.Props.Kill(p);
            // The breach.
            SeaEventDirector.Ripple(aim, 5f, 2.5f, 0.6f);
            BossKit.Cue(AudioManager.SeaCue.MediumSplash, aim, 0.8f);
            float s = Time.time;
            while (Time.time - s < Leap)
            {
                float lt = (Time.time - s) / Leap;
                aim.z -= BossKit.Tide * Time.deltaTime;
                pos = aim;
                depth = 4f * LeapHeight * lt * (1f - lt);
                pitch = Mathf.Lerp(55f, -45f, lt);
                roll = Mathf.Sin(lt * Mathf.PI) * 25f;
                yield return null;
            }
            // The belly-flop.
            depth = -0.2f; pitch = 0f; roll = 0f;
            SeaEventDirector.Burst(aim);
            SeaEventDirector.Ripple(aim, 9f, 3.5f, 1.6f);
            BossKit.Cue(AudioManager.SeaCue.BigSplash, aim, 1f);
            d.StrikeAt(aim, Radius, 0.15f);
            BossKit.Orb(aim + new Vector3(-2f, 0f, 4f));
            BossKit.Orb(aim + new Vector3(2f, 0f, 6f));
            yield return SeaEventDirector.Wait(0.4f);
            scripted = false;
        }

        // She glides up alongside the boat, near the surface: in reach of your light.
        IEnumerator GlideBy(BossDirector d)
        {
            scripted = true;
            float side = SeaEventDirector.BoatX > 0f ? -1f : 1f;
            var halo = d.Props.Ring(pos, 3f, Glide, 0f, 10);
            foreach (var p in halo) p.withTide = false;
            float start = Time.time;
            while (Time.time - start < 6f)
            {
                float dt = Time.deltaTime, t = Time.time - start;
                Vector3 want = new Vector3(Mathf.Clamp(SeaEventDirector.BoatX + side * 6.5f, -BossKit.Lane, BossKit.Lane), 0f, SeaEventDirector.BoatZ + 3f + Mathf.Sin(t * 0.8f) * 2f);
                pos = Vector3.MoveTowards(new Vector3(pos.x, 0f, pos.z), want, (BossKit.Tide + 12f) * dt);
                yaw = Mathf.LerpAngle(yaw, 0f, 1f - Mathf.Exp(-3f * dt));
                depth = Mathf.MoveTowards(depth, -0.45f, dt);
                pitch = 0f; roll = Mathf.Sin(t * 2f) * 15f;
                for (int k = 0; k < halo.Count; k++)
                {
                    float a = k / (float)halo.Count * Mathf.PI * 2f + t;
                    if (halo[k].Alive) halo[k].t.position = new Vector3(pos.x + Mathf.Cos(a) * 3f, 0.3f, pos.z + Mathf.Sin(a) * 3f);
                }
                yield return null;
            }
            foreach (var p in halo) d.Props.Kill(p);
            scripted = false;
        }

        public override void Stunned(BossDirector d)
        {
            SeaEventDirector.Burst(new Vector3(pos.x, 0.5f, pos.z));
        }

        public override IEnumerator Outro(BossDirector d)
        {
            // She dives and glides away.
            scripted = true;
            float start = Time.time;
            while (Time.time - start < 2.5f)
            {
                depth = Mathf.MoveTowards(depth, -6f, 3f * Time.deltaTime);
                pos += new Vector3(0f, 0f, (BossKit.Tide + 8f) * Time.deltaTime);
                yield return null;
            }
        }
    }
}
