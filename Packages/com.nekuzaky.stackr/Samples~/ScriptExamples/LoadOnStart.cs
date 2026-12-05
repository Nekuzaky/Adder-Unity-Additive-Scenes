using System.Collections;
using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    public sealed class LoadOnStart : MonoBehaviour
    {
        #region Public

        [Header("Level")]
        [Tooltip("The set to load when the game starts.")]
        public SceneSet m_level;

        #endregion


        #region Unity API

        private IEnumerator Start()
        {
            var operation = Stackr.Load(m_level);
            while (!operation.IsDone)
            {
                Debug.Log($"Loading {m_level.name}: {operation.Progress:P0}");
                yield return null;
            }

            if (operation.HasFailed) Debug.LogError($"A scene of {m_level.name} could not be loaded: is it in the build?");
            else Debug.Log($"{m_level.name} loaded in {operation.Duration:0.00} s.");
        }

        #endregion
    }
}
