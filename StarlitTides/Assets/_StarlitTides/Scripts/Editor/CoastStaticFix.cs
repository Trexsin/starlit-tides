// Keeps the coast movable: VoyageDirector slides the bay's land (pier, village,
// bridge, lighthouse, forest, mountains) back behind the boat once a run starts.
// The scene marks those meshes Batching Static, and static batching bakes them
// into fixed combined meshes, so moving their parents did nothing: the pier and
// houses stayed put beside the boat while only their lights and fireflies left.
//
// This runs on every scene as it goes into a build or into Play mode, before
// static batching, and clears the batching and occlusion flags under each coast
// object. The scene asset itself is not changed.

using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StarlitTides.EditorTools
{
    public class CoastStaticFix : IProcessSceneWithReport
    {
        public int callbackOrder { get { return 0; } }

        const StaticEditorFlags Moving = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            VoyageDirector voyage = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                voyage = root.GetComponentInChildren<VoyageDirector>(true);
                if (voyage != null) break;
            }
            if (voyage == null) return;

            GameObject env = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == voyage.environmentRoot) { env = root; break; }
            if (env == null) return;

            int cleared = 0;
            foreach (string name in voyage.coastObjects)
            {
                Transform t = env.transform.Find(name);
                if (t == null) continue;
                foreach (Transform child in t.GetComponentsInChildren<Transform>(true))
                {
                    StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(child.gameObject);
                    if ((flags & Moving) == 0) continue;
                    GameObjectUtility.SetStaticEditorFlags(child.gameObject, flags & ~Moving);
                    cleared++;
                }
            }
            if (cleared > 0 && report != null) Debug.Log("[Starlit Tides] Coast kept movable: cleared static batching on " + cleared + " objects.");
        }
    }
}
