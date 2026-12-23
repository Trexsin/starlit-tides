// BoatSkinFx.Wyrm: the Celestial Wyrm (Mythic) comes alive.
//
//   head      the neck and head are their own part, pivoting where the neck leaves
//             the bow: the dragon breathes, looks about, and lunges on a dash
//   tail      the curled tail sways and whips on a dash; its aurora ribbons follow
//   pearl     beats slowly in the moon's cradle and swells on a dash
//   spirit    a star dragon of light (a real 3D tube, rebuilt every frame and drawn
//             with StarlitTides/SkinGhost, lit at its rim) coils round the boat,
//             rising and dipping, its colour running teal to rose down its body,
//             stardust shed from its head. A dash makes it surge round faster and
//             wider and burn brighter.
//
// Everything is in the hull's space, so it leans and bobs with the boat.

using UnityEngine;

namespace StarlitTides
{
    public partial class BoatSkinFx
    {
        Transform wyrmHead, wyrmTail, spiritDust;
        Quaternion headRest, tailRest;
        Vector3 headHome;
        Vector3 lanternScale = Vector3.one;

        const int SpiritRings = 40, SpiritSides = 6;
        Mesh spiritMesh;
        MeshRenderer spiritRenderer;
        Vector3[] spiritVerts, spiritNormals, spine;
        Color[] spiritColors;
        float spiritPhase;

        /// <summary>BoatModel hands over the Wyrm's moving head and tail.</summary>
        public void SetWyrmParts(Transform head, Transform tail)
        {
            wyrmHead = head;
            if (head != null) { headRest = head.localRotation; headHome = head.localPosition; }
            wyrmTail = tail;
            if (tail != null) tailRest = tail.localRotation;
        }

        void BeginWyrm()
        {
            if (lantern != null) lanternScale = lantern.localScale;
            if (style != SkinStyle.Wyrm) return;
            BuildSpirit();
        }

        void BuildSpirit()
        {
            Material mat = GhostMaterial(true);
            if (mat == null) return;
            int n = SpiritRings * SpiritSides + 1;
            spiritVerts = new Vector3[n];
            spiritNormals = new Vector3[n];
            spiritColors = new Color[n];
            spine = new Vector3[SpiritRings];
            spiritPhase = Random.value * 6.28f;

            var tris = new int[(SpiritRings - 1) * SpiritSides * 6 + SpiritSides * 3];
            int k = 0;
            for (int i = 0; i < SpiritRings - 1; i++)
                for (int j = 0; j < SpiritSides; j++)
                {
                    int a = i * SpiritSides + j, b = i * SpiritSides + (j + 1) % SpiritSides;
                    int c = a + SpiritSides, d = b + SpiritSides;
                    tris[k++] = a; tris[k++] = c; tris[k++] = b;
                    tris[k++] = b; tris[k++] = c; tris[k++] = d;
                }
            int tip = n - 1;
            for (int j = 0; j < SpiritSides; j++)
            {
                tris[k++] = tip; tris[k++] = j; tris[k++] = (j + 1) % SpiritSides;
            }

            FillSpirit(Time.time, 0f);
            spiritMesh = new Mesh { name = "Wyrm Star Spirit" };
            spiritMesh.MarkDynamic();
            spiritMesh.vertices = spiritVerts;
            spiritMesh.normals = spiritNormals;
            spiritMesh.colors = spiritColors;
            spiritMesh.triangles = tris;
            spiritMesh.RecalculateBounds();

            var go = new GameObject("Star Spirit");
            go.transform.SetParent(transform, false);
            go.layer = gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = spiritMesh;
            spiritRenderer = go.AddComponent<MeshRenderer>();
            spiritRenderer.sharedMaterial = mat;
            spiritRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spiritRenderer.receiveShadows = false;

            // Stardust shed from its head (world space, so it stays behind as a trail).
            Particles("Spirit Dust", 0f, new Color(1.6f, 1.5f, 2.3f), spine[0], new Vector3(0.08f, 0.08f, 0.08f), 18f,
                      new Vector2(0.7f, 1.3f), new Vector2(0.04f, 0.09f), new Vector2(0f, 0.15f), Rainbow(), 0.2f);
            spiritDust = systems[systems.Count - 1].transform;
        }

        static float SpiritRadius(float s)
        {
            // A rounded snout swelling to the head, then tapering away to the tail.
            return 0.075f * (s < 0.1f ? Mathf.Lerp(0.5f, 1.15f, s / 0.1f) : 1.15f * Mathf.Pow(1f - (s - 0.1f) / 0.9f, 0.7f));
        }

        void FillSpirit(float t, float surge)
        {
            const float span = 3.0f;
            Vector3 centre = new Vector3(0f, 1.0f, -0.1f);
            float grow = 1f + 0.2f * surge;
            for (int i = 0; i < SpiritRings; i++)
            {
                float s = i / (SpiritRings - 1f);
                float a = spiritPhase - s * span;
                float wob = 0.07f * Mathf.Sin(s * 10f - t * 5f);
                float y = 0.26f * Mathf.Sin(2f * a + t * 0.8f) + 0.08f * Mathf.Sin(6f * a - t * 2.4f);
                spine[i] = centre + new Vector3((1.05f + wob) * grow * Mathf.Cos(a), y, (1.75f + wob) * grow * Mathf.Sin(a));
            }

            Vector3 headFwd = Vector3.forward;
            for (int i = 0; i < SpiritRings; i++)
            {
                float s = i / (SpiritRings - 1f);
                Vector3 fwd = i == 0 ? spine[0] - spine[1] : spine[i - 1] - spine[i];
                fwd = fwd.sqrMagnitude > 1e-8f ? fwd.normalized : Vector3.forward;
                if (i == 0) headFwd = fwd;
                Vector3 side = Vector3.Cross(Vector3.up, fwd);
                side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.right;
                Vector3 up = Vector3.Cross(fwd, side);
                float r = SpiritRadius(s) * (1f + 0.3f * surge);
                Color c = SpiritColor(t * 0.7f + s * 3.2f);
                c.a = 0.08f + 0.92f * Mathf.Pow(1f - s, 1.1f);
                for (int j = 0; j < SpiritSides; j++)
                {
                    float ang = j * Mathf.PI * 2f / SpiritSides;
                    Vector3 nrm = side * Mathf.Cos(ang) + up * Mathf.Sin(ang);
                    int v = i * SpiritSides + j;
                    spiritVerts[v] = spine[i] + nrm * r;
                    spiritNormals[v] = nrm;
                    spiritColors[v] = c;
                }
            }
            int tip = spiritVerts.Length - 1;
            spiritVerts[tip] = spine[0] + headFwd * 0.12f;
            spiritNormals[tip] = headFwd;
            Color hc = SpiritColor(t * 0.7f);
            hc.a = 1f;
            spiritColors[tip] = hc;
        }

        void UpdateWyrm(float t, float dt, float pulse)
        {
            if (style != SkinStyle.Wyrm) return;
            float age = t - dashAt;
            float lunge = age >= 0f && age < 0.6f ? Mathf.Sin(age / 0.6f * Mathf.PI) : 0f;

            if (wyrmHead != null)
            {
                float pitch = Mathf.Sin(t * 0.9f) * 2.5f + lunge * 11f;
                float yaw = Mathf.Sin(t * 0.55f) * 6f + Mathf.Sin(t * 1.7f + 0.4f) * 1.5f;
                float roll = Mathf.Sin(t * 0.7f + 1.2f) * 2f;
                wyrmHead.localRotation = headRest * Quaternion.Euler(pitch, yaw, roll);
                wyrmHead.localPosition = headHome + new Vector3(0f, 0.012f * Mathf.Sin(t * 1.8f), 0.06f * lunge);
            }
            if (wyrmTail != null)
            {
                float whip = Mathf.Sin(age * 18f) * 14f * pulse;
                wyrmTail.localRotation = tailRest * Quaternion.Euler(Mathf.Sin(t * 1.2f + 1f) * 4f, Mathf.Sin(t * 0.8f) * 10f + whip, Mathf.Sin(t * 1.0f) * 5f);
            }

            if (spiritMesh == null) return;
            spiritPhase += 0.6f * (1f + 2.8f * pulse) * dt;
            FillSpirit(t, pulse);
            spiritMesh.vertices = spiritVerts;
            spiritMesh.normals = spiritNormals;
            spiritMesh.colors = spiritColors;
            spiritMesh.RecalculateBounds();
            if (spiritDust != null) spiritDust.localPosition = spine[0];
            if (block == null) block = new MaterialPropertyBlock();
            block.Clear();
            block.SetColor(ColorId, new Color(1.5f, 1.35f, 2.1f) * AbilityFx.Intensity * (1f + 1.4f * pulse));
            block.SetFloat(FadeId, 1f);
            spiritRenderer.SetPropertyBlock(block);
        }
    }
}
