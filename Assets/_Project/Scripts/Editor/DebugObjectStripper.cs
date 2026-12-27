using Greenkeeper.Debugging;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Greenkeeper.EditorTools
{
    /// <summary>
    /// Removes the debug views from release builds (TDD §2.2, M.10b). Their
    /// assembly is compiled only for the editor and development builds, so
    /// without this step every Debug_* object would ship as a missing script.
    /// </summary>
    public sealed class DebugObjectStripper : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            // No report: entering Play mode in the editor, where the views stay.
            if (report == null || (report.summary.options & BuildOptions.Development) != 0)
            {
                return;
            }
            int removed = Strip(scene);
            if (removed > 0)
            {
                Debug.Log($"[Greenkeeper] {removed} debug objects removed from {scene.name} (release build).");
            }
        }

        /// <summary>Destroys every root object that carries a component of the debug assembly.</summary>
        public static int Strip(Scene scene)
        {
            int removed = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour != null && behaviour.GetType().Assembly == typeof(DebugHudToggle).Assembly)
                    {
                        Object.DestroyImmediate(root);
                        removed++;
                        break;
                    }
                }
            }
            return removed;
        }
    }
}
