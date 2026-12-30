// VesselFx.Lights: keeps the lights on a vessel from burning it white.
//
// A point light falls off with the square of distance, so a lantern light a few
// centimetres from a petal, a feather or a cabin roof makes a blown-out white (or neon
// green) patch that slides about as the boat rolls. The lanterns themselves glow by their
// own emission, so their lights only need to spill a little warmth:
//
//   FX Light     dimmed so the nearest surface outside its own lantern gets no more than
//                MaxSpill; the lantern's own paper, just round the light, may glow brighter
//   boat light   the light meter's light hangs 2.6 m over the deck, which is inside the
//                rigging, wings and blossom of the taller vessels: it is moved up (and back)
//                until it is clear of the vessel, and put back when the vessel is taken off. (The Wanderer's
//                galleons keep it over the deck, between the sails: clear of them it would hang behind the
//                ship and wash the dark stern yellow)

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public partial class VesselFx
    {
        const float MaxSpill = 1.2f;        // light at the nearest neighbouring surface
        const float MaxShell = 14f;         // light on the lantern's own shell
        const float BoatLightClear = 1.7f;  // metres from the boat light to the nearest part of the vessel
        const float LanternSize = 0.25f;    // a light this close to a surface is inside a lantern

        static Vector3 boatLightHome;
        static bool boatLightHomeKnown;
        static VesselFx boatLightOwner;

        Light boatLight;

        /// <summary>The vessel's vertices in world space (every other one is plenty for distances).</summary>
        List<Vector3> VesselPoints()
        {
            var pts = new List<Vector3>(8192);
            foreach (MeshFilter f in GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh m = f.sharedMesh;
                if (m == null || !m.isReadable || f.name.StartsWith("FX ") || f.name.StartsWith("Sea Mask")) continue;
                if (f.GetComponent<Renderer>() == null) continue;
                Matrix4x4 w = f.transform.localToWorldMatrix;
                Vector3[] vs = m.vertices;
                int step = vs.Length > 20000 ? 3 : 2;
                for (int i = 0; i < vs.Length; i += step) pts.Add(w.MultiplyPoint3x4(vs[i]));
            }
            return pts;
        }

        static float Nearest(List<Vector3> pts, Vector3 p, float beyond)
        {
            float best = float.MaxValue, b2 = beyond * beyond;
            for (int i = 0; i < pts.Count; i++)
            {
                float d = (pts[i] - p).sqrMagnitude;
                if (d > b2 && d < best) best = d;
            }
            return best == float.MaxValue ? 99f : Mathf.Sqrt(best);
        }

        void TameLights()
        {
            BoatController boat = previewCamera == null ? GetComponentInParent<BoatController>() : null;
            boatLight = boat != null && boat.lightMeter != null ? boat.lightMeter.boatLight : null;
            if (lights.Count == 0 && boatLight == null) return;
            List<Vector3> pts = VesselPoints();
            if (pts.Count == 0) return;

            for (int i = 0; i < lights.Count; i++)
            {
                Light l = lights[i];
                if (l == null) continue;
                Vector3 at = l.transform.position;
                float shell = Mathf.Max(0.01f, Nearest(pts, at, 0f));
                float cap;
                if (shell < LanternSize)
                {
                    // In a lantern: its own paper is the shell of surfaces nearest the light;
                    // whatever lies past that is a neighbour (a petal, a sail, the deck).
                    float near = Nearest(pts, at, shell * 2f + 0.05f);
                    cap = Mathf.Min(MaxShell * shell * shell, MaxSpill * near * near);
                }
                else cap = MaxSpill * shell * shell;          // a rim light out in the open: the nearest surface is a neighbour
                lightBase[i] = Mathf.Min(lightBase[i], Mathf.Max(0.02f, cap));
                l.shadows = LightShadows.None;
            }

            if (boatLight != null) PlaceBoatLight(skinId == "wanderer" && form >= 2 ? new List<Vector3>() : pts);
        }

        void PlaceBoatLight(List<Vector3> pts)
        {
            Transform lt = boatLight.transform, parent = lt.parent;
            if (!boatLightHomeKnown) { boatLightHome = lt.localPosition; boatLightHomeKnown = true; }
            boatLightOwner = this;
            lt.localPosition = boatLightHome;
            if (parent == null) return;
            // Up first (it keeps the pool of light round the boat), then back toward the stern.
            Vector3 best = boatLightHome;
            float bestClear = -1f;
            for (int back = 0; back <= 4; back++)
                for (int up = 0; up <= 6; up++)
                {
                    Vector3 local = boatLightHome + new Vector3(0f, up * 0.35f, -back * 0.5f);
                    float clear = Nearest(pts, parent.TransformPoint(local), 0f);
                    if (clear >= BoatLightClear) { lt.localPosition = local; return; }
                    if (clear > bestClear) { bestClear = clear; best = local; }
                }
            lt.localPosition = best;
        }

        void OnDestroyLights()
        {
            if (boatLightOwner != this) return;
            boatLightOwner = null;
            if (boatLight != null && boatLightHomeKnown) boatLight.transform.localPosition = boatLightHome;
        }
    }
}
