using UnityEngine;

namespace Nekuzaky.Adder.Examples
{
    public sealed class SceneSetLogger : MonoBehaviour
    {
        #region Unity API

        private void OnEnable()
        {
            Adder.SetLoaded += OnSetLoaded;
            Adder.SetUnloaded += OnSetUnloaded;
            Adder.SceneUnloading += OnSceneUnloading;
        }

        private void OnDisable()
        {
            Adder.SetLoaded -= OnSetLoaded;
            Adder.SetUnloaded -= OnSetUnloaded;
            Adder.SceneUnloading -= OnSceneUnloading;
        }

        #endregion


        #region Tools and Utilities

        private static void OnSetLoaded(SceneSet set) => Debug.Log($"{set.name} is loaded.");

        private static void OnSetUnloaded(SceneSet set) => Debug.Log($"{set.name} is unloaded.");

        private static void OnSceneUnloading(string path) => Debug.Log($"{path} is about to unload: save what you need from it.");

        #endregion
    }
}
