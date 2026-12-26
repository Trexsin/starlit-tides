// The roaming sea events about risking light (see RoamingEvents.cs for the others).
//
//   MoonlitMarket   buy: rafts with stalls drift in, each with something for sale. The price is light.
//   LightThief      hunt: a sly fish snatches some of your light and runs. Catch it three times when it
//                   tires and falls back, and it gives up more than it took.
//   CursedTreasure  push your luck: a chest fills with better treasure the longer you sail behind it,
//                   and the curse strikes faster and faster. Steer away to keep what is in it.

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace StarlitTides
{
    // ------------------------------------------------------------------------ Moonlit Market
    public class MoonlitMarket : RoamingEvent
    {
        public override string Title { get { return "Moonlit Market"; } }
        public override string Hint { get { return "Sail into a stall to buy with your light, or pass between them"; } }
        public override Color Tint { get { return new Color(1f, 0.8f, 0.55f); } }
        public override bool SeaLashes { get { return false; } }   // they are here to sell
        public override string Progress(SeaEventDirector d) { return forSale; }

        struct Ware { public Prize prize; public float price; public Ware(Prize p, float c) { prize = p; price = c; } }
        static readonly Ware[] Small = { new Ware(Prize.Ward, 0.12f), new Ware(Prize.Starburst, 0.1f), new Ware(Prize.Recharge, 0.12f), new Ware(Prize.Bright, 0.15f), new Ware(Prize.Calm, 0.15f) };
        static readonly Ware[] Fine = { new Ware(Prize.Card, 0.35f), new Ware(Prize.Pearl, 0.4f) };

        const int Rows = 2;
        const float Spacing = 11f, Door = 3.4f, Keep = 0.06f;   // light you can't spend: the lantern stays lit
        string forSale = "";

        class Stall { public Ware ware; public EventProps.Prop raft, good; public float x; }

        public override IEnumerator Run(SeaEventDirector d)
        {
            Filler(0.3f);
            int bought = 0, fine = GameRandom.Encounter.Range(0, Fine.Length);
            var small = new List<Ware>(Small);
            for (int i = small.Count - 1; i >= 0; i--)
                if (SeaPrizes.Offered(small[i].prize) != small[i].prize) small.RemoveAt(i);   // nothing that would be no use
            for (int row = 0; row < Rows; row++)
            {
                // One fine thing and two small ones, in any order.
                var wares = new List<Ware>();
                for (int i = 0; i < 2 && small.Count > 0; i++) { int k = GameRandom.Encounter.Range(0, small.Count); wares.Add(small[k]); small.RemoveAt(k); }
                wares.Insert(GameRandom.Encounter.Range(0, wares.Count + 1), Fine[(fine + row) % Fine.Length]);

                float z = SeaEventDirector.SpawnZ + 22f;   // past the spawn row, so rocks can be kept out of the way
                float centre = Rand(-3f, 3f);
                var stalls = new List<Stall>();
                forSale = "";
                for (int i = 0; i < wares.Count; i++)
                {
                    var s = new Stall { ware = wares[i], x = centre + (i - (wares.Count - 1) * 0.5f) * Spacing };
                    GameObject go = ObstacleKit.MarketRaft(row * 3 + i);
                    if (go == null) yield break;
                    go.transform.position = new Vector3(s.x, 0f, z);
                    Label(go.transform, s.ware);
                    s.raft = d.Props.Adopt(go, 0.05f);
                    Color c = SeaPrizes.Tint(s.ware.prize);
                    s.good = d.Glow(new Vector3(s.x, 2f, z - 0.9f), new Color(c.r * 1.8f, c.g * 1.8f, c.b * 1.8f), 0.95f, 0f, default(Vector3), 1.2f, 0.8f, SeaPrizes.Shape(s.ware.prize));
                    if (ObstacleCourse.Instance != null) ObstacleCourse.Instance.Reserve(new Vector3(s.x, 0f, z), 4f, 9f);
                    stalls.Add(s);
                    forSale += (i > 0 ? "   •   " : "") + SeaPrizes.Coloured(s.ware.prize) + " " + Mathf.RoundToInt(s.ware.price * 100f) + "%";
                }
                Cue(AudioManager.SeaCue.RingFlash, new Vector3(centre, 0f, z), 0.4f);

                bool traded = false;
                while (z > BoatZ - 4f)
                {
                    z -= Tide * Time.deltaTime;
                    if (!traded && Mathf.Abs(z - 1f - BoatZ) < 2.2f)
                        foreach (Stall s in stalls)
                        {
                            if (Mathf.Abs(s.x - BoatX) > Door) continue;
                            traded = true;   // one try a row
                            if (Buy(d, s)) bought++;
                            break;
                        }
                    yield return null;
                }
                forSale = row + 1 < Rows ? "more rafts are coming" : "the market drifts by";
                yield return SeaEventDirector.Wait(1f);
            }
            if (bought == 0) Say("The market drifts by");
        }

        static bool Buy(SeaEventDirector d, Stall s)
        {
            GameManager game = GameManager.Instance;
            LightMeter meter = game != null ? game.lightMeter : null;
            if (meter == null) return false;
            if (meter.Value < s.ware.price + Keep) { Say("<color=#FFB0A0>NOT ENOUGH LIGHT</color>"); return false; }
            meter.Spend(s.ware.price);
            Say("SOLD  <size=60%>" + SeaPrizes.Coloured(s.ware.prize) + " for " + Mathf.RoundToInt(s.ware.price * 100f) + "% light</size>");
            Vector3 at = s.good.Alive ? s.good.t.position : new Vector3(s.x, 1f, BoatZ);
            SeaEventDirector.Burst(at);
            AbilityFx.Motes(at, 16, SeaPrizes.Tint(s.ware.prize) * 1.5f, 1.4f, 2f);
            d.Kill(s.good);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCardPicked();
            d.WinPrize(s.ware.prize);
            return true;
        }

        // The name and the price on a board over the stall.
        static void Label(Transform raft, Ware ware)
        {
            HudView hud = HudView.Instance;
            var go = new GameObject("Price", typeof(RectTransform));
            go.transform.SetParent(raft, false);
            go.transform.localPosition = new Vector3(0f, 4.6f, -0.8f);
            TextMeshPro t = go.AddComponent<TextMeshPro>();
            if (hud != null && hud.scoreText != null) t.font = hud.scoreText.font;
            t.rectTransform.sizeDelta = new Vector2(12f, 3f);
            t.fontSize = 11f;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.lineSpacing = -18f;
            t.text = SeaPrizes.Coloured(ware.prize) + "\n<size=80%>" + Mathf.RoundToInt(ware.price * 100f) + "% light</size>";
        }
    }

    // ------------------------------------------------------------------------ Light Thief
    public class LightThief : RoamingEvent
    {
        public override string Title { get { return "Light Thief"; } }
        public override string Hint { get { return "It has your light! Run into it when it tires and falls back"; } }
        public override Color Tint { get { return new Color(1f, 0.55f, 0.85f); } }
        public override Prize Prize { get { return Prize.Starburst; } }
        public override int FromStage { get { return 1; } }
        public override string Progress(SeaEventDirector d) { return caught + " / " + Need + " catches" + (tired ? "  •  IT IS TIRED, GET IT" : ""); }

        const int Need = 3, Tries = 6;
        const float Steal = 0.15f, Grab = 2.6f;
        static readonly Color Skin = new Color(1.2f, 0.12f, 0.6f), Loot = new Color(1.6f, 1f, 0.2f);
        int caught;
        bool tired;

        EventProps.Prop body, loot;
        float x, z, vx, vz;

        public override IEnumerator Run(SeaEventDirector d)
        {
            Filler(0.7f);
            GameManager game = GameManager.Instance;
            LightMeter meter = game != null ? game.lightMeter : null;
            if (meter == null) yield break;
            float side = BoatX > 0f ? -1f : 1f;
            x = BoatX + side * 20f; z = BoatZ + 30f;
            body = d.Glow(new Vector3(x, 0.3f, z), Skin, 4f, 0f, Vector3.zero, 0.45f, 1f, PropShape.Fish);
            if (body == null) yield break;
            body.withTide = false;
            body.form = PropShape.Orb;   // turned here

            // It darts in and snatches a mouthful. Never the last of it.
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                Swim(Mathf.Lerp(x, BoatX, Ease(t / 1.6f)), Mathf.Lerp(z, BoatZ + 1f, Ease(t / 1.6f)), 30f, 0.12f);
                yield return null;
            }
            float took = Mathf.Min(Steal, meter.Value * 0.4f);
            meter.Spend(took);
            loot = d.Glow(body.t.position, Loot, 0.9f, 0f, Vector3.zero, 1.6f, 0.8f);
            if (loot != null) loot.withTide = false;
            Say("<color=#FF9AD8>IT TOOK " + Mathf.RoundToInt(took * 100f) + "% OF YOUR LIGHT</color>");
            SeaEventDirector.Burst(new Vector3(BoatX, 0.8f, BoatZ));
            SeaEventDirector.Ripple(new Vector3(BoatX, 0f, BoatZ), 5f, 2.4f, 1f);
            Cue(AudioManager.SeaCue.Jet, body.t.position, 0.9f);

            for (int run = 0; run < Tries && caught < Need; run++)
            {
                // It runs, zigzagging ahead...
                tired = false;
                float goal = Zig(x), zigAt = Time.time + 0.8f;
                float until = Time.time + Rand(1.9f, 2.5f);
                while (Time.time < until)
                {
                    if (Time.time >= zigAt) { goal = Zig(x); zigAt = Time.time + Rand(0.6f, 0.9f); }
                    Swim(goal, BoatZ + 14f, 26f, 0.3f);
                    yield return null;
                }
                // ...then tires and drops back beside you, edging away. Now.
                tired = true;
                float away = x >= BoatX ? 1f : -1f;
                if (Mathf.Abs(BoatX + away * 9f) > Reach) away = -away;
                float pace = 7f + caught * 1.3f, lane = Mathf.Clamp(BoatX + away * 8f, -Reach, Reach);
                until = Time.time + 3f;
                bool got = false;
                while (Time.time < until && !got)
                {
                    if (Mathf.Abs(z - BoatZ) < 5f) lane = Mathf.Clamp(lane + (x >= BoatX ? 1f : -1f) * pace * Time.deltaTime, -Reach, Reach);
                    Swim(lane, BoatZ + 0.5f, 22f, 0.22f);
                    Vector2 off = new Vector2(x - BoatX, z - BoatZ);
                    got = off.magnitude < Grab;
                    yield return null;
                }
                if (!got) continue;
                caught++;
                Vector3 at = body.t.position;
                meter.Add(took * 0.5f + 0.02f);
                SeaEventDirector.Burst(at);
                AbilityFx.Sparks(at, 26, Loot, 8f, 0.6f, 0.26f);
                AbilityFx.Flare(at + Vector3.up * 0.5f, 5f, Loot, 0.35f);
                SeaEventDirector.Ripple(at, 5f, 2.4f, 1f);
                Cue(AudioManager.SeaCue.MediumSplash, at, 0.8f);
                if (caught < Need) Say("GOT IT!  <size=60%>" + (Need - caught) + " more</size>");
            }
            tired = false;

            bool won = caught >= Need;
            if (won) { d.Kill(loot); SeaEventDirector.Burst(body.t.position); }
            Finish(d, won ? 1f : caught * 0.2f, won, won ? "<color=#FFD27A>THE THIEF GIVES IT ALL BACK</color>" : "The thief gets away");
            for (float t = 0f; t < 1.4f; t += Time.deltaTime) { Swim(x + (x > 0f ? 9f : -9f), BoatZ + 60f, 34f, 0.4f); yield return null; }
        }

        static float Zig(float from)
        {
            float to = from + GameRandom.Encounter.Sign * Rand(6f, 12f);
            return Mathf.Abs(to) > Reach ? from - Mathf.Sign(from) * Rand(6f, 12f) : to;
        }

        void Swim(float toX, float toZ, float speed, float smooth)
        {
            float dt = Mathf.Max(0.0001f, Time.deltaTime);
            x = Mathf.SmoothDamp(x, toX, ref vx, smooth, speed, dt);
            z = Mathf.SmoothDamp(z, toZ, ref vz, smooth * 1.6f, speed, dt);
            if (body == null || !body.Alive) return;
            Vector3 p = new Vector3(x, 0f, z);
            float hop = tired ? 0f : Mathf.Max(0f, Mathf.Sin(Time.time * 5.5f)) * 0.9f;
            p.y = AbilitySystem.WaterHeight(p) + 0.35f + hop;
            body.t.position = p;
            // Tired, it wallows from side to side.
            body.t.rotation = Quaternion.LookRotation(new Vector3(vx, tired ? 0f : Mathf.Cos(Time.time * 5.5f) * 3f, 11f)) * Quaternion.Euler(0f, Mathf.Sin(Time.time * (tired ? 5f : 13f)) * 9f, tired ? Mathf.Sin(Time.time * 4f) * 24f : 0f);
            if (loot != null && loot.Alive) loot.t.position = p + body.t.forward * 1.9f + Vector3.up * 0.25f;
        }
    }

    // ------------------------------------------------------------------------ Cursed Treasure
    public class CursedTreasure : RoamingEvent
    {
        public override string Title { get { return "Cursed Treasure"; } }
        public override string Hint { get { return "Stay behind the chest to fill it. Steer away to keep what is in it"; } }
        public override Color Tint { get { return new Color(1f, 0.78f, 0.35f); } }
        public override Prize Prize { get { return Prize.Card; } }
        public override int FromStage { get { return 1; } }
        public override bool SeaLashes { get { return false; } }   // the curse does its own striking
        public override string Progress(SeaEventDirector d)
        {
            if (tier == 0) return "stay close to fill it";
            return "holds " + (tier == 1 ? "LIGHT" : SeaPrizes.Coloured(Within(tier))) + (leaving ? ", taking it..." : ", steer away to keep it");
        }

        static Prize Within(int tier) { return tier >= 3 ? Prize.Card : tier == 2 ? Prize.Starburst : Prize.None; }

        static readonly float[] Full = { 0f, 5f, 11f, 19f };   // seconds beside it for each grade of treasure
        const float Near = 7f, Away = 11f, Ahead = 9f, Timeout = 38f;
        static readonly Color Curse = new Color(0.95f, 0.15f, 1.3f);
        int tier;
        bool leaving;

        public override IEnumerator Run(SeaEventDirector d)
        {
            Filler(0.35f);
            Transform lid, glow;
            GameObject go = ObstacleKit.Chest(out lid, out glow);
            if (go == null) yield break;
            float x0 = Mathf.Clamp(BoatX, -Reach * 0.5f, Reach * 0.5f), x = x0, z = BoatZ + 60f, phase = Rand(0f, 6.28f);
            go.transform.position = new Vector3(x, 0f, z);
            EventProps.Prop chest = d.Props.Adopt(go, -0.1f, false);

            float held = 0f, gone = 0f, open = 0f, nextStrike = Time.time + 3.5f, start = Time.time;
            int hits = d.HitsThisEvent;
            bool near = false;
            System.Func<bool> live = () => d.Current == this && chest.Alive;
            while (Time.time - start < Timeout)
            {
                float dt = Time.deltaTime, t = Time.time - start;
                // It wanders across the lane ahead of the boat.
                float want = Mathf.Clamp(x0 + Mathf.Sin(t * 0.42f + phase) * 7.5f + Mathf.Sin(t * 0.97f) * 2f, -Reach * 0.8f, Reach * 0.8f);
                x = Mathf.Lerp(x, want, 1f - Mathf.Exp(-1.5f * dt));
                z = Mathf.Lerp(z, BoatZ + Ahead, 1f - Mathf.Exp(-1.8f * dt));
                float off = Mathf.Abs(BoatX - x);
                near = off < Near && z - BoatZ < Ahead + 6f;
                if (near) held += dt;

                int now = 0;
                while (now + 1 < Full.Length && held >= Full[now + 1]) now++;
                if (d.HitsThisEvent > hits)
                {
                    // The curse landed: the best of it sinks back out of reach.
                    hits = d.HitsThisEvent;
                    if (now > 0) { now--; Say("<color=#D79BFF>THE CURSE TAKES SOME BACK</color>"); }
                    held = Full[now];
                }
                else if (now > tier)
                {
                    Vector3 at = chest.t.position + Vector3.up;
                    AbilityFx.Flare(at, 5f, new Color(2.4f, 1.7f, 0.6f), 0.4f);
                    AbilityFx.Motes(at, 16, new Color(2f, 1.4f, 0.5f), 1.2f, 2.4f);
                    if (AudioManager.Instance != null) AudioManager.Instance.PlayPerfectChain();
                }
                tier = now;
                if (tier >= Full.Length - 1) break;   // full: it is yours

                // Steering well away takes what is in it.
                leaving = tier > 0 && off > Away;
                gone = leaving ? gone + dt : 0f;
                if (gone > 0.7f) break;

                // The curse strikes at the boat, sooner and sooner the fuller the chest.
                if (Time.time >= nextStrike)
                {
                    float greed = Mathf.Clamp01(held / Full[Full.Length - 1]);
                    nextStrike = Time.time + Mathf.Lerp(2.5f, 1.25f, greed) - 0.2f * Mathf.Clamp01(AttackDirector.Heat);
                    float warn = BossDirector.Telegraph * 1.2f + 0.35f;
                    AttackDirector.AimMode aim = GameRandom.Encounter.Value < 0.3f + greed * 0.3f ? AttackDirector.AimMode.Read : AttackDirector.AimMode.Lead;
                    d.StartCoroutine(SeaEventDirector.Slam(d.Props, SeaEventDirector.AimX(warn, aim), 2.6f, Curse, warn, 0.11f, live, 13f));   // a dark star hangs over the place it will hit
                }

                open = Mathf.MoveTowards(open, Mathf.Clamp01(held / Full[Full.Length - 1]) * 0.8f + (near ? 0.12f : 0f), 0.8f * dt);
                Pose(chest, lid, glow, x, z, open, near);
                yield return null;
            }

            leaving = false;
            if (tier == 0) { Finish(d, 0f, false, "The chest sinks, empty"); yield break; }
            Prize prize = Within(tier);
            if (prize != Prize.None) d.WinPrize(prize);
            Finish(d, tier == 1 ? 0.7f : 1f, false, tier == 3 ? "<color=#FFD27A>THE WHOLE TREASURE</color>" : "The treasure is yours");
            // It bursts open and goes down.
            Vector3 top = chest.t.position + Vector3.up;
            AbilityFx.Sparks(top, 46, new Color(2.6f, 1.8f, 0.6f), 9f, 0.75f, 0.3f);
            SeaEventDirector.Burst(top);
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                open = Mathf.MoveTowards(open, 1.15f, 4f * Time.deltaTime);
                if (t > 0.5f) chest.lift -= 2.6f * Time.deltaTime;
                Pose(chest, lid, glow, x, z -= Tide * 0.4f * Time.deltaTime, open, true);
                yield return null;
            }
        }

        static void Pose(EventProps.Prop chest, Transform lid, Transform glow, float x, float z, float open, bool near)
        {
            if (!chest.Alive) return;
            chest.t.position = new Vector3(x, chest.t.position.y, z);
            chest.t.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.7f) * 4f, Mathf.Sin(Time.time * 0.6f) * 12f, Mathf.Cos(Time.time * 1.4f) * 4f);
            lid.localRotation = Quaternion.Euler(open * 95f, 0f, 0f);
            glow.localScale = Vector3.one * Mathf.Max(0.01f, open * 1.9f * (1f + 0.08f * Mathf.Sin(Time.time * 6f)));
            if (near && Random.value < 0.12f) AbilityFx.Motes(chest.t.position + Vector3.up * 0.9f, 1, new Color(1.8f, 1.2f, 0.4f), 0.7f, 1.8f, 0.3f);
        }
    }
}
