// BoatModel.Sight: how high the sailing camera has to be to see the sea ahead over this boat.
//
// Most vessels are low enough for the usual view. A tall ship's sails stand between the camera
// and the water the boat is about to sail through, so CameraAspectFit climbs for those. How far
// is worked out from the vessel itself, so a new skin or a changed one needs no number of its own:
// the line from the camera over the sails should meet the water at most SightPast metres beyond
// the bow (the camera has a highest place, so the very tallest ship hides a little more).
// Thin parts (a mast, a flag) don't count: half of the boat's path has to be covered.
//
// It also finds the part of the vessel that sits lowest on the screen (the stern, or a tail), which
// CameraAspectFit keeps off the bottom edge.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static partial class BoatModel
    {
        const float SightPast = 5f, SightLeast = 7.5f;   // metres past the bow; and never asked to be closer than this from the boat
        const float SightAt = 0.6f;                      // metres over the water: what floats there must show
        const float SightHalf = 1.5f;                    // the boat's own path, to each side of its middle
        const int SightColumns = 12;

        static readonly Dictionary<GameObject, (float height, Vector3 lowest)> sights = new Dictionary<GameObject, (float, Vector3)>();

        /// <summary>The height (metres over the water) the camera needs, "back" metres behind the boat, to see over the boat worn now.</summary>
        public static float SightHeight { get; private set; }

        static readonly Vector3 PaperStern = new Vector3(0f, 0.2f, -1.7f);   // (before SternPoint, which starts as it)
        /// <summary>The point of the boat worn now that is lowest on the screen, in metres from the boat (y over the water).</summary>
        public static Vector3 SternPoint { get; private set; } = PaperStern;

        static void ForgetSight() { SightHeight = 0f; SternPoint = PaperStern; }

        static void MeasureSight(GameObject prefab, Transform vessel, float back)
        {
            if (!sights.TryGetValue(prefab, out var seen)) seen = sights[prefab] = Sight(prefab, vessel, back);
            SightHeight = seen.height;
            SternPoint = seen.lowest;
        }

        static (float, Vector3) Sight(GameObject prefab, Transform vessel, float back)
        {
            var points = new List<Vector3>();
            float bow = 0f, steepest = 0f;
            Vector3 lowest = PaperStern, usual = CameraAspectFit.LowOffset;
            Matrix4x4 toHull = Matrix4x4.TRS(vessel.localPosition, vessel.localRotation, vessel.localScale) * prefab.transform.worldToLocalMatrix;
            foreach (MeshFilter f in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                bool tail = f.name == "FX Tail" && f.sharedMesh != null && f.sharedMesh.isReadable;   // (a tail of fire is no part of the size, but it has to stay on the screen)
                if (!tail && !CountsForSize(f, prefab.transform)) continue;
                Matrix4x4 m = toHull * f.transform.localToWorldMatrix;
                foreach (Vector3 v in f.sharedMesh.vertices)
                {
                    Vector3 p = m.MultiplyPoint3x4(v);
                    p.y -= HullWaterline;
                    p *= HullScale;
                    if (float.IsNaN(p.x + p.y + p.z)) continue;
                    float steep = (usual.y - p.y) / Mathf.Max(1f, p.z - usual.z);   // how far down the usual camera looks at it
                    if (p.y > 0f && steep > steepest) { steepest = steep; lowest = p; }
                    if (tail) continue;
                    if (p.z > bow) bow = p.z;
                    if (p.y > SightAt && Mathf.Abs(p.x) < SightHalf) points.Add(p);
                }
            }

            float limit = Mathf.Max(bow + SightPast, SightLeast);
            var columns = new float[SightColumns];
            foreach (Vector3 p in points)
            {
                int i = Mathf.Min(SightColumns - 1, (int)((p.x + SightHalf) / (2f * SightHalf) * SightColumns));
                float eye = p.y + (p.y - SightAt) * (p.z + back) / (limit - p.z);
                if (eye > columns[i]) columns[i] = eye;
            }
            System.Array.Sort(columns);
            return (columns[SightColumns / 2], lowest);
        }
    }
}
