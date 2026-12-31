// BoatPreview: the Shipyard's live stage. A boat in the chosen skin, far off in
// the sky on its own layer, filmed by its own camera into a render texture that
// the harbour shows. It rocks gently from a three-quarter view so the wings,
// plumes and trails read, with a warm key light, a cool rim light and the
// boat's own lantern light.
//
// The camera is a Preview camera: StarlitFullScreenFeature (haze, sharpen)
// skips it, so the stage keeps its own clean background. It renders in HDR with
// its own bloom (a local volume round the stage that only this camera sees), so
// lanterns, runes and manes glow as they do on the water.
//
// Boats differ a lot in size (the wyrm's head and tail, the galleon's masts), so
// each one is framed on its own: the camera keeps its three-quarter direction and
// backs off until every solid part fits inside the frame at every angle the boat
// rocks through, leaving the top for the name and the bottom for the lore line.
// It can be turned all the way round (Turn: a drag on the stage, StageTurn, or the gamepad's right
// stick). While it is held it stops rocking from side to side, and let go it turns on for a moment and
// stays at that angle, for the next form of the same skin too; another boat starts from the front again.
// The camera's place is worked out for every angle in steps and glides between them.
// Built boats are kept, so sweeping the mouse down the list swaps them at once.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StarlitTides
{
    public sealed class BoatPreview
    {
        public const int Layer = 30;
        static readonly Vector3 Origin = new Vector3(4000f, 1500f, 4000f);
        static readonly Color Backdrop = new Color(0.016f, 0.022f, 0.055f);

        public RenderTexture Texture { get; private set; }
        public BoatSkin Shown { get; private set; }
        int shownForm;

        // Frame limits as fractions of the half-frame: room above for the name, below for the lore.
        const float FitSide = 0.86f, FitTop = 0.62f, FitBottom = 0.76f;
        const float Aspect = 1272f / 832f;
        static readonly Vector3 ViewDir = new Vector3(-4.6f, -1.2f, -5.05f).normalized;
        static readonly Vector3[] KeyAt = { new Vector3(2.2f, 3.2f, 2.6f), new Vector3(-2.6f, 2.2f, -2.8f), new Vector3(0f, 2.6f, -1.1f) };

        struct Staged { public GameObject boat; public Vector3[] camAt; public float near, far, size; }   // (camAt: for each step of the turn)

        readonly Dictionary<string, Staged> built = new Dictionary<string, Staged>();   // by vessel: each form of a skin is a boat of its own
        GameObject root, boat, pool;
        Camera cam;
        Light lantern;
        readonly Light[] keys = new Light[3];
        float shownAt;

        const int Steps = 24;
        Vector3[] camAt;
        float yaw, spin;       // the turn given by hand, and the degrees a second it still has
        float sway = 1f;       // how much of the side to side rocking is on
        float turned;          // degrees turned since the last Tick

        /// <summary>The boat is being held by the mouse or a finger.</summary>
        public bool Held;
        /// <summary>Someone has turned a boat, so the hint has done its work.</summary>
        public bool Turned { get; private set; }

        /// <summary>Turns the boat by hand, in degrees (seen from above, clockwise is positive).</summary>
        public void Turn(float degrees)
        {
            yaw += degrees;
            turned += degrees;
            if (degrees != 0f) Turned = true;
        }

        public BoatPreview(int width, int height)
        {
            root = new GameObject("Shipyard Stage");
            root.transform.position = Origin;
            Object.DontDestroyOnLoad(root);

            Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "Shipyard Preview", antiAliasing = 4 };
            Texture.Create();

            var camGo = new GameObject("Stage Camera");
            camGo.transform.SetParent(root.transform, false);
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Backdrop;
            cam.cullingMask = 1 << Layer;
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 40f;
            cam.targetTexture = Texture;
            cam.cameraType = CameraType.Preview;
            cam.allowHDR = true;
            UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.requiresDepthTexture = true;
            data.renderPostProcessing = true;
            data.volumeLayerMask = 1 << Layer;
            data.renderShadows = false;
            AddBloom();
            camGo.transform.localPosition = new Vector3(4.6f, 2.4f, 4.9f);
            camGo.transform.LookAt(Origin + new Vector3(0f, 1.2f, -0.15f));

            keys[0] = Light(KeyAt[0], new Color(1f, 0.86f, 0.68f), 6f);
            keys[1] = Light(KeyAt[1], new Color(0.55f, 0.66f, 1f), 4.5f);
            keys[2] = lantern = Light(KeyAt[2], new Color(1f, 0.82f, 0.56f), 3f);

            // A soft pool of light under the boat, so it doesn't float in a void.
            pool = new GameObject("Pool");
            pool.transform.SetParent(root.transform, false);
            pool.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            pool.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            pool.transform.localScale = new Vector3(6.5f, 6.5f, 1f);
            pool.layer = Layer;
            pool.AddComponent<MeshFilter>().sharedMesh = BoatSkinFx.QuadMesh;
            MeshRenderer pr = pool.AddComponent<MeshRenderer>();
            pr.sharedMaterial = BoatSkinFx.HaloMaterial(new Color(0.25f, 0.35f, 0.7f));
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            root.SetActive(false);
        }

        VolumeProfile profile;

        /// <summary>A bloom that only the stage camera stands in: a local volume on the stage's layer.</summary>
        void AddBloom()
        {
            var go = new GameObject("Stage Bloom");
            go.transform.SetParent(root.transform, false);
            go.layer = Layer;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = Vector3.one * 200f;
            Volume v = go.AddComponent<Volume>();
            v.isGlobal = false;
            v.blendDistance = 0f;
            v.priority = 50f;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            Bloom bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.9f);
            bloom.threshold.Override(1.0f);
            bloom.scatter.Override(0.65f);
            v.sharedProfile = profile;
        }

        Light Light(Vector3 at, Color color, float intensity)
        {
            var go = new GameObject("Stage Light");
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = at;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = 14f;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << Layer;
            return l;
        }

        public void SetActive(bool on) { if (root != null) root.SetActive(on); }

        public void Show(BoatSkin skin, int form = 1)
        {
            if (skin == null || (skin == Shown && form == shownForm) || root == null) return;
            if (boat != null) boat.SetActive(false);
            if (skin != Shown) yaw = spin = 0f;
            Shown = skin;
            shownForm = form;
            string key = skin.id + form;
            shownAt = Time.unscaledTime;

            Staged st;
            if (!built.TryGetValue(key, out st) || st.boat == null)
            {
                st.boat = BoatModel.BuildPreview(skin, form, Layer, cam);
                st.boat.transform.SetParent(root.transform, false);
                Frame(ref st);
                built[key] = st;
            }
            boat = st.boat;
            boat.SetActive(true);
            boat.transform.localRotation = Quaternion.identity;
            boat.transform.localPosition = Vector3.zero;

            camAt = st.camAt;
            Place();
            cam.transform.localRotation = Quaternion.LookRotation(ViewDir, Vector3.up);
            cam.nearClipPlane = st.near;
            cam.farClipPlane = st.far;
            float k = Mathf.Max(1f, st.size);
            for (int i = 0; i < keys.Length; i++) { keys[i].transform.localPosition = KeyAt[i] * k; keys[i].range = 14f * k; }
            pool.transform.localScale = new Vector3(6.5f, 6.5f, 1f) * k;
            lantern.color = Color.Lerp(new Color(1f, 0.82f, 0.56f), skin.light, 0.5f);
        }

        /// <summary>
        /// Works out where the camera stands for this boat: along the fixed view direction, just
        /// far enough back that every solid part stays inside the frame limits as the boat rocks.
        /// Glows, motes and other see-through effects may spill past the edge; the hull never does.
        /// </summary>
        void Frame(ref Staged st)
        {
            var pts = new List<Vector3>();
            Vector3 origin = root.transform.position;
            foreach (Renderer r in st.boat.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || !r.enabled) continue;
                Material m = r.sharedMaterial;
                if (m == null || m.renderQueue >= 2900 || (r.name.StartsWith("FX ") && r.name != "FX Tail") || r.name.StartsWith("Sea Mask")) continue;
                Bounds b = r.bounds;
                if (b.size.sqrMagnitude < 1e-6f) continue;
                for (int c = 0; c < 8; c++)
                    pts.Add(new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z) - origin);
            }
            if (pts.Count == 0)
            {
                // nothing solid to measure: the old fixed shot
                st.camAt = new Vector3[Steps]; st.near = 0.2f; st.far = 40f; st.size = 1f;
                for (int i = 0; i < Steps; i++) st.camAt[i] = new Vector3(4.6f, 2.4f, 4.9f);
                return;
            }
            st.camAt = new Vector3[Steps];
            st.near = float.MaxValue;
            for (int i = 0; i < Steps; i++) Frame(ref st, pts, i);
        }

        // The same for one step of the turn.
        void Frame(ref Staged st, List<Vector3> pts, int step)
        {

            // every angle the boat swings through while it rocks
            var all = new List<Vector3>(pts.Count * 5);
            foreach (float swing in new[] { -22f, -11f, 0f, 11f, 22f })
            {
                Quaternion q = Quaternion.Euler(0f, step * 360f / Steps + swing, 0f);
                foreach (Vector3 p in pts) all.Add(q * p);
            }

            Vector3 f = ViewDir, right = Vector3.Cross(Vector3.up, f).normalized, up = Vector3.Cross(f, right);
            float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * Aspect;
            float tx = FitSide * tanH, tyTop = FitTop * tanV, tyBot = FitBottom * tanV;

            Vector3 lo = all[0], hi = all[0];
            foreach (Vector3 p in all) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
            Vector3 target = (lo + hi) * 0.5f;
            float dist = 0f;
            for (int pass = 0; pass < 3; pass++)
            {
                dist = 0f;
                foreach (Vector3 p in all)
                {
                    Vector3 v = p - target;
                    float x = Vector3.Dot(v, right), y = Vector3.Dot(v, up), z = Vector3.Dot(v, f);
                    dist = Mathf.Max(dist, Mathf.Abs(x) / tx - z, (y > 0f ? y / tyTop : -y / tyBot) - z);
                }
                if (pass == 2) break;
                // centre the boat in the free window between the name and the lore line
                float xMin = float.MaxValue, xMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
                foreach (Vector3 p in all)
                {
                    Vector3 v = p - target;
                    float depth = Mathf.Max(0.01f, dist + Vector3.Dot(v, f));
                    float nx = Vector3.Dot(v, right) / (depth * tanH), ny = Vector3.Dot(v, up) / (depth * tanV);
                    xMin = Mathf.Min(xMin, nx); xMax = Mathf.Max(xMax, nx); yMin = Mathf.Min(yMin, ny); yMax = Mathf.Max(yMax, ny);
                }
                float wantY = (FitTop - FitBottom) * 0.5f;
                target += right * ((xMin + xMax) * 0.5f * tanH * dist) + up * (((yMin + yMax) * 0.5f - wantY) * tanV * dist);
            }

            float radius = (hi - lo).magnitude * 0.5f;
            st.camAt[step] = target - f * dist;
            st.near = Mathf.Min(st.near, Mathf.Max(0.05f, dist - radius * 1.5f));
            st.far = Mathf.Max(st.far, dist + radius * 3f + 10f);
            if (step == 0) st.size = radius / 1.8f;
        }

        // Stands the camera where this angle of the turn needs it.
        void Place()
        {
            float at = Mathf.Repeat(yaw * Steps / 360f, Steps);
            int i = (int)at % Steps;
            cam.transform.localPosition = Vector3.Lerp(camAt[i], camAt[(i + 1) % Steps], Mathf.SmoothStep(0f, 1f, at - Mathf.Floor(at)));
        }

        /// <summary>Rocks the boat; the new skin swings in with a little turn.</summary>
        public void Tick()
        {
            if (boat == null) return;
            float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            if (dt > 0f && (Held || turned != 0f)) spin = Mathf.Lerp(spin, Mathf.Clamp(turned / dt, -540f, 540f), 1f - Mathf.Exp(-dt * 18f));   // how fast the hand moves
            else
            {
                yaw += spin * dt;
                spin *= Mathf.Exp(-dt * 3.2f);
                if (Mathf.Abs(spin) < 1f) spin = 0f;
            }
            bool still = !Held && turned == 0f && spin == 0f;
            turned = 0f;
            sway = Mathf.MoveTowards(sway, still ? 1f : 0f, dt * (still ? 0.4f : 4f));
            Place();
            float settle = Mathf.Clamp01((t - shownAt) / 0.6f);
            float swing = (1f - UiKit.EaseOut(settle)) * -24f;
            boat.transform.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.1f) * 2.2f, yaw + Mathf.Sin(t * 0.35f) * 18f * sway * sway * (3f - 2f * sway) + swing, Mathf.Sin(t * 0.8f) * 3f);
            boat.transform.localPosition = new Vector3(0f, Mathf.Sin(t * 1.3f) * 0.05f, 0f);
        }

        public void Dispose()
        {
            if (root != null) Object.Destroy(root);
            if (Texture != null) { Texture.Release(); Object.Destroy(Texture); }
            if (profile != null) Object.Destroy(profile);
            root = null;
            Texture = null;
            built.Clear();
        }
    }
}
