// The bosses of zones 1-2 (see BossDirector; the puppet bosses of zones 3-6 are in DeepBosses.cs).
//
//   OldBull         Lantern Bay. The teaching boss: a dolphin pod. The pod
//                   crosses the lane porpoising (thread the gaps between the
//                   leaps), bow riders leap across your path, then the Old Bull
//                   himself, bigger and marked in gold, makes four passes with
//                   four of his pod while bow riders cut across. Like every
//                   boss he is immune to stuns: dodge him.
//   JellyQueen      Glow Reef. A giant lion's mane hovers ahead. She calls a
//                   bloom of moon jellies (find the gaps), lashes her tentacles
//                   across the lane (a row of lights drifts in to your row: be
//                   in the gap when it arrives), then her bell sinks low beside
//                   you (keep clear: bosses are immune to stuns). She stings the spot as she rises
//                   and lashes the lane once more. Her bell pulses with every
//                   call and lash.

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

    public partial class OldBull : Boss
    {
        public override string Title { get { return "Old Bull"; } }
        public override float Ferocity { get { return 1f; } }
        public override float StrikePace { get { return 1f; } }
        public override float Tempo { get { return 1f; } }
        public override Color Tint { get { return new Color(0.6f, 0.9f, 1f); } }
        public override int PhaseCount { get { return 3; } }
        public override bool Strikes { get { return false; } }

        static readonly Color Mark = new Color(2.6f, 1.8f, 0.4f);
        static readonly Color Gold = new Color(2.4f, 1.5f, 0.3f);
        const float BullScale = 2.1f;
        SeaCreature bull;
        EventProps.Prop marker;

        public override string PhaseHint(int phase)
        {
            switch (phase)
            {
                case 0: return "Slip between their jumps!";
                case 1: return "Watch for the jump across!";
                default: return "Dodge the big one!";
            }
        }

        public override float PhaseCalm(int phase) { return phase == 0 ? 0.25f : phase == 1 ? 0.25f : 0.4f; }

        public override IEnumerator Phase(int phase, BossDirector d)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            if (enc == null || enc.dolphin == null) yield break;
            var pod = new List<Obstacle>();
            float side = GameRandom.Encounter.Value < 0.5f ? -1f : 1f;
            switch (phase)
            {
                case 0:
                    for (int i = 0; i < 6; i++)
                    {
                        float s = i < 4 ? side : -side;   // the last two come from the other side
                        SeaCreature c = d.Minion<SeaCreature>(enc.dolphin, new Vector3(s * (BossKit.Lane + 8f + (i % 4) * 1.8f), 0f, SeaEventDirector.BoatZ + 26f + i * 4f));
                        if (c != null) { c.BeginPodPass(s, i, 3); pod.Add(c); }
                    }
                    BossKit.Cue(AudioManager.SeaCue.DolphinCall, BossKit.Boat + Vector3.forward * 25f);
                    yield return d.WaitGone(pod, 25f);
                    break;
                case 1:
                    for (int i = 0; i < 5; i++)
                    {
                        float s = i % 2 == 0 ? side : -side;
                        SeaCreature c = d.Minion<SeaCreature>(enc.dolphin, new Vector3(SeaEventDirector.BoatX + s * 9f, 0f, SeaEventDirector.BoatZ - 14f - i * 4f));
                        if (c != null) { c.BeginBowRider(s, i); pod.Add(c); }
                        yield return BossDirector.Pause(0.9f);
                    }
                    yield return d.WaitGone(pod, 20f);
                    break;
                default:
                    yield return Bull(d, enc, side, pod);
                    break;
            }
        }

        IEnumerator Bull(BossDirector d, EncounterDirector enc, float side, List<Obstacle> pod)
        {
            // The Old Bull: a much bigger, gold-crowned dolphin (his own copy, so the pool's dolphins keep their size).
            GameObject go = Object.Instantiate(enc.dolphin, new Vector3(side * (BossKit.Lane + 8f), 0f, SeaEventDirector.BoatZ + 30f), Quaternion.identity);
            go.name = "Old Bull";
            go.transform.localScale = enc.dolphin.transform.localScale * BullScale;
            bull = go.GetComponent<SeaCreature>();
            if (bull == null) { Object.Destroy(go); yield break; }
            bull.bodyLength *= BullScale;   // leaps and dives keep his proportions
            bull.stunImmune = true;
            Dress(go);
            bull.BeginPodPass(side, 0, 4);
            pod.Add(bull);
            for (int i = 1; i < 5; i++)
            {
                SeaCreature c = d.Minion<SeaCreature>(enc.dolphin, new Vector3(side * (BossKit.Lane + 8f + i * 2f), 0f, SeaEventDirector.BoatZ + 30f + i * 4f));
                if (c != null) { c.BeginPodPass(side, i, 3); pod.Add(c); }
            }
            // Bow riders keep leaping across your path while he passes.
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -side : side;
                SeaCreature c = d.Minion<SeaCreature>(enc.dolphin, new Vector3(SeaEventDirector.BoatX + s * 9f, 0f, SeaEventDirector.BoatZ - 14f - i * 4f));
                if (c != null) { c.BeginBowRider(s, i); pod.Add(c); }
            }
            marker = d.Props.Glow(go.transform.position, Mark, 1.1f, 0f, Vector3.zero, 1.6f, 0.6f, PropShape.Chevron);
            if (marker != null) marker.withTide = false;
            BossKit.Cue(AudioManager.SeaCue.DolphinCall, go.transform.position, 1.2f);
            float end = Time.time + 30f;
            while (Time.time < end)
            {
                bool bullHere = bull != null && bull.gameObject.activeInHierarchy;
                if (bullHere && marker != null && marker.Alive)
                    marker.t.position = bull.transform.position + Vector3.up * (3f + Mathf.Sin(Time.time * 4f) * 0.2f);
                bool any = false;
                foreach (Obstacle o in pod) if (o != null && o.gameObject.activeInHierarchy) { any = true; break; }
                if (!any) break;
                yield return null;
            }
            if (marker != null) d.Props.Kill(marker);
        }

        /// <summary>Makes him read as the boss, not a big pod dolphin: a gold glow and a crown of glowing spikes on his head.</summary>
        static void Dress(GameObject go)
        {
            BossMoves.Tint(go, Gold, BullScale);
            // Placed by his length: his renderer bounds are padded for the swimming, and a crown set by them floats.
            EncounterDirector enc = EncounterDirector.Instance;
            SeaCreature kind = enc != null && enc.dolphin != null ? enc.dolphin.GetComponent<SeaCreature>() : null;
            float length = (kind != null ? kind.bodyLength : 2.6f) * BullScale;
            Quaternion facing = go.transform.rotation;   // (a creature may already have turned when it comes out of the pool)
            go.transform.rotation = Quaternion.identity;
            var crown = new GameObject("Crown").transform;
            crown.SetParent(go.transform, false);
            crown.position = go.transform.position + new Vector3(0f, length * 0.075f, length * 0.3f);
            Material gold = PropLook.Shared(Gold, 1.4f, 0.9f);
            Mesh spike = PropMeshes.Get(PropShape.Crystal);
            float world = go.transform.lossyScale.x;
            float radius = length * 0.07f;
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f;
                float tall = i == 0 ? 1.35f : 1f;   // the front spike stands tallest
                MeshRenderer r = PropLook.Child(crown, "Spike", spike, gold);
                Vector3 offset = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
                r.transform.position = crown.position + offset + Vector3.up * radius * 0.6f * tall;
                r.transform.rotation = Quaternion.FromToRotation(Vector3.up, (Vector3.up * 2.5f + offset.normalized).normalized);
                r.transform.localScale = new Vector3(1f, 1.1f * tall, 1f) * radius * 1.6f / world;
            }
            MeshRenderer band = PropLook.Child(crown, "Band", PropMeshes.Ring, gold);
            band.transform.position = crown.position;
            band.transform.localScale = Vector3.one * radius * 2.3f / world;
            go.transform.rotation = facing;
        }

        public override IEnumerator Outro(BossDirector d)
        {
            if (bull != null && bull.gameObject.activeInHierarchy) bull.SendAway(BossKit.Boat);
            yield return BossDirector.Pause(1.5f);
        }

        public override void Cleanup(BossDirector d)
        {
            if (bull != null) Object.Destroy(bull.gameObject);
            bull = null;
            herald = null;
            heralds.Clear();
        }
    }

    // ------------------------------------------------------------------ Glow Reef

    public partial class JellyQueen : Boss
    {
        public override string Title { get { return "The Jelly Queen"; } }
        public override Color Tint { get { return new Color(1f, 0.55f, 0.85f); } }
        public override int PhaseCount { get { return 3; } }

        static readonly Color Lash = SeaEventDirector.Danger, Safe = new Color(2.4f, 1.9f, 0.6f), Sting = SeaEventDirector.Danger;

        GameObject queen;
        Jellyfish queenBody;
        BossBody body;
        Vector3 pos, baseScale = Vector3.one;
        float distance = 34f, wantDistance = 34f, pulse, sink, wantSink, fade = 1f;
        bool lashing;
        const float Near = 34f, Far = 64f;   // metres ahead: where she hovers, and where she calls her rows from

        public override bool Quiet { get { return lashing; } }

        public override string PhaseHint(int phase)
        {
            switch (phase)
            {
                case 0: return "Find the gaps!";
                case 1: return "Come through here!";
                default: return "Stay away from her sting!";
            }
        }

        public override float PhaseCalm(int phase) { return phase == 0 ? 0.3f : phase == 1 ? 0.4f : 0.3f; }

        public override void Arrive(BossDirector d)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            queen = d.Puppet(enc != null ? enc.lionsMane : null, 4.4f, "Jelly Queen");
            body = d.Body(5.5f);
            if (queen != null) { baseScale = queen.transform.localScale; queenBody = queen.GetComponent<Jellyfish>(); }
            pos = new Vector3(0f, 0f, SeaEventDirector.BoatZ + 70f);
            distance = 70f; wantDistance = 34f;
            d.StartCoroutine(Hover(d));
        }

        // She keeps her place ahead of the boat, drifting toward your side of the lane.
        IEnumerator Hover(BossDirector d)
        {
            while (d.Busy && queen != null)
            {
                float dt = Time.deltaTime;
                Vector3 was = pos;
                float wasDistance = distance;
                pulse = Mathf.MoveTowards(pulse, 0f, dt * 2f);
                if (!staged)   // (in her entrance the take places her)
                {
                    distance = Mathf.MoveTowards(distance, wantDistance, 10f * dt);
                    pos.x = Mathf.MoveTowards(pos.x, Mathf.Clamp(SeaEventDirector.BoatX * 0.6f, -BossKit.Lane * 0.6f, BossKit.Lane * 0.6f), 2f * dt);
                    pos.z = SeaEventDirector.BoatZ + distance;
                    sink = Mathf.MoveTowards(sink, wantSink, dt * 1.5f);
                }
                pos.y = BossDirector.Water(pos) + 0.2f - sink;
                queen.transform.position = pos;
                // Her bell rows like any jelly's (the shader and Jellyfish.Animate); she flashes with
                // each call or lash. (No more squashing the whole body or spinning it: that fought the
                // bell's own stroke and looked like a twitching umbrella.)
                queen.transform.localScale = baseScale * fade;
                queen.transform.rotation = Quaternion.identity;
                if (queenBody != null && dt > 0f)
                {
                    // How she moves through the water: sideways drift and closing in / falling back.
                    Vector3 swim = new Vector3((pos.x - was.x) / dt, (pos.y - was.y) / dt * 0.3f, (distance - wasDistance) / dt);
                    queenBody.Animate(dt, swim, pulse * pulse * 1.2f);
                }
                if (body != null) body.transform.position = pos;
                yield return null;
            }
        }

        public override IEnumerator Phase(int phase, BossDirector d)
        {
            switch (phase)
            {
                case 0: yield return Bloom(d); break;
                case 1:
                    lashing = true;
                    for (int i = 0; i < 5 + Mathf.Min(2, d.Rage); i++) { yield return Sweep(d, i); yield return BossDirector.Pause(0.5f); }
                    lashing = false;
                    break;
                default:
                    lashing = true;
                    yield return Sink(d);
                    lashing = false;
                    break;
            }
        }

        IEnumerator Bloom(BossDirector d)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            if (enc == null || enc.moonJelly == null) yield break;
            // She falls back first, so each row rises far enough ahead to look for its gap.
            wantDistance = Far;
            while (distance < Far - 1f) yield return null;
            var bloom = new List<Obstacle>();
            float gapX = Mathf.Clamp(SeaEventDirector.BoatX + GameRandom.Encounter.Range(-8f, 8f), -BossKit.Lane * 0.6f, BossKit.Lane * 0.6f);
            for (int band = 0; band < 4; band++)
            {
                if (band > 0) gapX = Mathf.Clamp(gapX + GameRandom.Encounter.Range(-10f, 10f), -BossKit.Lane * 0.6f, BossKit.Lane * 0.6f);
                float z = pos.z - 4f;   // they rise from beneath her
                gapX = OrbPlacement.OpenGap(gapX, z + 2.5f, 5.5f, 6f, BossKit.Lane * 0.6f);   // (never where a rock already is)
                for (float x = -BossKit.Lane - 2f; x <= BossKit.Lane + 2f; x += 2.7f)
                {
                    float at = x + GameRandom.Encounter.Range(-0.6f, 0.6f);
                    if (Mathf.Abs(at - gapX) < 3.1f) continue;
                    Jellyfish j = d.Minion<Jellyfish>(enc.moonJelly, new Vector3(at, 0f, z + GameRandom.Encounter.Range(0f, 5f)));
                    if (j == null) continue;
                    j.BeginDrift(Vector3.zero);
                    if (GameRandom.Encounter.Value < 0.8f) j.BeginSting();
                    bloom.Add(j);
                }
                BossKit.Orb(new Vector3(gapX, 0f, z + 2f));
                pulse = 1f;
                SeaEventDirector.Ripple(pos, 8f, 2f, 1.5f);
                yield return BossDirector.Pause(3.2f);
            }
            wantDistance = Near;   // she follows her last row back in
            yield return d.WaitGone(bloom, 15f);
        }

        // A row of lights drifts in to the boat's row; when it arrives the tentacles lash down everywhere but the gap.
        IEnumerator Sweep(BossDirector d, int i)
        {
            float warn = BossDirector.Telegraph * 1.5f + 0.5f;
            float width = i < 2 ? 8.5f : 6f;
            const float Reach = 10f;   // the furthest the gap may be from the boat: there is time to get there
            float edge = BossKit.Lane - width * 0.5f, boatX = Mathf.Clamp(SeaEventDirector.BoatX, -edge, edge);
            float gap = Mathf.Clamp(boatX + GameRandom.Encounter.Range(-Reach, Reach), -edge, edge);
            float z = SeaEventDirector.BoatZ + BossKit.Tide * warn;
            // Never where a rock is, nor just in front of the row, where the boat waits for it.
            gap = OrbPlacement.OpenGapNear(gap, z - 1f, 4f, Mathf.Max(-edge, boatX - Reach), Mathf.Min(edge, boatX + Reach));
            for (float x = -BossKit.Lane - 2f; x <= BossKit.Lane + 2f; x += 2f)
                if (Mathf.Abs(x - gap) > width * 0.5f) d.Props.Glow(new Vector3(x, 0.25f, z), Lash, 0.5f, warn + 0.15f, Vector3.zero, 1.6f, 0.4f, PropShape.Shard);
            d.Props.Column(new Vector3(gap - width * 0.5f, 0f, z), Safe, 0.25f, 3f, warn + 0.3f);
            d.Props.Column(new Vector3(gap + width * 0.5f, 0f, z), Safe, 0.25f, 3f, warn + 0.3f);
            pulse = 1f;
            float start = Time.time;
            while (Time.time - start < warn)
            {
                LittleStar.Guide(new Vector3(gap, 0f, z - BossKit.Tide * (Time.time - start)), PhaseHint(1), LittleStar.Mood.Go, true);
                BossDirector.Warn(new Vector3(SeaEventDirector.BoatX, 0f, z - BossKit.Tide * (Time.time - start)), (Time.time - start) / warn, warn - (Time.time - start), Mathf.Max(0f, Mathf.Abs(SeaEventDirector.BoatX - gap) - width * 0.5f + 0.5f));
                yield return null;
            }
            // The lash.
            float row = SeaEventDirector.BoatZ;
            for (float x = -BossKit.Lane - 2f; x <= BossKit.Lane + 2f; x += 3f)
                if (Mathf.Abs(x - gap) > width * 0.5f) d.Props.Column(new Vector3(x, 0f, row), Sting, 0.3f, 2.5f, 0.45f);
            SeaEventDirector.Ripple(new Vector3(SeaEventDirector.BoatX, 0f, row), 6f, 2f, 0.8f);
            BossKit.Cue(AudioManager.SeaCue.MediumSplash, BossKit.Boat, 0.8f);
            if (Mathf.Abs(SeaEventDirector.BoatX - gap) > width * 0.5f) d.StrikeAt(BossKit.Boat, 1f, 0.18f);
        }

        IEnumerator Sink(BossDirector d)
        {
            wantDistance = 11f; wantSink = 0.9f;
            var halo = d.Props.Ring(pos, 5.5f, Safe, 0f, 14);
            foreach (var p in halo) p.withTide = false;
            float start = Time.time;
            int orbs = 0;
            while (Time.time - start < 4.5f)
            {
                float t = Time.time - start;
                for (int k = 0; k < halo.Count; k++)
                {
                    float a = k / (float)halo.Count * Mathf.PI * 2f + t * 0.6f;
                    if (halo[k].Alive) halo[k].t.position = pos + new Vector3(Mathf.Cos(a) * 5.5f, 0.3f - pos.y, Mathf.Sin(a) * 5.5f);
                }
                if (orbs < 2 && t > 1f + orbs * 1.5f) { orbs++; BossKit.Orb(pos + new Vector3(GameRandom.Encounter.Range(-6f, 6f), 0f, -6f)); }
                yield return null;
            }
            foreach (var p in halo) d.Props.Kill(p);
            // She stings the water under her as she rises.
            Vector3 at = new Vector3(pos.x, 0f, pos.z);
            float warn = BossDirector.Telegraph + 0.4f;
            var ring = d.Props.Ring(at, 5f, Sting, warn + 0.1f, 16);
            foreach (var p in ring) p.withTide = false;
            float s = Time.time;
            while (Time.time - s < warn) { BossDirector.Warn(at, (Time.time - s) / warn, warn - (Time.time - s), 5.2f); yield return null; }
            pulse = 1f;
            d.Props.Column(at, Sting, 5f, 1.2f, 0.5f);
            SeaEventDirector.Ripple(at, 8.5f, 3f, 1.2f);
            d.StrikeAt(at, 5f, 0.2f);
            wantDistance = 34f; wantSink = 0f;
            // As she rises she lashes once more across the lane.
            yield return Sweep(d, 3);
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
            wantDistance = 40f; wantSink = 3f;
            while (queen != null && Time.time - start < 2.5f)
            {
                fade = 1f - (Time.time - start) / 2.5f * 0.9f;
                yield return null;
            }
        }
    }
}
