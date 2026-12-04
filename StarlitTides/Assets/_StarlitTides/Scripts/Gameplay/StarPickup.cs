// StarPickup: the golden star's reflection, floating on the water.
//
// After a golden shooting star falls, its reflection drifts toward you on the
// tide like an orb. Catch it to start Starburst. It works like an Orb (it
// floats, spins and pulses) but Collect() is replaced so it doesn't count as a
// normal orb or give light.
//
// Look (dressed in code): a faceted five-point gold star turning like a coin,
// two wide gold rings, a big twinkle, and a shaft of starlight standing up
// from the sea so you can see it coming from far away.

using UnityEngine;

namespace StarlitTides
{
    public class StarPickup : Orb
    {
        static Mesh starMesh, beamMesh;
        Transform beam;

        protected override void Dress()
        {
            Transform crystal = visual.Find("Crystal");
            if (crystal != null)
            {
                if (starMesh == null) starMesh = PropMeshes.Star(0.62f, 0.26f, 0.2f);
                MeshFilter mf = crystal.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = starMesh;
                crystal.localScale = Vector3.one;
            }
            ringTilt = 0.55f;
            AddRings(1.9f, 1.45f, 2.6f, new Color(1.9f, 1.25f, 0.36f), new Color(2.2f, 1.5f, 0.6f));

            if (beamMesh == null) beamMesh = OpenColumn(20);
            MeshRenderer r = PropLook.Child(transform, "Star Beam", beamMesh, PropLook.Glow(new Color(0.8f, 0.55f, 0.18f), 0.35f, 1f, 1.2f, 1f, 0.4f));
            if (r != null)
            {
                beam = r.transform;
                beam.localPosition = new Vector3(0f, -0.4f, 0f);
                beam.localScale = new Vector3(0.3f, 26f, 0.3f);
            }
        }

        protected override float TwinkleSize { get { return 2.6f; } }

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            if (beam != null)
            {
                float w = 0.3f + Mathf.Sin(Time.time * 3f) * 0.04f;
                beam.localScale = new Vector3(w, 26f, w);
            }
        }

        public override void Collect(BoatController boat)
        {
            if (PowerUpManager.Instance != null) PowerUpManager.Instance.StartStarburst(transform.position);
            if (OceanController.Instance != null) OceanController.Instance.AddRipple(transform.position, 4f, 3f, 2f);
            Despawn();
        }

        // An open cylinder, radius 1, y 0..1 with V = height (the glow shader fades it upward).
        static Mesh OpenColumn(int segments)
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            for (int s = 0; s <= segments; s++)
            {
                float u = s / (float)segments, a = u * Mathf.PI * 2f;
                Vector3 n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(n); normals.Add(n); uvs.Add(new Vector2(u, 0f));
                verts.Add(n + Vector3.up); normals.Add(n); uvs.Add(new Vector2(u, 1f));
            }
            for (int s = 0; s < segments; s++)
            {
                int a = s * 2;
                tris.Add(a); tris.Add(a + 1); tris.Add(a + 2);
                tris.Add(a + 1); tris.Add(a + 3); tris.Add(a + 2);
            }
            Mesh m = new Mesh { name = "Star Beam" };
            m.SetVertices(verts); m.SetNormals(normals); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 2f));
            return m;
        }
    }
}
