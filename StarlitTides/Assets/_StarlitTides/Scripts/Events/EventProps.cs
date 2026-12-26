// EventProps: glowing shapes for sea events and activities.
//
// Shaped lights (lanterns, fish, gems, spikes, motes: see PropMeshes), columns
// (lightning, beacons, gate posts) and rings of warning spikes on the water. Each prop drifts with the sea
// (unless told not to), can have its own velocity, grows in and fades out over
// the end of its life. Materials come from AbilitySystem's glow shader (kept in
// Resources so it ships in builds) and are shared per colour.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class EventProps : MonoBehaviour
    {
        public class Prop
        {
            public Transform t;
            public Vector3 velocity;      // its own motion, on top of the tide
            public float life, age, size;
            public Vector3 shape = Vector3.one;   // non-uniform scale (columns)
            public bool withTide = true;
            public bool afloat;           // rides the water's surface, 'lift' metres above it
            public float lift;
            public PropShape form;
            public Vector3 lastPos;
            public float phase;
            public bool Alive { get { return t != null; } }
        }
        readonly List<Prop> props = new List<Prop>();
        readonly Dictionary<Color, Material> glowMaterials = new Dictionary<Color, Material>();

        /// <summary>A glowing shape that drifts with the sea (and its own velocity) and fades out at the end of its life.
        /// Fish turn to face where they swim, gems and stars turn slowly, lanterns sway.</summary>
        public Prop Glow(Vector3 position, Color color, float size, float life, Vector3 velocity = default(Vector3), float core = 1f, float rim = 0.8f,
                         PropShape form = PropShape.Orb)
        {
            AbilitySystem kit = AbilitySystem.Instance;
            if (kit == null) return null;
            Material m;
            if (!glowMaterials.TryGetValue(color, out m)) { m = kit.Glow(color, core, rim, 0f, 0f, 0.2f); glowMaterials[color] = m; }
            GameObject go = kit.Shape("Event " + form, m);
            Mesh mesh = PropMeshes.Get(form);
            if (mesh != null) go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * size;
            float phase = Random.value * 6.28f;
            go.transform.rotation = Quaternion.Euler(0f, phase * 57.3f, 0f);
            go.SetActive(true);
            Prop p = new Prop { t = go.transform, velocity = velocity, life = life, size = size, form = form, lastPos = position, phase = phase };
            props.Add(p);
            return p;
        }

        /// <summary>A glowing column standing on the water (lightning, light shafts).</summary>
        public Prop Column(Vector3 basePosition, Color color, float radius, float height, float life)
        {
            AbilitySystem kit = AbilitySystem.Instance;
            if (kit == null) return null;
            Color key = new Color(color.r, color.g, color.b, 0.5f);   // (its own material: the beam fades up the column)
            Material m;
            if (!glowMaterials.TryGetValue(key, out m)) { m = kit.Glow(color, 1.4f, 0.6f, 0f, 1f, 0.5f); glowMaterials[key] = m; }
            GameObject go = kit.Shape("Event Column", m, true);
            go.transform.SetParent(transform, false);
            go.transform.position = basePosition;
            go.SetActive(true);
            Prop p = new Prop { t = go.transform, life = life, size = 1f, shape = new Vector3(radius, height, radius) };
            go.transform.localScale = p.shape;
            props.Add(p);
            return p;
        }

        /// <summary>A ring of small spikes of light on the water marking where something will land.</summary>
        public List<Prop> Ring(Vector3 centre, float radius, Color color, float life, int count = 12)
        {
            var ring = new List<Prop>();
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f;
                Prop p = Glow(centre + new Vector3(Mathf.Cos(a) * radius, 0.15f, Mathf.Sin(a) * radius), color, 0.42f, life, Vector3.zero, 1.6f, 0.4f, PropShape.Shard);
                if (p != null) ring.Add(p);
            }
            return ring;
        }

        /// <summary>Takes over a model (a shell, a chest, a whale calf): it drifts, grows in and is cleared like the
        /// glowing shapes. The event turns it and moves its parts.</summary>
        public Prop Adopt(GameObject go, float lift = 0f, bool withTide = true)
        {
            if (go == null) return null;
            go.transform.SetParent(transform, true);
            Prop p = new Prop { t = go.transform, size = 1f, shape = go.transform.localScale, withTide = withTide, afloat = true, lift = lift, lastPos = go.transform.position };
            go.transform.localScale = Vector3.zero;
            props.Add(p);
            return p;
        }

        public void Kill(Prop p)
        {
            if (p == null || p.t == null) return;
            Destroy(p.t.gameObject);
            p.t = null;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float tide = SeaEventDirector.Tide;
            for (int i = props.Count - 1; i >= 0; i--)
            {
                Prop p = props[i];
                if (p.t == null) { props.RemoveAt(i); continue; }
                p.age += dt;
                Vector3 pos = p.t.position + (p.velocity + (p.withTide ? Vector3.back * tide : Vector3.zero)) * dt;
                if (p.afloat) pos.y = AbilitySystem.WaterHeight(pos) + p.lift;
                p.t.position = pos;
                // Grow in quickly, shrink away over the last 30% of its life.
                float grow = Mathf.Clamp01(p.age / 0.4f);
                float fade = p.life > 0f ? 1f - Mathf.Clamp01((p.age - p.life * 0.7f) / (p.life * 0.3f)) : 1f;
                p.t.localScale = p.shape * (p.size * grow * fade);
                Animate(p, dt);
                if ((p.life > 0f && p.age > p.life) || pos.z < -40f) { Destroy(p.t.gameObject); props.RemoveAt(i); }
            }
        }

        // Each shape moves in its own way (the position may also be set from outside, e.g. a fish swirl).
        static void Animate(Prop p, float dt)
        {
            Transform t = p.t;
            Vector3 pos = t.position;
            switch (p.form)
            {
                case PropShape.Fish:
                    Vector3 move = pos - p.lastPos;
                    if (p.withTide) move += Vector3.forward * SeaEventDirector.Tide * dt;   // swim against the tide, not with it
                    if (move.sqrMagnitude > 1e-6f)
                        t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(move), 1f - Mathf.Exp(-12f * dt));
                    break;
                case PropShape.Star:
                case PropShape.Crystal:
                case PropShape.Chevron:
                    t.rotation = Quaternion.Euler(0f, (Time.time * 70f + p.phase * 57.3f) % 360f, 0f);
                    break;
                case PropShape.Spark:
                    t.rotation = Quaternion.Euler(Time.time * 90f + p.phase * 30f, Time.time * 140f + p.phase * 57.3f, 0f);
                    break;
                case PropShape.Lantern:
                    t.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.1f + p.phase) * 7f, p.phase * 57.3f, Mathf.Sin(Time.time * 0.9f + p.phase * 2f) * 7f);
                    break;
                case PropShape.Lotus:
                    t.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.6f + p.phase) * 4f, p.phase * 57.3f + Time.time * 12f, Mathf.Cos(Time.time * 1.3f + p.phase) * 4f);
                    break;
            }
            p.lastPos = pos;
        }

        public void Clear()
        {
            foreach (Prop p in props) if (p.t != null) Destroy(p.t.gameObject);
            props.Clear();
        }


        /// <summary>Gives a prop another colour (a gate lighting up).</summary>
        public void Recolor(Prop p, Color color, float core = 1f, float rim = 0.8f)
        {
            if (p == null || p.t == null || AbilitySystem.Instance == null) return;
            bool column = p.shape != Vector3.one;   // columns keep their beam material
            Color key = column ? new Color(color.r, color.g, color.b, 0.5f) : color;
            Material m;
            if (!glowMaterials.TryGetValue(key, out m))
            {
                m = column ? AbilitySystem.Instance.Glow(color, 1.4f, 0.6f, 0f, 1f, 0.5f) : AbilitySystem.Instance.Glow(color, core, rim, 0f, 0f, 0.2f);
                glowMaterials[key] = m;
            }
            MeshRenderer r = p.t.GetComponent<MeshRenderer>();
            if (r != null) r.sharedMaterial = m;
        }

        void OnDestroy() { Clear(); }
    }
}
