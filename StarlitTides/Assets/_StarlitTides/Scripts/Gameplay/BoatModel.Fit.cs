// BoatModel.Fit: every vessel is the same size on the sea.
//
// The boat's hitbox never changes with the skin, so no skin should look bigger or smaller than
// another: a big ship would seem easier to hit and would hide more of the sea ahead, a small
// one would seem nimbler. Each vessel is first scaled to fit the same box (FitLength long,
// FitWidth wide, FitHeight above the water). The box alone isn't fair to every shape: a long
// neck, a tail, spread wings or a tall mast use it up and leave a small body. So Growth then
// evens out what the player sees from the sailing camera: the vessel's body counts in full and
// what spreads outward from it (wings, outriggers) only a third, or a winged skin looks small.
//
// What counts is the vessel itself above the water: not its effects, not glows, and not
// what hangs below the waterline. Flat sheets laid on the water (a baked wake glow) are
// hidden, because every wave would slice through them.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static partial class BoatModel
    {
        public const float FitLength = 3.6f, FitWidth = 3.0f, FitHeight = 2.6f;   // metres

        // How much larger than the box each vessel is. Measured at sea in square metres, body (within 1.1 m
        // of the middle line) + 0.35 x the rest: 8.4 for a first form, 9.3 for a second, 10.2 for a third. None
        // grows past 6 m wide or 5 m high there; the Emberwing's long tail stops it a little sooner, at 8 m long.
        // The Drowned Wanderer is larger than that rule asks: its hull is narrow and dark, so it looked small. (Its forms are
        // galleons with long bowsprits and tall masts, which use the box up: their numbers are high, their size is not.)
        // The third Phoenix and Crane fly clear of the water with their wings raised, so they stand 5.4 to 5.7 m high.
        static readonly Dictionary<string, float> Growth = new Dictionary<string, float>
        {
            { "wayfarer", 1.15f }, { "wayfarer_2", 1.14f }, { "wayfarer_3", 1.11f },
            { "sakura", 1.03f }, { "indigo", 1.62f }, { "indigo_2", 1.44f }, { "indigo_3", 1.36f }, { "phoenix", 1.62f }, { "crane", 1.42f }, { "wanderer", 1.50f }, { "wanderer_2", 1.84f }, { "wanderer_3", 2.32f }, { "nightblade", 1.35f }, { "nightblade_2", 1.36f }, { "nightblade_3", 1.47f },
            { "phoenix_2", 1.50f }, { "phoenix_3", 1.50f }, { "crane_2", 1.53f }, { "crane_3", 1.44f }, { "wyrm", 1.28f }, { "wyrm_2", 1.44f }, { "wyrm_3", 1.49f },
        };

        /// <summary>How much larger than that every vessel is drawn on the sea (not in the Shipyard, which frames it).
        /// The look only: the hitbox stays the same.</summary>
        public const float SeaSize = 1.35f;

        static readonly Dictionary<GameObject, float> fitScales = new Dictionary<GameObject, float>();

        /// <summary>The vessel's scale (its units to hull units) that makes it as large as the others.</summary>
        public static float FitScale(GameObject prefab)
        {
            if (fitScales.TryGetValue(prefab, out float cached)) return cached;
            bool any = false;
            Vector3 lo = Vector3.zero, hi = Vector3.zero;
            foreach (MeshFilter f in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!CountsForSize(f, prefab.transform)) continue;
                Matrix4x4 m = prefab.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                foreach (Vector3 v in f.sharedMesh.vertices)
                {
                    Vector3 p = m.MultiplyPoint3x4(v);
                    if (p.y < VesselWaterline || float.IsNaN(p.x + p.y + p.z)) continue;
                    if (!any) { lo = hi = p; any = true; }
                    else { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
                }
            }
            float s = 0.9f;
            if (any)
            {
                Vector3 size = (hi - lo) * HullScale;
                float height = (hi.y - VesselWaterline) * HullScale;
                s = Mathf.Min(FitLength / Mathf.Max(0.01f, size.z), FitWidth / Mathf.Max(0.01f, size.x), FitHeight / Mathf.Max(0.01f, height));
            }
            if (Growth.TryGetValue(prefab.name, out float grow)) s *= grow;
            fitScales[prefab] = s;
            return s;
        }

        static bool CountsForSize(MeshFilter f, Transform root)
        {
            if (f.sharedMesh == null || f.sharedMesh.vertexCount == 0 || !f.sharedMesh.isReadable) return false;
            for (Transform t = f.transform; t != null && t != root; t = t.parent)
                if (t.name.StartsWith("FX ") || t.name.StartsWith("Sea Mask") || t.name.StartsWith("Glow")) return false;
            return !IsWaterSheet(f);
        }

        /// <summary>A flat sheet lying at the waterline (in the vessel's own units).</summary>
        static bool IsWaterSheet(MeshFilter f)
        {
            Bounds b = f.sharedMesh.bounds;
            Vector3 s = f.transform.localScale;
            float top = f.transform.localPosition.y + b.max.y * s.y, bottom = f.transform.localPosition.y + b.min.y * s.y;
            return top - bottom < 0.03f && Mathf.Abs(bottom - VesselWaterline) < 0.12f && b.size.x * s.x > 0.2f && b.size.z * s.z > 0.2f;
        }

        /// <summary>Hides the vessel's flat sheets on the water.</summary>
        static void HideWaterSheets(Transform vessel)
        {
            foreach (MeshFilter f in vessel.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.transform.parent != vessel || f.sharedMesh == null || f.sharedMesh.vertexCount == 0 || !IsWaterSheet(f)) continue;
                MeshRenderer r = f.GetComponent<MeshRenderer>();
                if (r != null) r.enabled = false;
            }
        }
    }
}
