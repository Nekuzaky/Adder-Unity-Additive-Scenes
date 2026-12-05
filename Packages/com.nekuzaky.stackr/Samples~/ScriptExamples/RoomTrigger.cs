using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    [RequireComponent(typeof(Collider))]
    public sealed class RoomTrigger : MonoBehaviour
    {
        #region Public

        [Header("Room")]
        [Tooltip("The set loaded while the player is inside this trigger.")]
        public SceneSet m_room;

        [Tooltip("Only colliders with this tag count.")]
        public string m_playerTag = "Player";

        #endregion


        #region Unity API

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag(m_playerTag)) Stackr.Load(m_room);
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag(m_playerTag) && Stackr.IsLoaded(m_room)) Stackr.Unload(m_room);
        }

        #endregion
    }
}
