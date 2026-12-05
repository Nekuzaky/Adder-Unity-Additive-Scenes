using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    public sealed class SceneSetLogger : MonoBehaviour
    {
        #region Unity API

        private void OnEnable()
        {
            Stackr.SetLoaded += OnSetLoaded;
            Stackr.SetUnloaded += OnSetUnloaded;
            Stackr.SceneUnloading += OnSceneUnloading;
        }

        private void OnDisable()
        {
            Stackr.SetLoaded -= OnSetLoaded;
            Stackr.SetUnloaded -= OnSetUnloaded;
            Stackr.SceneUnloading -= OnSceneUnloading;
        }

        #endregion


        #region Tools and Utilities

        private static void OnSetLoaded(SceneSet set) => Debug.Log($"{set.name} is loaded.");

        private static void OnSetUnloaded(SceneSet set) => Debug.Log($"{set.name} is unloaded.");

        private static void OnSceneUnloading(string path) => Debug.Log($"{path} is about to unload: save what you need from it.");

        #endregion
    }
}
