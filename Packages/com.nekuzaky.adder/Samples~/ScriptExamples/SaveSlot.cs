using UnityEngine;

namespace Nekuzaky.Adder.Examples
{
    public sealed class SaveSlot : MonoBehaviour
    {
        #region Public

        [Header("Slot")]
        [Tooltip("The PlayerPrefs key the loaded scenes are saved under.")]
        public string m_key = "adder.save";

        #endregion


        #region Main API

        public void Save()
        {
            PlayerPrefs.SetString(m_key, Adder.CaptureState().ToJson());
            PlayerPrefs.Save();
        }

        public async void Load()
        {
            if (!PlayerPrefs.HasKey(m_key)) return;
            await Adder.RestoreState(AdderState.FromJson(PlayerPrefs.GetString(m_key)));
            Debug.Log("The saved world is back.");
        }

        #endregion
    }
}
