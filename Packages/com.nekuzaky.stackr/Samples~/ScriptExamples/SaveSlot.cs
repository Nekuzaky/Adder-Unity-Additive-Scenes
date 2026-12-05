using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    public sealed class SaveSlot : MonoBehaviour
    {
        #region Public

        [Header("Slot")]
        [Tooltip("The PlayerPrefs key the loaded scenes are saved under.")]
        public string m_key = "stackr.save";

        #endregion


        #region Main API

        public void Save()
        {
            PlayerPrefs.SetString(m_key, Stackr.CaptureState().ToJson());
            PlayerPrefs.Save();
        }

        public async void Load()
        {
            if (!PlayerPrefs.HasKey(m_key)) return;
            await Stackr.RestoreState(StackrState.FromJson(PlayerPrefs.GetString(m_key)));
            Debug.Log("The saved world is back.");
        }

        #endregion
    }
}
