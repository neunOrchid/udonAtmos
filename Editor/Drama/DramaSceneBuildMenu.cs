#if UNITY_EDITOR
using UnityEditor;
using UnityEngine.SceneManagement;

namespace neunOrchid.udonAtmos.Editor
{
    public static class DramaSceneBuildMenu
    {
        [MenuItem("neunOrchid/udonAtmos/Bake Drama Into Active Scene", priority = 20)]
        public static void BakeDramaIntoActiveScene()
        {
            Scene active = SceneManager.GetActiveScene();
            DramaSceneBuildInjector.InjectDramaIntoScene(active, createIfMissing: true, saveDirty: true);
        }
    }
}
#endif