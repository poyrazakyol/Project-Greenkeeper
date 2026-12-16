using UnityEngine;
using UnityEngine.SceneManagement;

namespace Greenkeeper.Core
{
    /// <summary>
    /// Entry point of the Boot scene: loads the main menu (M.8b; Phase 0
    /// loaded the Stadium directly). The scene builder sets the name.
    /// </summary>
    public sealed class BootLoader : MonoBehaviour
    {
        [SerializeField] private string _firstSceneName = "MainMenu";

        private void Start()
        {
            SceneManager.LoadSceneAsync(_firstSceneName);
        }
    }
}
