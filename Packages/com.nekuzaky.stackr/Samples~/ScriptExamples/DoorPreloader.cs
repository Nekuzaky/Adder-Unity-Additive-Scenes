using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    public sealed class DoorPreloader : MonoBehaviour
    {
        #region Public

        [Header("Next Area")]
        [Tooltip("The area behind the door.")]
        public SceneSet m_nextArea;

        [Tooltip("The area the player is in now, replaced when the door opens.")]
        public SceneSet m_currentArea;

        #endregion


        #region Main API

        public void PlayerApproaches()
        {
            if (!Stackr.IsLoaded(m_nextArea) && !Stackr.IsPreloaded(m_nextArea)) Stackr.Preload(m_nextArea);
        }

        public void PlayerWalksAway()
        {
            if (Stackr.IsPreloaded(m_nextArea)) Stackr.CancelPreload(m_nextArea);
        }

        public async void OpenDoor()
        {
            await Stackr.Activate(m_nextArea);
            await Stackr.Unload(m_currentArea);
        }

        #endregion
    }
}
