using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    public sealed class SpawnAtLevelStart : MonoBehaviour
    {
        #region Public

        [Header("Spawn")]
        [Tooltip("The spawn point, in the level's scene. Open both scenes and drag it in.")]
        public CrossSceneReference<Transform> m_spawnPoint;

        #endregion


        #region Unity API

        private void Start() => m_spawnPoint.WhenAvailable(MoveTo);

        #endregion


        #region Tools and Utilities

        private void MoveTo(Transform spawn) => transform.SetPositionAndRotation(spawn.position, spawn.rotation);

        #endregion
    }
}
