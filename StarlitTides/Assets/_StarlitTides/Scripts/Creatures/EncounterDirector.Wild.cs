// EncounterDirector, the newcomers: how each zone's own creature or trap (WildLife) is laid out when it comes.
//
// Every layout leaves a way through that the boat can reach, and the first one of a zone is the plain version.
// The traps keep their water clear of other rocks (ObstacleCourse.Reserve); the squid want rocks about.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public partial class EncounterDirector
    {
        static bool IsOctopus(EncounterKind kind) { return kind >= EncounterKind.Ringlets && kind <= EncounterKind.Dumbos; }

        static Wild? WildOf(EncounterKind kind)
        {
            switch (kind)
            {
                case EncounterKind.MoonTerns: return Wild.Tern;
                case EncounterKind.MoonWells: return Wild.MoonWell;
                case EncounterKind.FlyingFish: return Wild.FlyingFish;
                case EncounterKind.FrozenShip: return Wild.FrozenShip;
                case EncounterKind.StormOarfish: return Wild.Oarfish;
                case EncounterKind.GlassSquid: return Wild.GlassSquid;
                case EncounterKind.BlackSmokers: return Wild.Smoker;
                default: return null;
            }
        }

        static void PrewarmWild(VoyageDirector.Zone zone)
        {
            if (zone == null || zone.encounters == null) return;
            foreach (var e in zone.encounters) { Wild? w = WildOf(e.kind); if (w.HasValue) WildLife.Prewarm(w.Value); }
        }

        IEnumerator RunWild(EncounterKind kind, VoyageDirector voyage)
        {
            switch (kind)
            {
                case EncounterKind.MoonTerns: return MoonTerns(voyage);
                case EncounterKind.MoonWells: return MoonWells(voyage);
                case EncounterKind.FlyingFish: return Curtains(voyage);
                case EncounterKind.FrozenShip: return FrozenShips(voyage);
                case EncounterKind.StormOarfish: return Oarfish(voyage);
                case EncounterKind.GlassSquid: return SquidShoal(voyage);
                default: return Smokers(voyage);
            }
        }

        // How crowded the water gets while each is on (1 = as usual).
        static float WildFiller(EncounterKind kind)
        {
            switch (kind)
            {
                case EncounterKind.GlassSquid: return 1f;
                case EncounterKind.MoonTerns: return 0.8f;
                case EncounterKind.FlyingFish: return 0.45f;
                default: return 0.35f;
            }
        }

        // Later in a zone, or on a later voyage, the fuller version.
        static bool Fuller(VoyageDirector voyage) { return voyage.ZoneProgress > 0.5f || voyage.Voyage > 1; }

        // Traps are laid beyond where the rocks appear, in water kept free for them.
        const float TrapLead = 22f;

        static void KeepClear(float fromZ, float length)
        {
            if (ObstacleCourse.Instance != null) ObstacleCourse.Instance.Reserve(new Vector3(0f, 0f, fromZ + length * 0.5f), PlayArea.ObstacleHalfWidth + 2f, length * 0.5f);
        }

        // ------------------------------------------------------------------ Lantern Bay

        IEnumerator MoonTerns(VoyageDirector voyage)
        {
            int count = Fuller(voyage) ? 3 : 2;
            var flock = new List<MoonTern>();
            float side = Side;
            for (int i = 0; i < count; i++, side = -side)
            {
                MoonTern t = WildLife.Spawn<MoonTern>(Wild.Tern, new Vector3(side * (Lane + 8f + i * 3f), 0f, BoatZ + 34f + i * 5f));
                if (t != null) flock.Add(t);
                yield return new WaitForSeconds(0.9f);
            }
            Tip("Thieves! Sail under one to get your light back");
            yield return WaitForPod(flock, 26f);
        }

        // ------------------------------------------------------------------ Glow Reef

        IEnumerator MoonWells(VoyageDirector voyage)
        {
            // Rows of wells, each with coral on one side of it and, now and then, an orb on the other.
            int rows = Fuller(voyage) ? 3 : 2;
            const float between = 19f;
            float z0 = spawnZ + TrapLead;
            KeepClear(z0 - 8f, rows * between + 12f);
            var field = new List<MoonWell>();
            for (int r = 0; r < rows; r++)
            {
                float shift = GameRandom.Encounter.Range(-3f, 3f);
                for (int g = -1; g <= 1; g++)
                {
                    float x = g * 14.5f + shift, z = z0 + r * between + GameRandom.Encounter.Range(-3f, 3f), side = Side;
                    MoonWell w = WildLife.Spawn<MoonWell>(Wild.MoonWell, new Vector3(x, 0f, z));
                    if (w != null) field.Add(w);
                    GameObject coral = ObstacleKit.Template(GameRandom.Encounter.Value < 0.5f ? Piece.CoralMound : Piece.CoralFan);
                    float cx = x + side * GameRandom.Encounter.Range(6f, 7f);
                    if (coral != null && Mathf.Abs(cx) < Lane) PoolManager.Spawn(coral, new Vector3(cx, 0f, z + 4.5f), Quaternion.Euler(0f, GameRandom.Encounter.Range(0f, 360f), 0f));
                    if (g == 0 && SeaEventDirector.Instance != null) SeaEventDirector.Instance.SpawnOrb(new Vector3(x - side * 6f, 0f, z + 5.5f));
                }
            }
            Tip("Moon wells throw you sideways!");
            yield return WaitForPod(field, (z0 + rows * between + 30f) / Tide + 4f);
        }

        // ------------------------------------------------------------------ Sunset Channel

        IEnumerator Curtains(VoyageDirector voyage)
        {
            int rows = Fuller(voyage) ? 3 : 2;
            float width = Mathf.Lerp(9f, 7f, AttackDirector.Heat);
            float dir = Side, gap = BoatX;
            var shoal = new List<FlyingFish>();
            for (int i = 0; i < rows; i++)
            {
                if (i > 0) yield return new WaitForSeconds(2.3f);
                float z = BoatZ + 72f;
                // Within a comfortable steer of the last gap, and never where a rock drifts in the same row.
                float reach = i == 0 ? 14f : 11f, wanted = gap;
                gap = Mathf.Clamp(gap, -Lane * 0.6f, Lane * 0.6f);
                for (int attempt = 0; attempt < 14; attempt++)
                {
                    float x = Mathf.Clamp(wanted + GameRandom.Encounter.Range(-reach, reach), -PlayArea.HalfWidth + 5f, PlayArea.HalfWidth - 5f);
                    if (attempt < 8 && Mathf.Abs(x - wanted) < 5f) continue;
                    if (RowTaken(x, z, width * 0.5f)) continue;
                    gap = x;
                    break;
                }
                // (The last word: it knows where a drifting log will be, and finds a spot when those tries didn't.)
                float bank = PlayArea.HalfWidth - 5f;
                gap = OrbPlacement.OpenGapNear(gap, z, 4f, Mathf.Clamp(wanted - reach, -bank, bank), Mathf.Clamp(wanted + reach, -bank, bank));
                FlyingFish f = WildLife.Spawn<FlyingFish>(Wild.FlyingFish, new Vector3(BoatX, 0f, z));
                if (f != null) { f.Begin(gap, width, dir * GameRandom.Encounter.Range(3.4f, 4.8f)); shoal.Add(f); }
                dir = -dir;
            }
            Tip("The gap moves with the fish!");
            yield return WaitForPod(shoal, 14f);
        }

        static bool RowTaken(float x, float z, float half)
        {
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || o.IsCreature || o.lightDamage <= 0f) continue;
                Vector3 p = o.transform.position;
                if (Mathf.Abs(p.z - z) < o.radius + 4f && Mathf.Abs(p.x - x) < o.radius + half - 0.5f) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ Orca Strait

        IEnumerator FrozenShips(VoyageDirector voyage)
        {
            int count = Fuller(voyage) ? 2 : 1;
            const float between = 46f;
            float z0 = spawnZ + TrapLead, side = Side;
            KeepClear(z0 - 12f, (count - 1) * between + 34f);
            var ships = new List<FrozenShip>();
            for (int i = 0; i < count; i++, side = -side)
            {
                // A little off the middle, falling across the wider side.
                Vector3 p = new Vector3(-side * GameRandom.Encounter.Range(2f, 7f), 0f, z0 + i * between);
                FrozenShip s = WildLife.Spawn<FrozenShip>(Wild.FrozenShip, p);
                if (s == null) continue;
                s.Begin(side);
                ships.Add(s);
                if (SeaEventDirector.Instance != null)
                    for (int k = 0; k < 3; k++) SeaEventDirector.Instance.SpawnOrb(p + new Vector3(side * 6f, 0f, 6f + k * 3.4f));
            }
            Tip("That mast is falling! Go around it");
            yield return WaitForPod(ships, (z0 + count * between + 30f) / Tide + 3f);
        }

        // ------------------------------------------------------------------ Storm Reach

        IEnumerator Oarfish(VoyageDirector voyage)
        {
            int rows = Fuller(voyage) ? 2 : 1;
            const float between = 44f;
            float z0 = spawnZ + TrapLead;
            KeepClear(z0 - 8f, (rows - 1) * between + 30f);
            var all = new List<StormOarfish>();
            for (int r = 0; r < rows; r++)
            {
                float z = z0 + r * between, middle = GameRandom.Encounter.Range(-2.5f, 2.5f);
                var row = new StormOarfish[3];
                for (int i = 0; i < 3; i++)
                {
                    row[i] = WildLife.Spawn<StormOarfish>(Wild.Oarfish, new Vector3(middle + (i - 1) * 17f, 0f, z));
                    if (row[i] != null) all.Add(row[i]);
                }
                if (row[0] == null || row[1] == null || row[2] == null) continue;
                // One span is dark as the row reaches a boat that holds its speed; the other half a beat later.
                float arrive = Time.time + (z - BoatZ) / Tide, half = GameRandom.Encounter.Value < 0.5f ? 0f : StormOarfish.HalfBeat;
                row[0].Hold(row[1], arrive + half);
                row[1].Hold(row[2], arrive + StormOarfish.HalfBeat - half);
                row[2].Hold(null, arrive);
            }
            Tip("Cross when the lightning goes dark!");
            yield return WaitForPod(all, (z0 + rows * between + 30f) / Tide + 4f);
        }

        // ------------------------------------------------------------------ Aurora Deep

        IEnumerator SquidShoal(VoyageDirector voyage)
        {
            int count = Fuller(voyage) ? 8 : 6;
            var shoal = new List<GlassSquid>();
            float from = BoatX + Side * 9f;
            for (int i = 0; i < count; i++)
            {
                GlassSquid s = WildLife.Spawn<GlassSquid>(Wild.GlassSquid, new Vector3(from + GameRandom.Encounter.Range(-4f, 4f), 0f, BoatZ + 30f + i * 1.8f));
                if (s == null) continue;
                s.Begin(i, count);
                shoal.Add(s);
            }
            Tip("Dash to shake them off!");
            yield return WaitForPod(shoal, 24f);
        }

        // ------------------------------------------------------------------ Kraken Hollow

        IEnumerator Smokers(VoyageDirector voyage)
        {
            int rows = Fuller(voyage) ? 2 : 1;
            const float between = 54f, step = 5.3f;
            const int perRow = 6;
            float z0 = spawnZ + TrapLead, side = Side;
            KeepClear(z0 - 10f, (rows - 1) * between + 44f);
            var all = new List<BlackSmoker>();
            for (int r = 0; r < rows; r++, side = -side)
            {
                // The row reaches in from one edge; the open water is at the other.
                float z = z0 + r * between, from = Time.time - GameRandom.Encounter.Range(0f, perRow * BlackSmoker.Beat);
                for (int i = 0; i < perRow; i++)
                {
                    Vector3 p = new Vector3(side * (PlayArea.HalfWidth - 0.5f - i * step), 0f, z + GameRandom.Encounter.Range(-0.6f, 0.6f));
                    BlackSmoker s = WildLife.Spawn<BlackSmoker>(Wild.Smoker, p);
                    if (s == null) continue;
                    s.Begin(i, perRow, from);
                    all.Add(s);
                }
                // For whoever comes over: light where the boat comes down.
                if (SeaEventDirector.Instance != null)
                    for (int k = 0; k < 3; k++) SeaEventDirector.Instance.SpawnOrb(new Vector3(side * 8f, 0f, z + 25f + k * 3.6f));
            }
            Tip("Ride a glowing vent over the rocks!", LittleStar.Mood.Go);
            yield return WaitForPod(all, (z0 + rows * between + 30f) / Tide + 3f);
        }
    }
}
