// ShaderWarmup: draws everything once while the menu is showing.
//
// On a Mac (Metal) the graphics driver turns a shader into GPU code the first
// time it is drawn with a given setup. That can take 50-100 ms: a visible hitch
// in the middle of play when the first rock, orb, splash or creature appears.
//
// So, shortly after the scene loads (while the menu is up, and after the
// first-launch auto-detect), this collects every prefab the scene's scripts
// refer to, makes render-only copies of them (all scripts stripped, so nothing
// moves, spawns or scores), draws them a few times with a copy of the game
// camera, and throws the copies away.
//
// The GPU code depends on what it draws into (colour format, MSAA samples,
// depth format), so the copy camera draws to the screen like the game camera
// does, just before it each frame: URP gives it the same kind of targets, and
// the game camera then paints over it. Changing MSAA, colour depth or quality
// changes those targets, so Settings runs the warm-up again (Rerun).
//
// Prefab copies have their scripts stripped, so anything a script builds (the
// jellyfish and octopus meshes, boat skins, tinted boss bodies, effect materials
// made in code) has no mesh there. So every material that exists by then (pooled
// copies are already made) is also drawn once on a small sphere.
//
// In the editor, shaders compile in the background and draw as cyan stand-ins
// until they are ready (what looked like textures arriving late). Until the
// first warm-up is done they compile on the spot instead: the editor stalls a
// moment while the menu comes up, and everything is ready when play starts.

using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace StarlitTides
{
    public class ShaderWarmup : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("Shader Warmup");
            DontDestroyOnLoad(go);   // (the render check keeps watching after a Retry)
            go.AddComponent<ShaderWarmup>();
#if UNITY_EDITOR
            asyncBefore = UnityEditor.ShaderUtil.allowAsyncCompilation;
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
#endif
        }

#if UNITY_EDITOR
        static bool asyncBefore = true;
        static void RestoreAsync() { UnityEditor.ShaderUtil.allowAsyncCompilation = asyncBefore; }
        void OnDestroy() { RestoreAsync(); }
#endif

        static ShaderWarmup instance;
        bool running;

        void Awake() { instance = this; }

        /// <summary>Draws everything again (the render targets changed: MSAA, colour depth, quality).</summary>
        public static void Rerun()
        {
            if (instance == null || !instance.started || instance.running) return;
            instance.StartCoroutine(instance.Warm(0.2f));
        }

        /// <summary>True until the launch's own warm-up is done (LoadingScreen covers it on a phone).</summary>
        public static bool Busy { get { return instance != null && !instance.started; } }

        bool started;

        IEnumerator Start()
        {
            if (LoadingScreen.Covering)
            {
                // Under the loading screen, before auto-detect measures anything.
                while (LoadingScreen.Holding) yield return null;
                yield return Warm(0f, false);
            }
            else yield return Warm(1.5f);
#if UNITY_EDITOR
            RestoreAsync();
#endif
            started = true;
            // Startup leaves garbage behind (scene setup, this warm-up): collect it now,
            // in the menu, rather than in small pauses during the first minute of play.
            System.GC.Collect();
            yield return RenderCheck();
        }

        IEnumerator Warm(float delay, bool afterDetect = true)
        {
            running = true;
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            while (afterDetect && DisplayManager.Instance != null && DisplayManager.Instance.Detecting) yield return new WaitForSecondsRealtime(0.5f);
            Camera main = Camera.main;
            if (main == null) { running = false; yield break; }
            float start = Time.realtimeSinceStartup;

            // Every prefab any script in the scene points at (spawners, VFX, encounters...).
            var prefabs = new HashSet<GameObject>();
            foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (mb == null) continue;
                foreach (FieldInfo f in mb.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    if (f.FieldType == typeof(GameObject)) Add(prefabs, f.GetValue(mb) as GameObject);
                    else if (f.FieldType == typeof(GameObject[]) && f.GetValue(mb) is GameObject[] arr) foreach (GameObject g in arr) Add(prefabs, g);
                    else if (f.FieldType == typeof(AmbientSeaField.Band[]) && f.GetValue(mb) is AmbientSeaField.Band[] bands) AddBands(prefabs, bands);
                    else if (f.FieldType == typeof(AmbientSeaField.ScenerySet[]) && f.GetValue(mb) is AmbientSeaField.ScenerySet[] sets)
                        foreach (var s in sets) if (s != null) AddBands(prefabs, s.bands);
                }
            }

            // Render-only copies, laid out in a grid in front of a hidden camera far below the sea.
            Vector3 origin = new Vector3(0f, -600f, 0f);
            var holder = new GameObject("Warmup Copies");
            holder.SetActive(false);   // so no Awake/OnEnable runs while we strip the scripts
            holder.transform.position = origin;
            int i = 0;
            foreach (GameObject prefab in prefabs)
            {
                GameObject copy = Instantiate(prefab, holder.transform);
                StripScripts(copy);
                int col = i % 8, row = i / 8;
                copy.transform.localPosition = new Vector3((col - 3.5f) * 9f, (row - 3f) * 7f, 70f);
                i++;
            }
            holder.SetActive(true);
            List<Material> materials = Materials();
            foreach (ParticleSystem ps in holder.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Simulate(0.3f, true, true);   // have particles on screen to draw
                ps.Play(true);
            }

            var camGo = new GameObject("Warmup Camera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.CopyFrom(main);
            var srcData = main.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            var data = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (srcData != null)
            {
                data.renderPostProcessing = srcData.renderPostProcessing;
                data.antialiasing = srcData.antialiasing;
                data.requiresDepthTexture = true;
                data.requiresColorTexture = true;
            }
            cam.transform.SetPositionAndRotation(origin, Quaternion.identity);
            cam.fieldOfView = 90f;
            cam.farClipPlane = 400f;
            // To the screen, just before the game camera (which then covers it): the
            // same render targets as the game itself.
            cam.targetTexture = null;
            cam.depth = main.depth - 1f;
            cam.enabled = true;
            Mesh ball = Ball();
            int cols = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(materials.Count * 1.6f)));
            float gap = 44f / cols;
            for (int pass = 0; pass < 3; pass++)
            {
                if (ball != null)
                    for (int k = 0; k < materials.Count; k++)
                    {
                        Material m = materials[k];
                        if (m == null) continue;
                        Vector3 at = origin + new Vector3((k % cols - (cols - 1) * 0.5f) * gap, (k / cols - cols * 0.3f) * gap, 26f);
                        Graphics.RenderMesh(new RenderParams(m) { camera = cam, layer = 0 }, ball, 0, Matrix4x4.TRS(at, Quaternion.identity, Vector3.one * gap * 0.4f));
                    }
                yield return null;
            }

            cam.enabled = false;
            Destroy(camGo);
            Destroy(holder);
            running = false;
            Debug.Log("[Starlit Tides] Shader warm-up: drew " + i + " prefabs and " + materials.Count + " materials in " + ((Time.realtimeSinceStartup - start) * 1000f).ToString("0") + " ms.");
        }

        IEnumerator RenderCheck()
        {
            // Keep watch: every few seconds, check that everything floating in the sea
            // still has a working material and shader, and log the first problem of each
            // kind (a broken material draws as a magenta shape and logs nothing by itself).
            var reported = new HashSet<string>();
            while (true)
            {
                yield return new WaitForSecondsRealtime(4f);
                foreach (DriftingObject d in DriftingObject.Active)
                {
                    if (d == null) continue;
                    foreach (Renderer r in d.GetComponentsInChildren<Renderer>())
                    {
                        if (!r.enabled) continue;
                        Material m = r.sharedMaterial;
                        string problem = m == null ? "no material" : m.shader == null ? "no shader" : !m.shader.isSupported ? "shader not supported (" + m.shader.name + ")" : null;
                        if (problem == null) continue;
                        string key = d.name + "/" + r.name + ":" + problem;
                        if (reported.Add(key)) Debug.LogWarning("[Starlit Tides] Render check: " + key + (m != null ? " material " + m.name : ""));
                    }
                }
            }
        }

        static Mesh ball;
        static Mesh Ball()
        {
            if (ball != null) return ball;
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball = g.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(g);
            return ball;
        }

        // Every material the game has made or loaded so far (scene, pools, code-made ones), less the engine's own.
        static List<Material> Materials()
        {
            var list = new List<Material>();
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null || m.shader == null || !m.shader.isSupported) continue;
                if ((m.hideFlags & HideFlags.HideAndDontSave) == HideFlags.HideAndDontSave) continue;   // editor/engine internals
                string n = m.shader.name;
                if (n.StartsWith("Hidden/") || n.StartsWith("UI/") || n.StartsWith("TextMeshPro/") || n.StartsWith("GUI/")) continue;
                list.Add(m);
            }
            return list;
        }

        static void Add(HashSet<GameObject> set, GameObject g)
        {
            // Prefab assets only (scene objects have a valid scene).
            if (g != null && !g.scene.IsValid()) set.Add(g);
        }

        static void AddBands(HashSet<GameObject> set, AmbientSeaField.Band[] bands)
        {
            if (bands == null) return;
            foreach (var b in bands) if (b != null && b.prefabs != null) foreach (GameObject g in b.prefabs) Add(set, g);
        }

        // Removes every script (and collider/light that could touch the game), leaving renderers.
        static void StripScripts(GameObject go)
        {
            for (int pass = 0; pass < 3; pass++)
                foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb != null) DestroyImmediate(mb);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            foreach (Rigidbody r in go.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(r);
            foreach (AudioSource a in go.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(a);
        }
    }
}
