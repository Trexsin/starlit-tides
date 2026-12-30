// Sunset Channel's sea events.
//
//   RogueWave  the sea heaves (a big swell) and a wall of glowing water rolls
//              down the lane, faster than the tide, with one gap marked by two
//              lights. Three walls, each gap a reachable step from the last. A
//              dash goes straight through (it makes the boat untouchable).
//   BaitBall   a ball of silver fish swirls down one side of the lane, ringed
//              by orbs (XP). Dolphins (and later a manta) dive through it on
//              their way across your path: grab the orbs, dodge the hunters.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class RogueWave : SeaEvent
    {
        public override string Title { get { return "Rogue Wave"; } }
        public override Prize Prize { get { return Prize.Ward; } }
        public override string Hint { get { return "Find the gap, or dash through!"; } }
        public override bool Danger { get { return true; } }
        public override Color Tint { get { return new Color(1f, 0.72f, 0.5f); } }

        const float Surge = 11f;                 // how much faster than the tide the walls roll in (was 6)
        const float HeaveTime = 1.4f;            // the swell builds before each wall (was 2.5 s)
        const float WallGap = 3.2f;              // seconds between walls (was 4.5)
        const float WallGlow = 0.4f;             // the walls' crest and sea glow, so the gap doesn't shine out from afar
        static readonly Color GapLight = new Color(0.6f, 0.34f, 0.12f);  // faint gap markers (first 3, 1.7, 0.6, then 1.5, 0.85, 0.3)

        public override IEnumerator Run(SeaEventDirector d)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            WhaleEvent whale = enc != null ? enc.giantWhale : null;
            if (whale == null || whale.waveSegmentPrefab == null) yield break;
            DifficultyManager difficulty = DifficultyManager.Instance;
            if (difficulty != null) difficulty.FillerScale = 0.5f;

            float width = whale.segmentWidth;
            float lane = SeaEventDirector.Lane * 2f;
            int segments = Mathf.RoundToInt(lane / width);
            int gap = GameRandom.Encounter.Range(segments / 4, segments - segments / 4 - 1);
            for (int wall = 0; wall < 3; wall++)
            {
                // The sea heaves before each wall.
                yield return Heave(HeaveTime, 0.55f);
                if (AudioManager.Instance != null)
                    AudioManager.Instance.PlayCue(AudioManager.SeaCue.WaveSweep, new Vector3(0f, 0f, SeaEventDirector.BoatZ + 60f), 1f);

                float z = SeaEventDirector.SpawnZ - 10f;
                int last = gap, most = segments - 2;
                if (wall > 0) gap += GameRandom.Encounter.Range(-3, 4);
                gap = OrbPlacement.OpenSlot(gap, wall > 0 ? Mathf.Max(0, last - 3) : 0, wall > 0 ? Mathf.Min(most, last + 3) : most,
                                            -lane * 0.5f + width, width, width * 2f, z, Surge);   // (never where a rock will be)
                for (int i = 0; i < segments; i++)
                {
                    if (i == gap || i == gap + 1) continue;   // a two-segment gap
                    float x = -lane * 0.5f + width * (i + 0.5f);
                    GameObject go = PoolManager.Spawn(whale.waveSegmentPrefab, new Vector3(x, 0f, z), Quaternion.identity);
                    WhaleWave w = go != null ? go.GetComponent<WhaleWave>() : null;
                    if (w != null) { w.extraDrift = new Vector3(0f, 0f, -Surge); w.heightScale = 2.2f; w.glow = WallGlow; }
                }
                float left = -lane * 0.5f + width * gap, right = left + width * 2f;
                // Two faint lights mark the gap (no ripple: it lit the gap up from far off).
                d.Glow(new Vector3(left, 0.7f, z), GapLight, 0.55f, 10f, new Vector3(0f, 0f, -Surge), 0.8f, 0.35f, PropShape.Crystal);
                d.Glow(new Vector3(right, 0.7f, z), GapLight, 0.55f, 10f, new Vector3(0f, 0f, -Surge), 0.8f, 0.35f, PropShape.Crystal);
                yield return SeaEventDirector.Wait(WallGap);
            }
            yield return Heave(3f, 0f);
            yield return SeaEventDirector.Wait(3f);
            d.PaySurvived(0.15f, 1000f);
        }

        static IEnumerator Heave(float seconds, float to)
        {
            OceanController ocean = OceanController.Instance;
            if (ocean == null) yield break;
            float from = ocean.swell, t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / seconds;
                ocean.swell = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
        }

        public override void Cleanup(SeaEventDirector d)
        {
            if (OceanController.Instance != null) OceanController.Instance.swell = 0f;
            if (DifficultyManager.Instance != null) DifficultyManager.Instance.FillerScale = 1f;
        }
    }

    public class BaitBall : SeaEvent
    {
        public override string Title { get { return "Bait Ball"; } }
        public override Prize Prize { get { return Prize.Card; } }
        public override int Gather { get { return 12; } }
        public override string Hint { get { return "Grab the orbs, dodge the dolphins!"; } }
        public override Color Tint { get { return new Color(0.7f, 0.92f, 1f); } }

        static readonly Color Fish = new Color(1.3f, 1.7f, 2.3f), FishGlint = new Color(2.4f, 2.2f, 1.6f);

        class Ball
        {
            public Vector3 centre;
            public EventProps.Prop glow;
            public readonly List<EventProps.Prop> fish = new List<EventProps.Prop>();
            public readonly List<Vector4> orbit = new List<Vector4>();   // radius, speed, phase, height
            public bool hunted;
            public float side;
        }

        float lastSide = 1f;

        public override IEnumerator Run(SeaEventDirector d)
        {
            EncounterDirector enc = EncounterDirector.Instance;
            if (enc == null) yield break;
            var balls = new List<Ball>();
            var hunters = new List<SeaCreature>();
            float start = Time.time;
            int made = 0;
            while (Time.time - start < 32f)
            {
                if (made < 2 && Time.time - start >= made * 11f) { balls.Add(MakeBall(d, made)); made++; }

                bool anyBall = false;
                foreach (Ball b in balls)
                {
                    b.centre += Vector3.back * SeaEventDirector.Tide * Time.deltaTime;
                    if (b.centre.z < SeaEventDirector.BoatZ - 25f) { foreach (var f in b.fish) d.Kill(f); d.Kill(b.glow); continue; }
                    anyBall = true;
                    Swirl(b);
                    if (!b.hunted && b.centre.z - SeaEventDirector.BoatZ < 62f)
                    {
                        b.hunted = true;
                        SendHunters(enc, b, balls.IndexOf(b), hunters);
                    }
                }

                bool anyHunter = false;
                foreach (SeaCreature c in hunters) if (c != null && c.gameObject.activeInHierarchy) { anyHunter = true; break; }
                if (made >= 2 && !anyBall && !anyHunter) break;
                yield return null;
            }
            d.PayCaught(0.14f, 1000f);
        }

        Ball MakeBall(SeaEventDirector d, int index)
        {
            // The second ball comes down the other side.
            float side = index == 0 ? (GameRandom.Encounter.Value < 0.5f ? -1f : 1f) : -lastSide;
            lastSide = side;
            // Where the ring of orbs has open water round it.
            float x = side * GameRandom.Encounter.Range(SeaEventDirector.Lane * 0.25f, SeaEventDirector.Lane * 0.5f), inner = side * SeaEventDirector.Lane * 0.2f, outer = side * SeaEventDirector.Lane * 0.65f;
            OrbPlacement.ClearX(ref x, SeaEventDirector.SpawnZ, 5f, 5f, Mathf.Min(inner, outer), Mathf.Max(inner, outer));
            if (ObstacleCourse.Instance != null) ObstacleCourse.Instance.Reserve(new Vector3(x, 0f, SeaEventDirector.SpawnZ), 5.5f, 5.5f);
            var b = new Ball { side = side, centre = new Vector3(x, 0.4f, SeaEventDirector.SpawnZ) };
            // A soft glow inside the ball, then the fish churning around it.
            b.glow = d.Glow(b.centre, new Color(0.22f, 0.42f, 0.7f), 3.6f, 0f, Vector3.zero, 0.35f, 1.1f);
            if (b.glow != null) b.glow.withTide = false;
            for (int i = 0; i < 36; i++)
            {
                EventProps.Prop p = d.Glow(b.centre, i % 5 == 0 ? FishGlint : Fish, GameRandom.Encounter.Range(0.55f, 0.85f), 0f, Vector3.zero, 1.3f, 1f, PropShape.Fish);
                if (p == null) continue;
                p.withTide = false;   // moved by the swirl
                b.fish.Add(p);
                b.orbit.Add(new Vector4(GameRandom.Encounter.Range(1.2f, 2.8f), GameRandom.Encounter.Range(1.6f, 3.2f) * (GameRandom.Encounter.Value < 0.5f ? -1f : 1f),
                                        GameRandom.Encounter.Range(0f, 6.28f), GameRandom.Encounter.Range(-0.5f, 0.6f)));
            }
            // A ring of orbs around the ball.
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                d.SpawnOrb(new Vector3(b.centre.x + Mathf.Cos(a) * 4.5f, 0f, b.centre.z + Mathf.Sin(a) * 4.5f), 1.2f);
            }
            SeaEventDirector.Ripple(b.centre, 4f, 2f, 2f);
            return b;
        }

        static void Swirl(Ball b)
        {
            float t = Time.time;
            if (b.glow != null && b.glow.Alive) b.glow.t.position = b.centre + Vector3.up * 0.2f;
            for (int i = 0; i < b.fish.Count; i++)
            {
                EventProps.Prop f = b.fish[i];
                if (!f.Alive) continue;
                Vector4 o = b.orbit[i];
                float a = o.z + t * o.y;
                // A tilted orbit per fish: the ball churns rather than spins flat.
                Vector3 offset = new Vector3(Mathf.Cos(a) * o.x, o.w + Mathf.Sin(a * 0.7f + o.z) * 0.4f, Mathf.Sin(a) * o.x * 0.8f);
                f.t.position = b.centre + offset;
            }
            if (Random.value < 0.08f) SeaEventDirector.Ripple(b.centre + new Vector3(Random.Range(-1.5f, 1.5f), 0f, Random.Range(-1.5f, 1.5f)), 1.6f, 1.2f, 0.8f);
        }

        // The hunters come from the ball's side and dive through it on their way across your path.
        static void SendHunters(EncounterDirector enc, Ball b, int index, List<SeaCreature> hunters)
        {
            float side = Mathf.Sign(b.centre.x == 0f ? 1f : b.centre.x);
            int count = 3;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = new Vector3(side * (SeaEventDirector.Lane + 8f + i * 1.8f), 0f, SeaEventDirector.BoatZ + 26f + i * 4f);
                SeaCreature dlp = SeaEventDirector.Spawn<SeaCreature>(enc.dolphin, p);
                if (dlp == null) continue;
                dlp.BeginPodPass(side, i, 1);
                hunters.Add(dlp);
            }
            if (index > 0 && enc.manta != null)
            {
                SeaCreature m = SeaEventDirector.Spawn<SeaCreature>(enc.manta, new Vector3(side * (SeaEventDirector.Lane + 4f), 0f, SeaEventDirector.BoatZ + 40f));
                if (m != null) { m.BeginBreacher(side, 1); hunters.Add(m); }
            }
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.DolphinCall, b.centre, 0.9f);
        }
    }
}
