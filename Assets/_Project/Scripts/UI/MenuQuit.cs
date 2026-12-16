using UnityEngine;

namespace Greenkeeper.UI
{
    /// <summary>Leaves the game; in the editor it stops play mode instead.</summary>
    internal static class MenuQuit
    {
        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
