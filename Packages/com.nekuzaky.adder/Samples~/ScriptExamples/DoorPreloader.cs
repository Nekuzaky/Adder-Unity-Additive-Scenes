using UnityEngine;

namespace Nekuzaky.Adder.Examples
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
            if (!Adder.IsLoaded(m_nextArea) && !Adder.IsPreloaded(m_nextArea)) Adder.Preload(m_nextArea);
        }

        public void PlayerWalksAway()
        {
            if (Adder.IsPreloaded(m_nextArea)) Adder.CancelPreload(m_nextArea);
        }

        public async void OpenDoor()
        {
            await Adder.Activate(m_nextArea);
            await Adder.Unload(m_currentArea);
        }

        #endregion
    }
}
