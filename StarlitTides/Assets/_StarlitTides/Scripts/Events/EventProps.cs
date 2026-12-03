// EventProps: glowing shapes for sea events and activities.
//
// Spheres (lanterns, motes, fish, markers), columns (lightning, beacons, gate
// posts) and rings of small lights on the water. Each prop drifts with the sea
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
            public bool Alive { get { return t != null; } }
        }
        readonly List<Prop> props = new List<Prop>();
        readonly Dictionary<Color, Material> glowMaterials = new Dictionary<Color, Material>();

        /// <summary>A glowing sphere that drifts with the sea (and its own velocity) and fades out at the end of its life.</summary>
        public Prop Glow(Vector3 position, Color color, float size, float life, Vector3 velocity = default(Vector3), float core = 1f, float rim = 0.8f)
        {
            AbilitySystem kit = AbilitySystem.Instance;
            if (kit == null) return null;
            Material m;
            if (!glowMaterials.TryGetValue(color, out m)) { m = kit.Glow(color, core, rim, 0f, 0f, 0.2f); glowMaterials[color] = m; }
            GameObject go = kit.Shape("Event Glow", m);
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * size;
            go.SetActive(true);
            Prop p = new Prop { t = go.transform, velocity = velocity, life = life, size = size };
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

        /// <summary>A ring of small lights on the water marking where something will land.</summary>
        public List<Prop> Ring(Vector3 centre, float radius, Color color, float life, int count = 12)
        {
            var ring = new List<Prop>();
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f;
                Prop p = Glow(centre + new Vector3(Mathf.Cos(a) * radius, 0.15f, Mathf.Sin(a) * radius), color, 0.32f, life, Vector3.zero, 1.6f, 0.4f);
                if (p != null) ring.Add(p);
            }
            return ring;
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
                p.t.position = pos;
                // Grow in quickly, shrink away over the last 30% of its life.
                float grow = Mathf.Clamp01(p.age / 0.4f);
                float fade = p.life > 0f ? 1f - Mathf.Clamp01((p.age - p.life * 0.7f) / (p.life * 0.3f)) : 1f;
                p.t.localScale = p.shape * (p.size * grow * fade);
                if ((p.life > 0f && p.age > p.life) || pos.z < -40f) { Destroy(p.t.gameObject); props.RemoveAt(i); }
            }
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
