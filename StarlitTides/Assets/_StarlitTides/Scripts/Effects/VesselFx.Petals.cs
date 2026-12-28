// VesselFx.Petals: the Sakura Drift's trail. Petals let go of the bower one by one, rock down
// like falling leaves, and settle on the water, where the sea carries them off behind the boat.
// A dash shakes a flurry loose. All of them are one small mesh, rebuilt each frame in the
// bower's own blossom material (its sheet holds two loose petals), so the trail is one draw.

using UnityEngine;

namespace StarlitTides
{
    public partial class VesselFx
    {
        struct Leaf { public Vector3 at, push; public float age, life, size, phase, beat, yaw, turn; public bool afloat, deep; }

        const int MaxLeaves = 150, LeafVerts = 6;
        const float LeavesPerSecond = 32f, LeafFall = 0.5f, LeafSwing = 0.95f;
        Leaf[] leaves;
        int leafCount;
        float leafDue;
        Mesh leafMesh;
        Material leafMat;
        GameObject leafGo;
        Vector3[] leafAt, leafNormal;
        Vector2[] leafUv;
        int[] leafTris;

        void SetupPetalTrail()
        {
            Material blossom = null;
            foreach (Part p in petals) { MeshRenderer r = p.t.GetComponent<MeshRenderer>(); if (r != null) { blossom = r.sharedMaterial; break; } }
            if (blossom == null) return;
            leaves = new Leaf[MaxLeaves];
            leafAt = new Vector3[MaxLeaves * LeafVerts];
            leafNormal = new Vector3[MaxLeaves * LeafVerts];
            leafUv = new Vector2[MaxLeaves * LeafVerts];
            leafTris = new int[MaxLeaves * 12];
            for (int i = 0; i < MaxLeaves; i++)
            {
                int v = i * LeafVerts, t = i * 12;
                for (int half = 0; half < 2; half++)            // two halves folded along the petal's middle
                {
                    int a = v + half * 2, q = t + half * 6;
                    leafTris[q] = a; leafTris[q + 1] = a + 2; leafTris[q + 2] = a + 1;
                    leafTris[q + 3] = a + 1; leafTris[q + 4] = a + 2; leafTris[q + 5] = a + 3;
                }
            }
            leafMat = new Material(blossom) { name = "Petal Trail" };
            leafMat.SetColor(EmissionId, Color.white * 0.42f);       // pale enough to be seen on a dark sea
            leafMesh = new Mesh { name = "Petal Trail" };
            leafMesh.MarkDynamic();
            leafGo = new GameObject("FX Petal Trail") { layer = gameObject.layer };      // it lies in the world, not on the boat
            leafGo.AddComponent<MeshFilter>().sharedMesh = leafMesh;
            var rend = leafGo.AddComponent<MeshRenderer>();
            rend.sharedMaterial = leafMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        }

        void OnEnable() { if (leafGo != null) leafGo.SetActive(true); }
        void OnDisable() { if (leafGo != null) leafGo.SetActive(false); }

        void DestroyPetalTrail()
        {
            if (leafGo != null) Destroy(leafGo);
            if (leafMesh != null) Destroy(leafMesh);
            if (leafMat != null) Destroy(leafMat);
        }

        /// <summary>Lets go of 'n' petals from somewhere in the bower; 'push' throws them (a dash).</summary>
        void DropLeaves(int n, Vector3 push, float scatter)
        {
            if (leaves == null) return;
            for (int i = 0; i < n && leafCount < MaxLeaves; i++)
            {
                Vector3 p = body.center + Vector3.Scale(body.size, new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(0.12f, 0.46f), Random.Range(-0.34f, 0.18f)));
                leaves[leafCount++] = new Leaf
                {
                    at = transform.TransformPoint(p / k), push = push + Random.insideUnitSphere * scatter,
                    life = Random.Range(3f, 4f), size = Random.Range(0.10f, 0.155f), phase = Random.Range(0f, 6.28f), beat = Random.Range(3.4f, 5.2f),
                    yaw = Random.Range(0f, 360f), turn = Random.Range(-70f, 70f), deep = Random.value < 0.25f
                };
            }
        }

        void UpdatePetalTrail(float dt)
        {
            if (leaves == null) return;
            leafDue += dt * LeavesPerSecond;
            if (leafDue >= 1f) { int n = Mathf.Min(6, (int)leafDue); leafDue -= (int)leafDue; DropLeaves(n, Vector3.zero, 0.25f); }

            Vector3 drift = WakeDrift();
            OceanController sea = previewCamera == null ? OceanController.Instance : null;
            float behind = sea != null && Camera.main != null ? Camera.main.transform.position.z - 1f : float.MinValue;
            Bounds box = new Bounds(transform.position, Vector3.one);
            for (int i = 0; i < leafCount; i++)
            {
                Leaf l = leaves[i];
                l.age += dt;
                if (l.age >= l.life || l.at.z < behind) { leaves[i--] = leaves[--leafCount]; continue; }
                l.push *= Mathf.Exp(-2.2f * dt);
                l.yaw += l.turn * dt * (l.afloat ? 0.35f : 1f);
                float swing = Mathf.Sin(l.phase + l.age * l.beat), tilt;
                if (l.afloat)
                {
                    l.at += (drift + l.push) * dt;
                    l.at.y = sea.GetWaterHeight(l.at) + 0.03f;
                    tilt = swing * 7f;
                }
                else
                {   // it slides from side to side, slowest and flattest at the end of each swing; the wind takes it as it falls
                    float rush = Mathf.Cos(l.phase + l.age * l.beat);
                    float yaw = l.yaw * Mathf.Deg2Rad;
                    l.at += (drift * Mathf.Lerp(0.05f, 0.5f, l.age / 2.4f) + l.push + new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw)) * (rush * LeafSwing)) * dt;
                    l.at.y -= LeafFall * (0.55f + 0.9f * rush * rush) * dt;
                    tilt = swing * 48f;
                    if (sea != null && l.at.y < sea.transform.position.y + 2.5f && l.at.y <= sea.GetWaterHeight(l.at) + 0.03f) { l.afloat = true; l.push = Vector3.zero; }
                }
                leaves[i] = l;

                float s = l.size * Mathf.Clamp01(l.age * 5f) * Mathf.Clamp01((l.life - l.age) * 2.5f);
                Quaternion turn = Quaternion.Euler(0f, l.yaw, 0f) * Quaternion.Euler(0f, 0f, tilt);
                Vector3 x = turn * new Vector3(s, 0f, 0f), y = turn * new Vector3(0f, 0f, s), up = turn * Vector3.up, soft = (up + Vector3.up).normalized;
                Vector2 uv = new Vector2(l.deep ? 0.375f : 0.125f, 0.75f);           // the sheet's two loose petals
                int v = i * LeafVerts;
                for (int row = 0; row < 3; row++) for (int side = 0; side < 2; side++)
                {
                    int q = v + row * 2 + side; float a = side * 2 - 1, b = row - 1;
                    leafAt[q] = l.at + x * a + y * b + up * (s * (row == 1 ? -0.12f : 0.16f) + (side == 1 ? s * 0.14f : 0f));
                    leafNormal[q] = soft;
                    leafUv[q] = uv + new Vector2(0.123f * a, 0.246f * b);
                }
                box.Encapsulate(l.at);
            }
            box.Expand(1f);
            leafMesh.Clear();
            if (leafCount == 0) return;
            leafMesh.SetVertices(leafAt, 0, leafCount * LeafVerts);
            leafMesh.SetNormals(leafNormal, 0, leafCount * LeafVerts);
            leafMesh.SetUVs(0, leafUv, 0, leafCount * LeafVerts);
            leafMesh.SetTriangles(leafTris, 0, leafCount * 12, 0, false);
            leafMesh.bounds = box;
        }
    }
}
