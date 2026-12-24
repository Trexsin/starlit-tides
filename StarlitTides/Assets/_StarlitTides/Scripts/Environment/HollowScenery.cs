// HollowScenery: Kraken Hollow's scenery set, built in code the first time it is needed (the editor-built
// zone sets stop at Aurora Deep, so no scene rebuild is needed).
//
//   near  28-52 m   den rocks whose octopus watches you go by, argonauts, glowing plankton
//   mid   55-95 m   sunken hulls wrapped in arms, argonaut flotillas, den islets
//   far  100-150 m  giant arms, 30-40 m tall, rising slowly out of the sea and sinking again
//                   (only between 15% and 88% of the zone: KrakenForeshadow says when)
//
// The near and mid pieces reuse the course pieces' looks (ObstacleKit), copied without their
// colliders or behaviour onto plain SeaDecor scenery.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static class HollowScenery
    {
        /// <summary>Kraken Hollow's index in AmbientSeaField.zoneSets.</summary>
        public const int SetIndex = 6;

        static Transform root;

        static Transform Root
        {
            get
            {
                if (root == null) { var r = new GameObject("Hollow Scenery Templates"); r.SetActive(false); root = r.transform; }
                return root;
            }
        }

        /// <summary>Builds the set, stopping after each piece so the work can be spread over frames.</summary>
        public static IEnumerator Build(AmbientSeaField field, System.Action<AmbientSeaField.ScenerySet> done)
        {
            var near = new List<GameObject>();
            var mid = new List<GameObject>();
            foreach (Piece p in new[] { Piece.Argonaut, Piece.DenRock, Piece.Hull, Piece.WrappedHull, Piece.DenIslet }) { ObstacleKit.Template(p); yield return null; }
            Add(near, FromPiece("Hollow Den Rock", Piece.DenRock, 1.7f, new Vector2(0.8f, 1.25f), false));
            yield return null;
            Add(near, FromPiece("Hollow Den Rock", Piece.DenRock, 1.7f, new Vector2(0.8f, 1.25f), false));
            yield return null;
            Add(near, FromPiece("Hollow Argonaut", Piece.Argonaut, 1.5f, new Vector2(0.85f, 1.15f), true, 6f));
            yield return null;
            GameObject plankton = Borrow(field, "Cyan") ?? Borrow(field, "Mint");
            Add(near, plankton);
            Add(mid, FromPiece("Hollow Wrapped Hull", Piece.WrappedHull, 1.8f, new Vector2(0.85f, 1.2f), true));
            yield return null;
            Add(mid, Flotilla());
            yield return null;
            Add(mid, FromPiece("Hollow Den Islet", Piece.DenIslet, 1.6f, new Vector2(0.8f, 1.2f), false));
            Add(mid, plankton);
            if (near.Count == 0 && mid.Count == 0) yield break;
            yield return null;
            GameObject giant = GiantArmDecor.Template(Root);

            AmbientSeaField.Band B(string n, List<GameObject> p, float from, float to, float spacing, float z)
            {
                return new AmbientSeaField.Band { name = n, prefabs = p.ToArray(), distance = new Vector2(from, to), spacing = spacing, spawnZ = z };
            }
            done(new AmbientSeaField.ScenerySet
            {
                name = "6 Kraken Hollow (built in code)",
                bands = new[]
                {
                    B("Near: dens, argonauts, plankton", near, 28f, 52f, 15f, 190f),
                    B("Mid: wrapped hulls, flotillas, den islets", mid, 55f, 95f, 30f, 230f),
                    B("Far: giant arms", new List<GameObject> { giant }, 100f, 150f, 90f, 280f),
                },
            });
        }

        static void Add(List<GameObject> list, GameObject go) { if (go != null) list.Add(go); }

        // A prefab from another zone's set whose name holds 'part' (the glowing algae make good plankton).
        static GameObject Borrow(AmbientSeaField field, string part)
        {
            if (field == null || field.zoneSets == null) return null;
            foreach (AmbientSeaField.ScenerySet set in field.zoneSets)
                if (set != null && set.bands != null)
                    foreach (AmbientSeaField.Band b in set.bands)
                        if (b.prefabs != null)
                            foreach (GameObject p in b.prefabs)
                                if (p != null && p.name.Contains("Algae") && p.name.Contains(part)) return p;
            return null;
        }

        static Transform CopyVisual(Piece piece, Transform parent, float scale)
        {
            GameObject t = ObstacleKit.Template(piece);
            Obstacle ob = t != null ? t.GetComponent<Obstacle>() : null;
            if (ob == null || ob.visual == null) return null;
            Transform v = Object.Instantiate(ob.visual, parent, false);
            v.name = "Visual";
            v.localPosition = ob.visual.localPosition * scale;
            v.localRotation = ob.visual.localRotation;
            v.localScale = ob.visual.localScale * scale;
            foreach (Collider c in v.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            return v;
        }

        static GameObject FromPiece(string name, Piece piece, float scale, Vector2 jitter, bool randomYaw, float rock = 0f)
        {
            GameObject t = ObstacleKit.Template(piece);
            Obstacle ob = t != null ? t.GetComponent<Obstacle>() : null;
            var go = new GameObject(name);
            go.transform.SetParent(Root, false);
            if (CopyVisual(piece, go.transform, scale) == null) { Object.Destroy(go); return null; }
            SeaDecor d = go.AddComponent<SeaDecor>();
            d.scaleRange = jitter;
            d.randomYaw = randomYaw;   // dens keep their mouths toward the boat
            d.rockAngle = rock;
            d.floatOffset = ob.floatOffset * scale;
            d.bobAmplitude = ob.bobAmplitude;
            d.followWaves = ob.followWaves;
            d.despawnX = 200f;
            d.despawnZ = -40f;
            return go;
        }

        // Four argonauts riding together in a loose group.
        static GameObject Flotilla()
        {
            var go = new GameObject("Hollow Argonaut Flotilla");
            go.transform.SetParent(Root, false);
            Vector3[] at = { new Vector3(0f, 0f, 0f), new Vector3(2.6f, 0f, 1.8f), new Vector3(-2.2f, 0f, 2.6f), new Vector3(0.8f, 0f, 4.4f) };
            int made = 0;
            for (int i = 0; i < at.Length; i++)
            {
                var holder = new GameObject("Argonaut " + i).transform;
                holder.SetParent(go.transform, false);
                holder.localPosition = at[i];
                holder.localRotation = Quaternion.Euler(0f, i * 73f, 0f);
                if (CopyVisual(Piece.Argonaut, holder, 1.3f - i * 0.08f) != null) made++;
            }
            if (made == 0) { Object.Destroy(go); return null; }
            SeaDecor d = go.AddComponent<SeaDecor>();
            d.scaleRange = new Vector2(0.9f, 1.1f);
            d.rockAngle = 5f;
            d.bobAmplitude = 0.08f;
            d.despawnX = 200f;
            d.despawnZ = -40f;
            return go;
        }
    }

    /// <summary>
    /// A giant arm far out at sea: it rises slowly out of the water, sways, curls and sinks again, in a
    /// slow cycle of its own. Its base always stays deep under the water, so only a whole arm ever shows.
    /// </summary>
    public class GiantArmDecor : DriftingObject
    {
        /// <summary>Whether the far arms may rise right now (KrakenForeshadow sets this).</summary>
        public static bool Allowed;

        const float Length = 46f;
        public TentacleRig rig;
        public Transform mount;

        float visible, cycle, offset, lean, amount;

        public static GameObject Template(Transform parent)
        {
            var go = new GameObject("Hollow Giant Arm");
            go.transform.SetParent(parent, false);
            GiantArmDecor g = go.AddComponent<GiantArmDecor>();
            g.followWaves = 0.3f;
            g.bobAmplitude = 0f;
            g.despawnX = 220f;
            g.despawnZ = -60f;
            g.mount = new GameObject("Mount").transform;
            g.mount.SetParent(go.transform, false);
            var shape = new TentacleRig.Shape
            {
                length = Length, baseRadius = 2.4f, tipRadius = 0.25f, taper = 0.8f, joints = 34, sides = 10,
                suckerSize = 0.5f, suckerSpacing = 2.6f, suckerTo = 0.85f, webWidth = 0f, seed = 777,
            };
            g.rig = TentacleRig.Create(g.mount, shape, OctopusKit.MaterialFor(OctopusKit.Kraken), "Giant Arm");
            if (g.rig.Renderer != null) g.rig.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        protected override void OnSpawned()
        {
            visible = Random.Range(28f, 38f);
            cycle = Random.Range(17f, 24f);
            offset = Random.Range(0f, cycle);
            lean = Random.Range(-14f, 6f);
            amount = 0f;
            // Suckers toward the lane, so the arm curls in over it.
            Vector3 inward = new Vector3(transform.position.x > 0f ? -1f : 1f, 0f, Random.Range(-0.4f, 0.4f)).normalized;
            if (mount != null) mount.rotation = Quaternion.LookRotation(Vector3.up, -inward);
            Apply();
        }

        protected override void Tick(float dt)
        {
            float ph = Mathf.Repeat(Time.time + offset, cycle);
            float up = ph < 6f ? Mathf.SmoothStep(0f, 1f, ph / 6f)
                     : ph < 11f ? 1f
                     : ph < 17f ? 1f - Mathf.SmoothStep(0f, 1f, (ph - 11f) / 6f) : 0f;
            // Once they may no longer rise, the ones that are up sink with the rest of their cycle.
            amount = Allowed ? up : Mathf.Min(amount, up);
            Apply();
        }

        void Apply()
        {
            if (rig == null || mount == null) return;
            bool show = amount > 0.002f;
            rig.animate = show;
            if (rig.Renderer != null && rig.Renderer.enabled != show) rig.Renderer.enabled = show;
            if (!show) return;
            float hidden = Length - visible;
            mount.localPosition = new Vector3(0f, -hidden - 3f - (1f - amount) * (visible + 6f), 0f);
            TentacleRig.Pose p = TentacleRig.Pose.Rest;
            p.curl = 1.5f + 0.3f * Mathf.Sin(Time.time * 0.4f + offset);
            p.tipCurl = 7f + 2f * amount;
            p.tipPower = 3f;
            p.wave = 0.35f; p.sway = 0.2f; p.waveSpeed = 0.9f; p.waveLength = 1f;
            p.root = hidden / Length;
            p.bend = lean * Mathf.Deg2Rad;
            p.bendSpan = 0.1f;
            rig.pose = p;
        }
    }
}
